import { codexProvider } from "./providers/codex.js";

export function createReviewModel() {
  return codexProvider(process.env.CODEX_MODEL || "gpt-6-sol");
}
