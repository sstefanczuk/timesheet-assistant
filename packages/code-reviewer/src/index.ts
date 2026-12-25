import { generateText, Output, type LanguageModel } from "ai";
import { createReviewModel } from "./model.js";
import { reviewInstructions } from "./prompts/review.js";
import { reviewSchema, type Review } from "./schemas/review.js";

export { reviewSchema, type Review };

export async function reviewDiff(
  diff: string,
  model: LanguageModel = createReviewModel(),
): Promise<Review> {
  if (!diff.trim()) throw new Error("A non-empty diff is required.");

  const { output } = await generateText({
    model,
    system: reviewInstructions,
    prompt: diff,
    output: Output.object({ schema: reviewSchema }),
  });
  return output;
}
