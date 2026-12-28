# CI code review — verification, 2026-12-28

## Local phase 4 checks

Working tree based on 27d1604; the workflow is not part of that commit.

- PASS: actionlint 1.7.12 on [ai-review.yml](../../../.github/workflows/ai-review.yml). Verified checkout v6.0.3, upload-artifact v7.0.2 and download-artifact v8.0.2 against official action repositories. Rechecked lint and both workflow test files after selecting Node 24 artifact actions in response to the Windows CI deprecation warning.
- PASS: `node --test scripts/ai-review.test.cjs` (5/5) and `node --test scripts/classify-docs-only.test.cjs` (4/4). A local change from base SHA to head SHA failed the trusted-checkout test. Restored the staged file and reran successfully.
- PASS: in [code-reviewer](../../../packages/code-reviewer/), `npm ci --ignore-scripts --no-audit --no-fund`, `npm run typecheck`, `npm test` (33/33). Includes recovery of a pending retry on synchronize and clearing without inference when no request exists.
- PASS: temporary shallow Git clone and synthetic PR ref. The compiled preparation CLI fetched the head, kept the checked-out base, bound the result to the requested head and wrote `status=ready` to GITHUB_OUTPUT.

## Hosted evidence

[PR #20](https://github.com/sstefanczuk/timesheet-assistant/pull/20) merged the earlier agent. [PR #21](https://github.com/sstefanczuk/timesheet-assistant/pull/21) delivers phases 1–3, not the new workflow. Updated head: 208a9f50535ce37361f8ee0a090efa164330d5a9; base: 87408f49e8fcdc9e83a8a042d83f5ab7a8711b64.

[Windows preview run 52281753225](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52281753225) passed classify, full-build (146/146 pure unit tests) and build for that updated head. Release skipped. No hosted reviewer run was expected on this PR.

The branch protection API returned `build` as the required check before rollout. The repository secret list did not contain OPENAI_API_KEY at preflight. No API credentials were copied or printed.

## Pending after workflow deployment

Record PR and run links, head SHA, inference status and observed comment/labels for each case. Windows CI is not evidence that the reviewer ran.

| Case | Expected observation | Status |
|---|---|---|
| Application and test-only PRs | Separate reviews with scores, head and one verdict each | Pending |
| Documentation | Skip explanation, no inference or verdict | Pending |
| Fork | Trusted base checkout, review scoped to changed code | Pending |
| Retry label | Command consumed, new history entry and current verdict | Pending |
| Push without retry | Old verdict cleared, no new inference | Pending |
| Controlled error | No verdict, safe explanation, unsuccessful technical job | Pending |
| Protection | Required build unchanged and independent | Pending post-rollout |
