import type { LanguageModel } from "ai";
import { createReviewer } from "./agent.js";
import { createReviewModel } from "./model.js";
import type { Review } from "./schemas/review.js";
import { validateLocations } from "./patch.js";

export { createReviewer, reviewer } from "./agent.js";
export { pullRequestSchema, reviewSchema, type Review } from "./schemas/review.js";

export async function reviewDiff(
  diff: string,
  model: LanguageModel = createReviewModel(),
): Promise<Review> {
  if (!diff.trim()) throw new Error("A non-empty diff is required.");

  const { output } = await createReviewer(model).generate({ prompt: diff });
  return output;
}

export interface PullRequestInput {
  title: string;
  description: string | null;
  patch: string;
}

export async function reviewPullRequest(
  { title, description, patch }: PullRequestInput,
  model: LanguageModel = createReviewModel("ci"),
) {
  if (!patch.trim()) throw new Error("A non-empty patch is required.");
  const characters = Array.from(description ?? "");
  const prompt = JSON.stringify({
    title,
    description: characters.slice(0, 2000).join(""),
    descriptionTruncated: characters.length > 2000,
    patch,
  });
  const { output } = await createReviewer(model, "pr").generate({ prompt });
  validateLocations(patch, output.findings);
  const passed = Object.values(output.scores).every(({ score }) => score >= 7);
  return { ...output, passed };
}
