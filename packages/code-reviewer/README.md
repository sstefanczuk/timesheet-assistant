# Code reviewer

Run `npm ci`, `npm run typecheck` and `npm test` in this directory. Tests use mock models.

- `reviewDiff(diff)` keeps local ChatGPT authentication and returns findings.
- `reviewPullRequest({ title, description, patch })` defaults to the CI profile.
  Supply `OPENAI_API_KEY` as a step secret. The provider passes it to Codex exec
  as both `CODEX_API_KEY` and `OPENAI_API_KEY` with API login forced. Do not log model settings.
  No personal session is required. Set `CODEX_MODEL` to an API-enabled model;
  the shared default is `gpt-6-sol`. Verify access on the runner using a small
  controlled patch before enabling automatic reviews. Local mock tests do not
  establish hosted access.
- Both functions accept an optional second argument for model injection.

Pass a complete unified Git patch with standard a/ and b/ prefixes and
`git -c core.quotePath=false diff`. The caller must filter paths and limit
patch size before inference. The description is capped at 2000 Unicode code
points. Findings must cite added lines. A valid report includes summary,
findings, scores and a boolean `passed` (each score at least 7/10). Treat
exceptions as unavailable reviews, not negative verdicts.

## CI files (trusted base checkout)

After building, run `node dist/ci/diff.js OUTPUT` in the preparation job with
GITHUB_EVENT_PATH pointing to the PR event. Use a fresh checkout with
persist-credentials disabled. For private repositories supply a read-only
authorization header for the origin URL via GIT_CONFIG_COUNT, GIT_CONFIG_KEY_0
and GIT_CONFIG_VALUE_0 scoped to this preparation step. Never persist it.
Forward the prepared JSON as data, not a workflow expression. The composite
action takes absolute input-path and result-path and an api-key. Use a
separate inference job without Git write permissions. A skipped or incomplete
input produces no verdict; an adapter failure exits nonzero without a report.

## Publishing (trusted GitHub Actions job)

Use the built package with a job-scoped `GITHUB_TOKEN` (pull-requests: write)
and the standard GitHub event, repository, run ID and attempt variables. Serialize
operations per PR. Do not pass this token to the model.

1. Run `node dist/ci/publish.js consume` before classification. It removes the
   retry label for a requested retry and writes `review=true` or `review=false`
   to GITHUB_OUTPUT. A synchronize event clears the verdict without a review.
2. For `review=true`, run `node dist/ci/publish.js publish RESULT` even if the
   analysis failed. Use the current attempt's result path, missing on failure.
   The publisher appends a comment for the event SHA and reconciles the labels.
   A negative score is successful publication. An invalid or missing result
   reports a technical error without a verdict and exits nonzero.

Retry a failed publication with the same run ID, attempt and artifact to reuse
the bot comment. A new attempt creates a new history entry. Comments and labels
are separate REST writes; after a GitHub outage check their state and retry.
