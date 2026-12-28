import { Output, ToolLoopAgent, type LanguageModel } from "ai";
import { createReviewModel } from "./model.js";
import { pullRequestInstructions, reviewInstructions } from "./prompts/review.js";
import { pullRequestSchema, reviewSchema } from "./schemas/review.js";

function diffReviewer(model: LanguageModel) {
  return new ToolLoopAgent({
    model,
    instructions: reviewInstructions,
    output: Output.object({ schema: reviewSchema }),
  });
}

function pullRequestReviewer(model: LanguageModel) {
  return new ToolLoopAgent({
    model,
    instructions: pullRequestInstructions,
    output: Output.object({ schema: pullRequestSchema }),
    maxRetries: 0,
  });
}

export function createReviewer(model: LanguageModel): ReturnType<typeof diffReviewer>;
export function createReviewer(model: LanguageModel, mode: "pr"): ReturnType<typeof pullRequestReviewer>;
export function createReviewer(model: LanguageModel, mode?: "pr") {
  return mode === "pr" ? pullRequestReviewer(model) : diffReviewer(model);
}

export const reviewer = createReviewer(createReviewModel());
