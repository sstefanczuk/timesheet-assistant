import { execFileSync } from "node:child_process";
import { mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
import type { LanguageModel } from "ai";
import { reviewPullRequest } from "../index.js";
import { preparedSchema } from "./diff.js";

const disabled = ["shell_tool", "code_mode_host", "multi_agent", "multi_agent_v2", "apps", "plugins"];

export function checkTools(features: string, servers: string) {
  const mcp: unknown = JSON.parse(servers);
  if (!Array.isArray(mcp) || mcp.length !== 0 ||
      !disabled.every(name => new RegExp("^" + name + "\\s+.*\\sfalse\\s*$", "m").test(features))) {
    throw new Error("Unsafe reviewer configuration.");
  }
}

// This runs exclusively in the disposable adapter process, not in library callers.
function isolate(root: string) {
  const cwd = join(root, "work");
  const home = join(root, "home");
  mkdirSync(cwd);
  mkdirSync(home);
  process.chdir(cwd);
  for (const key of Object.keys(process.env)) {
    if (!/^(PATH|SYSTEMROOT|TEMP|TMP|TMPDIR|OPENAI_API_KEY|CODEX_MODEL)$/i.test(key)) delete process.env[key];
  }
  process.env.CODEX_HOME = home;
  process.env.HOME = home;
  const config = [
    'web_search = "disabled"', "mcp_servers = {}", "[features]",
    "unified_exec = false", ...disabled.map(name => name + " = false"),
  ];
  writeFileSync(join(home, "config.toml"), config.join("\n"));
  const cli = createRequire(import.meta.url).resolve("@openai/codex/bin/codex.js");
  const probe = (...args: string[]) => execFileSync(process.execPath, [cli, ...args], {
    encoding: "utf8", stdio: ["ignore", "pipe", "pipe"], timeout: 30000,
    env: { ...process.env, OPENAI_API_KEY: "" },
  });
  checkTools(probe("features", "list"), probe("mcp", "list", "--json"));
}

export async function analyze(input: unknown, model?: LanguageModel) {
  const prepared = preparedSchema.parse(input);
  if (prepared.status !== "ready") return prepared;
  const review = await reviewPullRequest(prepared, model);
  const result = { status: "reviewed", head: prepared.head, review };
  if (Buffer.byteLength(JSON.stringify(result)) > 32 * 1024) throw new Error("Review too large.");
  return result;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const root = mkdtempSync(join(tmpdir(), "ai-review-"));
  const original = process.cwd();
  try {
    const input = resolve(process.argv[2]);
    const output = resolve(process.argv[3]);
    if (statSync(input).size > 1024 * 1024) throw new Error("Input too large.");
    const prepared = preparedSchema.parse(JSON.parse(readFileSync(input, "utf8")));
    if (prepared.status === "ready") isolate(root);
    const result = await analyze(prepared);
    writeFileSync(output, JSON.stringify(result), { flag: "wx", mode: 0o600 });
  } catch {
    // Provider errors can contain prompts or secrets. The publisher handles failed jobs.
    console.error("Review unavailable.");
    process.exitCode = 1;
  } finally {
    process.chdir(original);
    rmSync(root, { recursive: true, force: true });
  }
}
