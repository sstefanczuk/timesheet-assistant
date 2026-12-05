# Docs-only CI optimization — Plan Brief

> Full plan: `context/changes/docs-only-ci-optimization/plan.md`

## What & Why

Skip expensive Windows builds and preview releases for documentation-only changes while keeping the required PR check reliable.

## Starting Point

The Windows workflow always builds and packages; pushes to main can publish a preview. The protected check is named `build` and releases require an exact merged PR.

## Desired End State

Documentation-only changes receive a lightweight successful check and no release. Mixed or non-documentation changes keep the full validation and release path; uncertain classification fails closed.

## Key Decisions Made

| Decision | Choice | Why |
| --- | --- | --- |
| Required check | Always-run aggregate named `build` | Keeps the protected check present and reflects upstream failures. |
| Documentation | Root Markdown and `context/` Markdown only | A narrow allowlist avoids skipping builds for source or configuration. |
| Change range | Full PR base-to-head or push before-to-after, including both rename paths | Mixed and multi-commit changes must not be missed. |
| Manual dispatch | Full build | There is no proven documentation-only change range. |
| Verification | Focused Node and workflow checks; no UI tests | The change concerns pipeline behavior. |

## Scope

**In scope:** classification, workflow gate, release dependencies and focused regression checks.

**Out of scope:** product changes, branch-protection changes, UI tests and the deferred F-01 gate.

## Architecture / Approach

A lightweight classifier feeds a conditional expensive build and an always-evaluated required `build` aggregate. The release requires a successful full build and the existing exact-SHA eligibility check.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. Classify changes and preserve the required gate | Docs-only fast path and safe full path | A skipped or failed dependency must not yield a false green required check. |

**Prerequisites:** Existing workflow and Node test runner; GitHub access for hosted verification if available.
**Estimated effort:** One short implementation session.

## Open Risks & Assumptions

- The required check identity must remain `build`; confirm it against branch protection before merge.
- Local checks cannot establish actual hosted GitHub behavior; record missing hosted evidence separately.

## Success Criteria (Summary)

- Docs-only changes avoid the expensive build and release while the required check completes.
- Mixed changes receive the full build; classification and build failures block the required check.
- Focused non-UI checks pass; release retains exact-SHA eligibility.
