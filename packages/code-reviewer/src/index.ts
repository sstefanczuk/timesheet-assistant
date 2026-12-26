import type { LanguageModel } from "ai";
import { createReviewer } from "./agent.js";
import { createReviewModel } from "./model.js";
import type { Review } from "./schemas/review.js";

export { createReviewer, reviewer } from "./agent.js";
export { reviewSchema, type Review } from "./schemas/review.js";

export async function reviewDiff(
  diff: string,
  model: LanguageModel = createReviewModel(),
): Promise<Review> {
  if (!diff.trim()) throw new Error("A non-empty diff is required.");

  const { output } = await createReviewer(model).generate({ prompt: diff });
  return output;
}
