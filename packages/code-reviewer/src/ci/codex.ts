// The provider has no option for --no-subagents. The legacy multi_agent
// feature alone does not disable delegation on newer models.
if (process.argv[2] !== "exec") throw new Error("Expected codex exec.");
process.argv.splice(3, 0, "--no-subagents", "--ephemeral");
await import(import.meta.resolve("@openai/codex/bin/codex.js"));
