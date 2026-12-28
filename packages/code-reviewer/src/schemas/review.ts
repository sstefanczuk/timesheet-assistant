import { z } from "zod";

export const findingSchema = z.object({
  file: z.string(),
  line: z.number().int().positive(),
  severity: z.enum(["low", "medium", "high"]),
  message: z.string(),
});

export const reviewSchema = z.object({
  findings: z.array(findingSchema),
});

export type Review = z.infer<typeof reviewSchema>;

const criterionSchema = z.strictObject({
  score: z.number().int().min(1).max(10),
  rationale: z.string().trim().min(1).max(500),
});

export const pullRequestSchema = z.strictObject({
  summary: z.string().trim().min(1),
  findings: reviewSchema.shape.findings,
  scores: z.strictObject({
    correctness: criterionSchema,
    security: criterionSchema,
    readability: criterionSchema,
    testAdequacy: criterionSchema,
  }),
});
