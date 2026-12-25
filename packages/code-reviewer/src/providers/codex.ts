import { createCodexExec } from "ai-sdk-provider-codex-cli";

export const codexProvider = createCodexExec({
  defaultSettings: {
    sandboxMode: "read-only",
    approvalMode: "never",
    configOverrides: { forced_login_method: "chatgpt" },
    env: { OPENAI_API_KEY: "", CODEX_API_KEY: "" },
  },
});
