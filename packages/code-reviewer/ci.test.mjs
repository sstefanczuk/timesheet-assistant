import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdirSync, mkdtempSync, renameSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import test from "node:test";
import { MockLanguageModelV3 } from "ai/test";
import { patchLimit, prepare } from "./dist/ci/diff.js";
import { analyze, checkTools } from "./dist/ci/run.js";

const head = "b".repeat(40);
const base = "a".repeat(40);
const event = {
  number: 12, pull_request: {
    title: "PR", body: null, base: { ref: "main", sha: base }, head: { sha: head },
  },
};
const path = "src/TimesheetAssistant/a.cs";
const header = "diff --git a/" + path + " b/" + path + "\n--- a/" + path + "\n+++ b/" + path + "\n@@ -0,0 +1 @@\n+";
const patch = header + "é\n";

function fixture(paths, content = patch, fetched = head) {
  return args => {
    if (args[0] === "fetch") return "";
    if (args[0] === "rev-parse") return args[1] === "FETCH_HEAD" ? fetched : "false";
    if (args[0] === "merge-base") return base;
    if (args.includes("--name-only")) return paths.join("\0") + "\0";
    return content;
  };
}

test("skips docs and tools; includes app assets, projects, Core and tests", async () => {
  const model = new MockLanguageModelV3({});
  for (const excluded of [["context/a.md", path + ".MD", "src/TimesheetAssistant/docs/a.cs"],
    ["packages/code-reviewer/a.ts", "scripts/test.cjs", ".github/actions/action.yml"]]) {
    const data = prepare(event, fixture(excluded));
    assert.deepEqual(await analyze(data, model), { status: "skipped", head });
  }
  for (const file of ["TimesheetAssistant/Page.razor", "TimesheetAssistant/Page.css",
    "TimesheetAssistant/Resources/a.svg", "TimesheetAssistant/App.csproj",
    "TimesheetAssistant.Core/A.cs", "TimesheetAssistant.UnitTests/A.cs", "TimesheetAssistant.UiTests/A.cs"]) {
    assert.equal(prepare(event, fixture(["src/" + file])).status, "ready");
  }
  assert.equal(model.doGenerateCalls.length, 0);
});

test("rejects invalid PR coordinates before fetch, stale refs and missing history", () => {
  let calls = 0;
  for (const bad of [{ ...event, number: "12;echo" }, { ...event, number: -1 },
    { ...event, pull_request: { ...event.pull_request, head: { sha: "--help" } } },
    { ...event, pull_request: { ...event.pull_request, base: { ref: "main", sha: "0".repeat(40) } } }]) {
    assert.equal(prepare(bad, () => { calls++; }).status, "incomplete");
  }
  assert.equal(calls, 0);
  assert.equal(prepare(event, fixture([path], patch, base)).status, "incomplete");
  assert.equal(prepare(event, () => { throw new Error("Missing history"); }).status, "incomplete");
});

test("uses UTF-8 bytes, not JS string length, at the exact 64 KiB boundary", () => {
  for (const delta of [-1, 0, 1]) {
    const padded = header + "x".repeat(patchLimit - Buffer.byteLength(patch) + delta) + "é\n";
    assert.equal(prepare(event, fixture([path], padded)).status, delta > 0 ? "incomplete" : "ready");
  }
});

test("rejects binary, truncated and missing patches without inference", async () => {
  const model = new MockLanguageModelV3({});
  for (const bad of ["", patch.trimEnd(), header.slice(0, -1), patch.replace("+1 @@", "+1,2 @@"),
    "diff --git a/a b/a\nBinary files a/a and b/a differ\n"]) {
    const data = prepare(event, fixture([path], bad));
    assert.deepEqual(await analyze(data, model), { status: "incomplete" });
  }
  assert.equal(model.doGenerateCalls.length, 0);
});

test("real PR ref: mixed rename, deletion, unusual literal paths and no head checkout", t => {
  const root = mkdtempSync(join(tmpdir(), "review-git-"));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  const git = (...args) => execFileSync("git", args, {
    cwd: root, encoding: "utf8", stdio: ["ignore", "pipe", "pipe"],
  });
  const put = (file, value) => {
    mkdirSync(dirname(join(root, file)), { recursive: true });
    writeFileSync(join(root, file), value);
  };
  git("init", "-b", "main");
  git("config", "user.name", "Fixture");
  git("config", "user.email", "fixture@example.invalid");
  git("config", "commit.gpgsign", "false");
  put(path, "old\n");
  put("other.txt", "incoming\n");
  git("add", "--", "src", "other.txt");
  git("commit", "-m", "Base");
  const start = git("rev-parse", "HEAD").trim();
  git("switch", "-c", "change");
  renameSync(join(root, path), join(root, "removed.txt"));
  renameSync(join(root, "other.txt"), join(root, "src/TimesheetAssistant/ż [1] $.cs"));
  put("src/TimesheetAssistant/AGENTS.md", "excluded\n");
  put("tools.js", "excluded\n");
  git("add", "--", "src", "other.txt", "removed.txt", "tools.js");
  git("commit", "-m", "Change");
  const end = git("rev-parse", "HEAD").trim();
  git("update-ref", "refs/pull/12/head", end);
  git("switch", "main");
  git("remote", "add", "origin", ".");
  const data = prepare({ ...event, pull_request: {
    ...event.pull_request, base: { ref: "main", sha: start }, head: { sha: end },
  } }, args => git(...args));
  assert.equal(data.status, "ready");
  assert.match(data.patch, /-old\n/);
  assert.match(data.patch, /\+incoming\n/);
  assert.doesNotMatch(data.patch, /excluded|other\.txt|removed\.txt/);
  assert.equal(git("rev-parse", "HEAD").trim(), start);
});

test("rejects missing tool checks, enabled execution or active MCP servers", () => {
  const features = ["shell_tool", "code_mode_host", "multi_agent", "multi_agent_v2", "apps", "plugins"]
    .map(name => name + " stable false").join("\n");
  checkTools(features, "[]");
  assert.throws(() => checkTools("", "[]"));
  assert.throws(() => checkTools(features.replace("false", "true"), "[]"));
  assert.throws(() => checkTools(features, "[{}]"));
});

test("mock inference produces a bounded report without forwarding input metadata", async () => {
  const data = prepare(event, fixture([path]));
  const scores = Object.fromEntries(["correctness", "security", "readability", "testAdequacy"]
    .map(name => [name, { score: 8, rationale: "Good." }]));
  const model = summary => new MockLanguageModelV3({
    doGenerate: async () => ({
      content: [{ type: "text", text: JSON.stringify({ summary, findings: [], scores }) }],
      finishReason: { unified: "stop" }, usage: { inputTokens: {}, outputTokens: {} }, warnings: [],
    }),
  });
  assert.deepEqual(await analyze(data, model("OK")), {
    status: "reviewed", head, review: { summary: "OK", findings: [], scores, passed: true },
  });
  await assert.rejects(analyze(data, model("é".repeat(17000))), /too large/);
});
