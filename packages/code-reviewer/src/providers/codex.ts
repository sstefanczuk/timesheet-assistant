import { createCodexExec } from "ai-sdk-provider-codex-cli";

export const codexProvider = createCodexExec({
  defaultSettings: {
    sandboxMode: "read-only",
    approvalMode: "never",
    configOverrides: { forced_login_method: "chatgpt" },
    env: { OPENAI_API_KEY: "", CODEX_API_KEY: "" },
  },
});

export function createCiProvider(apiKey: string | undefined) {
  const key = apiKey?.trim();
  if (!key) throw new Error("OPENAI_API_KEY is required for CI review.");

  return createCodexExec({
    defaultSettings: {
      sandboxMode: "read-only",
      approvalMode: "never",
      configOverrides: { forced_login_method: "api" },
      env: { OPENAI_API_KEY: key, CODEX_API_KEY: key },
    },
  });
}
