import type { Review } from "./schemas/review.js";

// Git unified diff, with core.quotePath=false. A source line can itself start
// with "++ ", so only interpret file headers outside the hunk body.
export function validateLocations(patch: string, findings: Review["findings"]) {
  const additions = new Map<string, Set<number>>();
  let file: string | undefined;
  let line = 0;
  let remaining = 0;
  for (const row of patch.split(/\r?\n/)) {
    if (row.startsWith("diff --git ")) {
      file = undefined;
      remaining = 0;
    } else if (remaining > 0) {
      if (row.startsWith("+") || row.startsWith(" ")) {
        if (row.startsWith("+") && file) additions.get(file)!.add(line);
        line++;
        remaining--;
      }
    } else if (row.startsWith("+++ ")) {
      const path = row.slice(4).replace(/\t$/, "");
      const decoded = path.startsWith('"') ? JSON.parse(path) : path;
      file = decoded.startsWith("b/") ? decoded.slice(2) : undefined;
      if (file) additions.set(file, new Set());
    } else if (row.startsWith("@@ ")) {
      const hunk = /^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@/.exec(row);
      if (!hunk) throw new Error("Invalid patch hunk.");
      line = Number(hunk[1]);
      remaining = Number(hunk[2] ?? 1);
    }
  }
  for (const finding of findings) {
    if (!additions.get(finding.file)?.has(finding.line)) {
      throw new Error("Finding does not reference an added line in the patch.");
    }
  }
}
