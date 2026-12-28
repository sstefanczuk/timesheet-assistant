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
