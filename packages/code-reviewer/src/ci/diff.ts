import { execFileSync } from "node:child_process";
import { appendFileSync, readFileSync, writeFileSync } from "node:fs";
import { pathToFileURL } from "node:url";
import { z } from "zod";

export const patchLimit = 64 * 1024;
const sha = z.string().regex(/^[0-9a-f]{40}$/).refine(value => !/^0+$/.test(value));
const eventSchema = z.object({
  number: z.number().int().positive(),
  pull_request: z.object({
    base: z.object({ sha, ref: z.literal("main") }),
    head: z.object({ sha }),
    title: z.string().min(1),
    body: z.string().nullable(),
  }),
});

export const preparedSchema = z.discriminatedUnion("status", [
  z.strictObject({
    status: z.literal("ready"), head: sha, title: z.string().min(1),
    description: z.string().nullable(),
    patch: z.string().refine(isCompletePatch),
  }),
  z.strictObject({ status: z.literal("skipped"), head: sha }),
  z.strictObject({ status: z.literal("incomplete") }),
]);

function inScope(path: string) {
  return /^src\/TimesheetAssistant(?:\.Core|\.UnitTests|\.UiTests)?\//.test(path)
    && !/\/docs\/|\.(?:md|markdown|mdx)$/i.test(path);
}

function isCompletePatch(patch: string) {
  if (!patch.startsWith("diff --git ") || !patch.endsWith("\n")
    || Buffer.byteLength(patch) > patchLimit || patch.includes("\0")) return false;
  let old = 0, current = 0;
  let hasContent = true;
  for (const row of patch.slice(0, -1).split("\n")) {
    if (row.startsWith("\\ No newline at end of file")) continue;
    if (old || current) {
      if (!/^[ +\-]/.test(row)) return false;
      if (!row.startsWith("+")) old--;
      if (!row.startsWith("-")) current--;
      if (old < 0 || current < 0) return false;
    } else if (row.startsWith("diff --git ")) {
      if (!hasContent) return false;
      hasContent = false;
    } else if (row.startsWith("@@ ")) {
      const hunk = /^@@ -\d+(?:,(\d+))? \+\d+(?:,(\d+))? @@/.exec(row);
      if (!hunk) return false;
      old = Number(hunk[1] ?? 1);
      current = Number(hunk[2] ?? 1);
      hasContent = true;
    } else if (/^(new mode |new file mode |deleted file mode )/.test(row)) {
      hasContent = true;
    } else if (!/^(index |old mode |--- |\+\+\+ )/.test(row)) {
      return false;
    }
  }
  return hasContent && old === 0 && current === 0;
}

function git(args: string[]) {
  const bytes = execFileSync("git", args, {
    stdio: ["ignore", "pipe", "pipe"], maxBuffer: 8 * 1024 * 1024,
    env: { ...process.env, GIT_TERMINAL_PROMPT: "0", LC_ALL: "C" },
  });
  return new TextDecoder("utf-8", { fatal: true }).decode(bytes);
}

export function prepare(event: unknown, run = git): z.infer<typeof preparedSchema> {
  const incomplete = { status: "incomplete" } as const;
  try {
    const { number, pull_request: pr } = eventSchema.parse(event);
    const head = pr.head.sha;
    if (pr.base.sha === head) return incomplete;

    // Fetch objects only. FETCH_HEAD must still be the revision from this event.
    const shallow = run(["rev-parse", "--is-shallow-repository"]).trim() === "true";
    run(["fetch", "--no-tags", "--no-recurse-submodules", ...(shallow ? ["--unshallow"] : []),
      "origin", "refs/pull/" + number + "/head", pr.base.sha]);
    if (run(["rev-parse", "FETCH_HEAD"]).trim() !== head) return incomplete;

    const base = sha.parse(run(["merge-base", pr.base.sha, head]).trim());
    const diff = ["--no-ext-diff", "--no-textconv", "--no-renames", "--ignore-submodules=none"];
    const list = run(["diff", ...diff, "--name-only", "-z", base, head, "--"]);
    if (!list.endsWith("\0")) return incomplete;
    const paths = list.slice(0, -1).split("\0");
    if (paths.includes("")) return incomplete;
    const selected = paths.filter(inScope);
    if (!selected.length) return { status: "skipped", head };

    const patch = run(["--literal-pathspecs", "-c", "core.quotePath=false", "diff",
      ...diff, "--no-color", "--src-prefix=a/", "--dst-prefix=b/", base, head, "--", ...selected]);
    // A literal file path can also select descendants after a file-to-directory change.
    if (patch.match(/^diff --git /gm)?.length !== selected.length) return incomplete;
    return preparedSchema.parse({
      status: "ready", head, title: pr.title, description: pr.body, patch,
    });
  } catch {
    // Never print Git errors: they can include untrusted paths or credentials.
    return incomplete;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    const event = JSON.parse(readFileSync(process.env.GITHUB_EVENT_PATH!, "utf8"));
    const data = prepare(event);
    writeFileSync(process.argv[2], JSON.stringify(data), { flag: "wx", mode: 0o600 });
    if (process.env.GITHUB_OUTPUT) appendFileSync(process.env.GITHUB_OUTPUT, "status=" + data.status + "\n");
  } catch {
    console.error("Could not prepare review input.");
    process.exitCode = 1;
  }
}
