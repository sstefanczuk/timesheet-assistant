import { Output, ToolLoopAgent, type LanguageModel } from "ai";
import { createReviewModel } from "./model.js";
import { reviewInstructions } from "./prompts/review.js";
import { reviewSchema } from "./schemas/review.js";

export function createReviewer(model: LanguageModel) {
  return new ToolLoopAgent({
    model,
    instructions: reviewInstructions,
    output: Output.object({ schema: reviewSchema }),
  });
}

export const reviewer = createReviewer(createReviewModel());
