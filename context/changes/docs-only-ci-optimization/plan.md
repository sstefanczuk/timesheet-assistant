# Docs-only CI optimization — Implementation Plan

## Overview

Avoid Windows builds, packaging and preview releases when a change contains only documentation, while retaining the required `build` check and the existing full path for all other changes.

## Current State Analysis

`.github/workflows/windows.yml` runs `build` for pull requests, pushes to main and manual dispatch; the job builds, tests, audits and packages, and `release` publishes on pushes. `scripts/verify-release-eligibility.cjs` requires an exact merged PR for a push SHA. Main requires the `build` check. The change brief is `change.md` beside this plan.

## Desired End State

A documentation-only PR gets a successful lightweight `build` check; its merge produces no package or release. A PR or push containing any other change follows the existing full validation and release rules. Classification failures cannot create a false green check or a release.

### Key Discoveries:

- `.github/workflows/windows.yml`: `build` is currently both the protected check and the expensive job; release depends on it.
- `scripts/verify-release-eligibility.cjs`: exact merged PR verification must remain mandatory before releases.
- `context/changes/docs-only-ci-optimization/change.md`: mixed changes must take the full path.

## What We're NOT Doing

- Running desktop UI tests or modifying the deferred F-01 gate.
- Changing branch protection, product code or release eligibility policy.
- Publishing a release as part of planning or inventing a broad documentation file-extension exemption.

## Implementation Approach

Always start the workflow and preserve one job named `build` as the required aggregate check. A lightweight classifier determines whether the complete change is documentation-only; a separate expensive job handles all other cases. The aggregate succeeds only if classification succeeded and either documentation-only was established or the expensive job succeeded. Release requires a successful expensive job and existing eligibility verification.

Use a conservative allowlist: Markdown files at repository root and under `context/` are documentation; everything else, including all of `src/`, workflows, scripts, and unknown paths, requires the full path. Evaluate both old and new names for renames. For PRs classify the complete base-to-head change; for pushes classify the complete event before-to-after range, including multiple commits. Treat missing or invalid SHAs, unavailable history, incomplete diffs, and classification errors as failures, never as documentation-only. Manual dispatch follows the full path. Do not rely on workflow-level path filters, which can leave the required check pending.

## Phase 1: Classify changes and preserve the required gate

### Overview

Implement the classifier and restructure the workflow, with focused non-UI checks and evidence for the required check and release conditions.

### Changes Required:

#### 1. Workflow and classification

**File**: `.github/workflows/windows.yml` and, if needed, `scripts/`

**Intent**: Run lightweight classification for every relevant event, avoid the expensive job only for proven documentation-only changes, and retain the existing build and release guarantees.

**Contract**: Keep the required job/check name `build` stable; explicitly handle skipped, failed and cancelled dependencies using an always-evaluated aggregate. The expensive job preserves existing restore, build, unit tests, dependency audit, packaging and artifact provenance. Push releases retain exact-SHA merged-PR validation and cannot run for docs-only changes. Use full history or a complete, validated diff and fail closed for empty or indeterminate changes.

#### 2. Focused regression checks

**File**: `scripts/verify-release-eligibility.test.cjs` and classifier tests under `scripts/`

**Intent**: Prove the classification boundaries and workflow gate without running the application UI.

**Contract**: Cover docs-only, source and workflow changes, mixed changes, added/deleted/renamed files (both paths), multi-commit pushes, incomplete or invalid diff, manual dispatch, classification failure and expensive-job failure/cancellation. Update existing workflow assertions for the new dependency graph without weakening exact-SHA release checks.

### Success Criteria:

#### Automated Verification:

- Classifier and release eligibility regression tests pass with Node's test runner, including the boundary and failure cases above.
- Workflow validation verifies that `build` reports failure for classification or required expensive-job failure, succeeds for verified docs-only, and release is gated by a successful full build and exact-SHA eligibility.

#### Manual Verification:

- Review the workflow graph and PR check name against the current branch protection; record any inability to verify the hosted check separately.

## Testing Strategy

### Unit Tests:

Run the focused Node tests for classification and release eligibility. Use fixture data for diffs and event ranges; no desktop or browser UI tests.

### Integration Tests:

Validate workflow syntax and dependency conditions locally where tooling is available. If hosted runs are authorized and available, inspect docs-only and mixed PR results and a docs-only merge; otherwise record hosted behavior as unverified. Do not create a release solely for testing.

### Manual Testing Steps:

Review branch protection and the check graph; verify that skipped expensive work cannot turn a failed classifier into success.

## Performance Considerations

Docs-only runs avoid the Windows workload, build, audit, package and release; full runs keep existing validation.

## Migration Notes

No data migration. Preserve the existing required check name during rollout; if GitHub exposes a different check identity, verify and coordinate branch protection before merging. Revert the workflow and classifier together if required.

## References

- `.github/workflows/windows.yml`
- `scripts/verify-release-eligibility.cjs`
- `scripts/verify-release-eligibility.test.cjs`
- `context/changes/docs-only-ci-optimization/change.md`

## Progress

> Convention: `- [ ]` pending, `- [x]` done.

### Phase 1: Classify changes and preserve the required gate

#### Automated

- [x] 1.1 Classifier and release eligibility regression tests pass with Node's test runner, including the boundary and failure cases above.
- [ ] 1.2 Workflow validation verifies that `build` reports failure for classification or required expensive-job failure, succeeds for verified docs-only, and release is gated by a successful full build and exact-SHA eligibility.

#### Manual

- [ ] 1.3 Review the workflow graph and PR check name against the current branch protection; record any inability to verify the hosted check separately.
