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

### Rollout update

- [PR #21](https://github.com/sstefanczuk/timesheet-assistant/pull/21) merged into main as ce30a622ab32df1504cc22803a2b4b9d54462f0c. A subsequent secret-name check confirmed OPENAI_API_KEY exists; this does not establish model access.
- Created and checked ai-cr:passed (2DA44E), ai-cr:failed (CF222E) and ai-cr:review (0969DA). No fork or organization for a cross-repository fixture was listed at preflight.
- [PR #22](https://github.com/sstefanczuk/timesheet-assistant/pull/22) at c0d3e5bdc65a83ba12d263dccbd9dbff592d14ee passed [Windows preview](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52297546265) and merged as efe6e55e6cc576cd55840df97aa5ec98d8c4b8ba. The required check remained build.
- GitHub blocked [initial startup](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52298967029) by default on the public repository. Approved Actions policy 42722 permits pull_request_target for .github/workflows/ai-review.yml specifically.
- [Docs #23](https://github.com/sstefanczuk/timesheet-assistant/pull/23), e54584875bc90f2e3ebff04466869f9469ceb02a: [label retry](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52299482101) skipped inference and posted No verdict. [Push](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52300145551) to 821de4468a1e2f84036e18dff667baa4de3dfe02 ran consume and skipped preparation, inference and publication.
- [Application #24](https://github.com/sstefanczuk/timesheet-assistant/pull/24), eb78c40aab8dab7678bff4e5ff9dd75994dda541: [retry](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52299501397) reached inference but failed. [Tests #25](https://github.com/sstefanczuk/timesheet-assistant/pull/25), 034fa698a9499b45e988c1406a19e9c9916ab744: [automatic review](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52299575464) also failed at inference. Both posted a technical error without a verdict.
- [Isolated probe](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52300068886): disabled tools confirmed, zero MCP servers, model metadata HTTP 200, Responses API HTTP 429. This probe does not establish a successful review.

- [Repeat probe](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52353000281): metadata 200, generation 429 classified as quota/billing, not a transient request-rate limit. Verify the API project's available credits and limits before another paid review.

## Hosted retries after API funding

- [Application run](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52356946838) on eb78c40aab8dab7678bff4e5ff9dd75994dda541: [comment](https://github.com/sstefanczuk/timesheet-assistant/pull/24#issuecomment-8159996344) scored 7/7/7/7. Only ai-cr:passed remained.
- [Test-only run](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52357287254) on 034fa698a9499b45e988c1406a19e9c9916ab744: [comment](https://github.com/sstefanczuk/timesheet-assistant/pull/25#issuecomment-8160055340) scored 7/7/8/7. Only ai-cr:passed remained. Both PRs retained the prior technical-error comment and gained a second comment.
- [Push on #24](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/52357367946) to 9a54cd7538c11becbbc323b969a9e6c65381a94f removed the green verdict. Two comments remained, no labels; consume succeeded and prepare, infer and publish were skipped.

## Verification matrix

| Case | Expected observation | Status |
|---|---|---|
| Application and test-only PRs | Separate reviews with scores, head and one verdict each | Passed on retry |
| Documentation | Skip explanation, no inference or verdict | Passed on retry |
| Fork | Trusted base checkout, review scoped to changed code | Blocked: no fork or second owner available |
| Retry label | Command consumed, new history entry and current verdict | Passed |
| Push without retry | Old verdict cleared, no new inference | Passed |
| Controlled error | No verdict, safe explanation, unsuccessful technical job | Observed during real quota errors; no injected outage |
| Protection | Required build unchanged and independent | Passed |
