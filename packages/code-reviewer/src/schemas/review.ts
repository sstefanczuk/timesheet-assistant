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
