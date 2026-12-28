---
date: 2026-12-26T08:34:32.8550917+01:00
researcher: Codex
git_commit: b9b742db22eb785c8c976f3ee940aef7a5344a40
branch: feature/ai-code-review-agent
repository: sstefanczuk/timesheet-assistant
topic: "AI review on pull request creation and label retry"
tags: [research, codebase, github-actions, code-reviewer]
status: complete
last_updated: 2026-12-26
last_updated_by: Codex
---

# Research: AI review on pull request creation and label retry

**Date**: 2026-12-26T08:34:32.8550917+01:00
**Researcher**: Codex
**Git Commit**: b9b742db22eb785c8c976f3ee940aef7a5344a40
**Branch**: feature/ai-code-review-agent
**Repository**: sstefanczuk/timesheet-assistant

## Research Question

What can the current reviewer and CI reuse to satisfy [requirements.md](./requirements.md), and what remains undecided? Requirements are local working-tree evidence, not part of the cited commit.

## Summary

The reviewer is a diff-to-findings library, not a scored PR reviewer. The main integration risks are the target branch mismatch, unattended authentication and safe handling of PR content with write access. The requested labels do not establish a merge gate.

## Detailed Findings

### Workflow and retry

- requirements.md:3 names master. The Windows workflow filters on main and AGENTS.md:16 documents protected main with required build. Local branch inventory showed main and origin/main, not master. Confirm the intended target before setting the filter.
- .github/workflows/windows.yml:3–16 grants read access and cancels superseded PR runs. Adding label events there could cancel an active build. Lines 23–36 and 91–114 show docs classification and the build gate. A separate workflow with its own concurrency group can cover docs PRs without changing that gate or release permissions.
- For requirements.md:3–4,30, use explicit opened and labeled activity types; on labeled compare the event label name to ai-cr:review, not membership in the PR label list. Filter before cancellation so result labels cannot interrupt review. A retained retry label must be removed before it can be added again. New commits and reopenings are not specified triggers. See [GitHub events](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#pull_request_target).

### Trust and execution

- Ordinary fork PR runs generally lack secrets and write access. A base-controlled pull_request_target workflow can comment on fork PRs but must not execute PR code. Load the composite, reviewer and locked dependencies from trusted code; retrieve the diff as data. Do not interpolate title, body, paths or model output into shell scripts. Keep write credentials away from model execution and validate output before publishing. See [GitHub secure use](https://docs.github.com/en/actions/reference/security/secure-use).
- Bootstrap constraint: git ls-tree origin/main packages/code-reviewer returned no entry at cached 7b1e470. A trusted-base workflow needs the package and action landed before it can exercise that path. The inspected HEAD .github tree contains workflows but no local composite. Live branch state, fork settings, secrets, label colors and hosted runs were not verified.
- packages/code-reviewer/package.json:4–14 defines ESM build, typecheck and test scripts, not a review command. A composite needs a callable adapter around the library. src/providers/codex.ts:3–9 forces ChatGPT login and clears OPENAI_API_KEY and CODEX_API_KEY. Injecting an API key alone does not configure this path. Unattended auth and model availability need runner evidence.

### Review contract and publication

- Within packages/code-reviewer, src/index.ts:9–16 rejects blank diffs and forwards the diff as the prompt. src/agent.ts:6–14 supplies instructions and structured output. For requirements.md:8–10, title needs an explicit data channel; description is undecided. Compare base/head via merge base, record the reviewed head SHA, and distinguish empty, binary, omitted or truncated patches from a clean review. Bound input cost and disclose incomplete coverage.
- src/schemas/review.ts:3–14 returns findings with file, positive integer line, severity and message. Severity is not a criterion score. requirements.md:14–21 specifies 1 (worst) through 10 (best), defers criteria and parks business alignment and architectural fit. A scored result needs validated criterion identities, coverage and bounds plus a deterministic verdict rule. A summary can be rendered from validated results rather than requiring free-form model output.
- requirements.md:25–30 calls for a summary comment and mutually exclusive red ai-cr:failed or green ai-cr:passed. GitHub exposes [issue comments](https://docs.github.com/en/rest/issues/comments) and [labels](https://docs.github.com/en/rest/issues/labels) for PRs. Scope publication to PR write access; pre-provision colors, preserve unrelated labels and reconcile the opposite result. Recheck the head before publishing; identify the SHA in the comment because later pushes may leave an older verdict visible. An auth error, timeout or invalid output does not establish a failed code score.

## Code References

- packages/code-reviewer/review.test.mjs:19–97 — mocked review, schema, prompt and failure behavior; not hosted workflow evidence.
- packages/code-reviewer/src/model.ts:4 — model selection via CODEX_MODEL with fallback.
- .github/workflows/windows.yml:28–36 — pinned checkout, credentials not persisted, Node helper.

## Architecture Insights

Keep event selection, permissions and cancellation in the caller; put reusable review steps in the composite. Test score boundaries, missing criteria, unrelated labels, repeated retries, stale heads, partial publication and provider errors with fixtures. A controlled hosted PR can then establish authentication, comment and label behavior independently of the Windows build. No builds or tests were run for this source investigation.

## Historical Context

[Tool-loop plan](../tool-loop-agent/plan.md#L53) explicitly preserved ChatGPT authentication and diff separation. The provider and entry point above support that history; CI authentication is a new decision.

## Related Research

No separate prior research was needed for the provider contract.

## Open Questions

- Is master literal or should the workflow follow main? Are fork and automated PRs eligible for paid inference, and which unattended credential is approved?
- Include the description under what budget? How should incomplete diffs be reported?
- Which criteria, score precision, aggregation and threshold determine pass/fail? Advisory labels or a required check?
- Who consumes the retry label? Update a bot-owned comment or append history? What happens to stale labels after a push or an unsuccessful retry?
