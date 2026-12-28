import { appendFileSync, lstatSync, readFileSync } from "node:fs";
import { pathToFileURL } from "node:url";
import { z } from "zod";
import { pullRequestSchema } from "../schemas/review.js";

const retry = "ai-cr:review";
const passed = "ai-cr:passed";
const failed = "ai-cr:failed";
const sha = z.string().regex(/^[a-f0-9]{40}$/).refine(value => !/^0+$/.test(value));
const id = z.string().regex(/^[1-9]\d*$/);
const contextSchema = z.object({
  repository: z.string().regex(/^[\w.-]+\/[\w.-]+$/),
  runId: id,
  attempt: id,
  event: z.object({
    action: z.enum(["opened", "labeled", "synchronize"]),
    label: z.object({ name: z.string() }).optional(),
    number: z.number().int().positive(),
    pull_request: z.object({
      head: z.object({ sha }),
      base: z.object({ ref: z.literal("main"), sha }),
    }),
  }),
});
type Context = z.infer<typeof contextSchema>;
type Request = (method: "GET" | "POST" | "DELETE", path: string, data?: unknown) => Promise<unknown>;

const pullSchema = z.object({
  state: z.string(),
  base: z.object({ ref: z.string(), sha }),
  head: z.object({ sha }),
  labels: z.array(z.object({ name: z.string() })),
});
const resultSchema = z.discriminatedUnion("status", [
  z.strictObject({ status: z.literal("incomplete") }),
  z.strictObject({ status: z.literal("skipped"), head: sha }),
  z.strictObject({
    status: z.literal("reviewed"), head: sha,
    review: pullRequestSchema.extend({ passed: z.boolean() }),
  }),
]);

function github(repository: string, token: string): Request {
  return async (method, path, data) => {
    const response = await fetch("https://api.github.com/repos/" + repository + path, {
      method, redirect: "error", signal: AbortSignal.timeout(30000),
      headers: {
        Authorization: "Bearer " + token,
        Accept: "application/vnd.github+json",
        "Content-Type": "application/json",
      },
      body: data === undefined ? undefined : JSON.stringify(data),
    });
    if (!response.ok) throw new Error("GitHub request failed.");
    return method === "GET" ? response.json() : undefined;
  };
}

function target({ event }: Context, request: Request) {
  const issue = "/issues/" + event.number;
  const current = async () => {
    const pr = pullSchema.parse(await request("GET", "/pulls/" + event.number));
    if (pr.state !== "open" || pr.base.ref !== "main"
      || pr.base.sha !== event.pull_request.base.sha || pr.head.sha !== event.pull_request.head.sha) return null;
    return new Set(pr.labels.map(label => label.name));
  };
  const remove = (name: string) => request("DELETE", issue + "/labels/" + encodeURIComponent(name));
  const clear = async (labels: Set<string>) => {
    for (const name of [passed, failed]) if (labels.has(name)) await remove(name);
  };
  return { issue, current, remove, clear };
}

// Consume the command before classification, even for an out-of-scope change.
export async function consume(context: Context, request: Request) {
  const { event } = context;
  if (event.action === "labeled" && event.label?.name !== retry) return false;
  const pr = target(context, request);
  const labels = await pr.current();
  if (!labels) return false;
  // GitHub may replace a queued labeled event with a later synchronize.
  // The live label represents an explicit request for this current revision.
  const pending = labels.has(retry);
  if (event.action === "labeled" && !pending) return false;
  if (pending) await pr.remove(retry);
  await pr.clear(labels);
  return event.action === "opened" || pending;
}

// Keep untrusted text on one line inside an inline code span. No user-supplied
// Markdown, HTML, mentions, hidden bidi overrides or links become active.
function literal(text: string) {
  const safe = text.replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]/gu, " ")
    .replaceAll("`", "'").replaceAll("@", "＠").replaceAll("<", "‹").replaceAll(">", "›")
    .replaceAll("![", "！[");
  return "`" + safe + "`";
}

function report(context: Context, artifact: unknown) {
  const { repository, runId, attempt, event } = context;
  const head = event.pull_request.head.sha;
  const marker = `<!-- ai-cr:${runId}:${attempt} -->`;
  const link = `https://github.com/${repository}/actions/runs/${runId}/attempts/${attempt}`;
  const header = [marker, `AI code review · \`${head}\` · [Run ${runId}, attempt ${attempt}](${link})`, ""];
  const unavailable = (reason: string, technical = false) => ({
    marker, body: [...header, "**No verdict** — " + reason].join("\n"), label: null, technical,
  });
  const result = resultSchema.safeParse(artifact);
  const invalid = () => unavailable("Review unavailable due to a technical error. Check the workflow run.", true);
  if (!result.success) return invalid();
  const data = result.data;
  if (data.status === "incomplete") return unavailable("A complete text diff was not available.");
  if (data.head !== head) return invalid();
  if (data.status === "skipped") return unavailable("No application or test changes in scope.");
  const { scores, summary, findings } = data.review;
  const ok = Object.values(scores).every(({ score }) => score >= 7);
  const lines = [...header, ok ? "**Passed**" : "**Failed**", "", literal(summary), ""];
  for (const [name, { score, rationale }] of Object.entries(scores)) {
    lines.push(`- **${name}: ${score}/10** — ${literal(rationale)}`);
  }
  lines.push("", "**Findings**");
  if (!findings.length) lines.push("No findings reported.");
  for (const { severity, file, line, message } of findings) {
    lines.push(`- **${severity}** ${literal(file + ":" + line)} — ${literal(message)}`);
  }
  const body = lines.join("\n");
  if (body.length > 60000) return invalid();
  return { marker, body, label: ok ? passed : failed, technical: false };
}

const commentsSchema = z.array(z.object({
  body: z.string().nullish(),
  user: z.object({ login: z.string(), type: z.string() }).nullable(),
}));

async function previousComment(path: string, marker: string, request: Request) {
  for (let page = 1; ; page++) {
    const comments = commentsSchema.parse(await request("GET", path + "?per_page=100&page=" + page));
    const existing = comments.find(({ user, body }) => user?.login === "github-actions[bot]"
      && user.type === "Bot" && body?.startsWith(marker + "\n"));
    if (existing || comments.length < 100) return existing;
  }
}

export async function publish(context: Context, artifact: unknown, request: Request, requested = false) {
  const { event } = context;
  if ((event.action === "synchronize" && !requested) || (event.action === "labeled" && event.label?.name !== retry)) return;
  const pr = target(context, request);
  const { marker, body, label, technical } = report(context, artifact);
  const path = pr.issue + "/comments";
  const existing = await previousComment(path, marker, request);
  const labels = await pr.current();
  if (!labels) return;
  await pr.clear(labels);
  if (existing && existing.body !== body) throw new Error("Conflicting result for this attempt.");
  if (!existing) await request("POST", path, { body });
  if (technical) throw new Error("Review unavailable.");
  if (!label || !await pr.current()) return;
  try {
    await request("POST", pr.issue + "/labels", { labels: [label] });
    if (await pr.current()) return;
  } catch {
    // A lost response may still mean the label was applied.
    await pr.remove(label).catch(() => undefined);
    throw new Error("Could not confirm review label.");
  }
  await pr.remove(label);
}

function readResult(path: string) {
  try {
    const stat = lstatSync(path);
    if (!stat.isFile() || stat.size > 32 * 1024) return undefined;
    return JSON.parse(readFileSync(path, "utf8"));
  } catch {
    return undefined;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    const context = contextSchema.parse({
      repository: process.env.GITHUB_REPOSITORY,
      runId: process.env.GITHUB_RUN_ID,
      attempt: process.env.GITHUB_RUN_ATTEMPT,
      event: JSON.parse(readFileSync(process.env.GITHUB_EVENT_PATH!, "utf8")),
    });
    const request = github(context.repository, z.string().trim().min(1).parse(process.env.GITHUB_TOKEN));
    const mode = process.argv[2];
    if (mode === "consume" || mode === "prepare") {
      const review = await consume(context, request);
      appendFileSync(process.env.GITHUB_OUTPUT!, "review=" + review + "\n");
    } else if (mode === "publish") {
      await publish(context, readResult(process.argv[3]), request, process.env.REVIEW_REQUESTED === "true");
    } else {
      throw new Error("Unknown publisher mode.");
    }
  } catch {
    console.error("AI review publication failed. Check the workflow permissions and review job.");
    process.exitCode = 1;
  }
}
