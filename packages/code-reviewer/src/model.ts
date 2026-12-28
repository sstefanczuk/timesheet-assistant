import { codexProvider, createCiProvider } from "./providers/codex.js";

export function createReviewModel(profile: "local" | "ci" = "local") {
  const provider = profile === "ci" ? createCiProvider(process.env.OPENAI_API_KEY) : codexProvider;
  return provider(process.env.CODEX_MODEL || "gpt-6-sol");
}
