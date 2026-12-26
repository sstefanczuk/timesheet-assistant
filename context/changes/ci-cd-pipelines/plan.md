# CI/CD Pipelines Implementation Plan

## Overview

Enforce feature-branch development through pull requests to main, validate the proposed changes, and automatically publish a technical prerelease for each merged PR after validating the exact resulting commit.

## Current State Analysis

The existing Windows workflow builds, runs unit tests and packages on PRs and main pushes. Its release job also accepts manual runs on main and creates a prerelease, optionally as a draft. Main protection and the live publication variable are unverified. Desktop CI is deferred under F-01; local desktop verification continues ([research.md](research.md)).

## Desired End State

A PR to main has a required, successful Windows build and unit test check before merge. A merged PR triggers a build and published preview for the exact resulting main commit, including ZIP and checksum. Closing an unmerged PR, pushing directly or manually dispatching a workflow does not publish a release. Local UI testing continues and F-01 owns the future hosted gate.

### Key Discoveries

- `.github/workflows/windows.yml:3` defines current triggers; lines 39–59 run unit tests and packaging.
- `.github/workflows/windows.yml:62` currently permits non-PR main releases; `scripts/Package-Windows.ps1:3` fixes the preview version format.
- `context/foundation/roadmap.md:26` preserves F-01 and local verification; GitHub configuration requires separate verification.

## What We're NOT Doing

- Implementing or accepting the hosted UI gate, creating a duplicate of F-01, or claiming clean-device compatibility.
- Requiring review by a second person, stable releases, or changing versioning to semantic release automation.
- Automatically overwriting an existing tag or release; changing product functionality.

## Implementation Approach

Keep PR checks read-only. For a main push, prove via GitHub's associated-PR data that the exact pushed commit is the resulting commit of a PR merged into main; fail closed if this cannot be established. Build and package that exact SHA before a separate write-permission release job publishes the existing preview format. Protect main through GitHub settings and document any unavailable enforcement instead of treating workflow YAML as branch protection. Preserve PR dependency audit and packaging unless implementation evidence requires correction.

## Critical Implementation Details

Concurrent merges must each retain their own triggering SHA; never substitute the current tip of main for the event SHA. Validate the selected association is merged into main and its resulting merge commit SHA equals that exact SHA; paginate or otherwise handle complete API results, and fail closed on ambiguity or API errors. GitHub documents merge event and token constraints in [Events that trigger workflows](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows) and [REST commit pull requests](https://docs.github.com/en/rest/commits/commits#list-pull-requests-associated-with-a-commit). Avoid executing untrusted PR code under `pull_request_target` or write permissions.

## Phase 1: PR validation and release triggering

### Overview

Keep the existing useful build checks and gate publishing on an identified merged PR and a successful build of its resulting commit.

### Changes Required:

#### 1. Windows workflow

**File**: `.github/workflows/windows.yml`

**Intent**: Provide a stable required PR check and create published preview releases only for eligible merged PR commits.

**Contract**: PR events targeting main run Release build and UnitTests with read-only permissions. Main push processing checks the exact event SHA against merged PR association and main base before permitting packaging/release; manual dispatch and unmerged PR closure cannot publish. Rebuild the exact SHA, preserve pinned actions, audit, artifact provenance, version, ZIP, checksum and separate `contents: write` release job. The resulting prerelease is published, not a draft, and not Latest. Fail closed on missing/ambiguous association, build failure, missing artifact or existing tag. Do not expose write credentials to PR code. Preserve collision diagnostics; document recovery without deleting or overwriting releases. Handle concurrent PR merges without cancellation or lost releases, and validate the run-number packaging limit.

#### 2. Workflow validation

**File**: `.github/workflows/windows.yml` and focused local validation assets if needed

**Intent**: Make event eligibility and failures reviewable before enabling the release path.

**Contract**: Cover merged PR to main, unmerged closure, direct push, manual dispatch, wrong base, API failure, existing tag, and two distinct merged commits; verify the exact SHA is used for checkout, package metadata and tag. Do not make live releases in local checks.

### Success Criteria:

#### Automated Verification:

- Workflow syntax and event eligibility checks pass for the specified positive and negative cases.
- Release build and UnitTests pass locally using the repository project commands.

#### Manual Verification:

- Review the workflow permissions, exact-SHA flow, concurrency and failed-release recovery against the contract.

## Phase 2: Main protection and contributor workflow

### Overview

Apply and document a PR-based workflow, checking actual remote capabilities and existing settings first.

### Changes Required:

#### 1. GitHub repository settings

**File**: GitHub ruleset or branch protection for `main`

**Intent**: Prevent direct feature commits to main and require the PR validation check.

**Contract**: Inspect existing rules, bypass actors and permissions before changes; require PRs and the stable PR build check, apply protection to administrators where supported, and avoid requiring another person's approval. Preserve existing stronger compatible settings. Record actual enforcement and any plan or permissions limitation; do not claim enforcement if unavailable.

#### 2. Contributor and deployment documentation

**File**: `AGENTS.md` and `context/deployment/deploy-plan.md` (or an existing suitable contributor guide)

**Intent**: Explain branch creation, commits, PR, local UI verification, checks and published preview recovery.

**Contract**: Describe the actual configured rules, publication only after a merged PR, exact-commit build, no manual-release dispatch, collision recovery and F-01 boundary. Preserve historical deployment evidence; append or clearly mark superseded operational guidance.

### Success Criteria:

#### Automated Verification:

- GitHub settings inspection reports the effective main protection and required check, or records the specific access or capability blocker.

#### Manual Verification:

- Contributor instructions match the configured enforcement and distinguish local UI acceptance from deferred hosted UI testing.

## Phase 3: End-to-end verification

### Overview

Prove the process on GitHub and record evidence, including negative paths and the resulting release.

### Changes Required:

#### 1. Verification record

**File**: `context/changes/ci-cd-pipelines/verification.md`

**Intent**: Record observable evidence for PR checks, protection and publication without treating a dry run as a published release.

**Contract**: Record PR/run URLs, tested SHAs, check outcomes, effective rules and bypass limits, release URL/tag, asset checksum, and negative-path evidence. Record blocked checks separately. A real merge and release are external changes; carry them out only within the user's authorized implementation scope and without overwriting existing releases.

### Success Criteria:

#### Automated Verification:

- An actual PR run reports successful Release build and UnitTests, and its required check is associated with the PR.
- An actual merged PR produces a published prerelease whose tag, package metadata and tested main SHA agree and whose ZIP checksum matches its sidecar.
- Negative event tests show no release for an unmerged PR, direct push and manual dispatch, and a failed build or failed eligibility check cannot publish.

#### Manual Verification:

- Confirm main protection prevents an unvalidated merge and ordinary direct push, or record the precise GitHub restriction that blocks enforcement.
- Review the release assets and notes and record the local desktop UI verification status without claiming hosted UI acceptance.

## Testing Strategy

Use actionlint if available plus focused deterministic event/eligibility checks, local build and unit tests. Verify GitHub behavior through a real feature PR and recorded merge; use safe non-publishing fixtures or a temporary isolated repository for negative scenarios. Run local UI tests against a packaged Release application when applicable; hosted UI acceptance remains F-01.

## Performance Considerations

Keep pinned Windows tooling and existing audit/package steps. PR runs can cancel superseded runs; release processing must not cancel another merged commit. Measure runner cost before changing the validation scope.

## Migration Notes

Inspect existing branch rules, required check names and release variable before changing them. Enable the new required check after it has appeared successfully on a PR to avoid blocking merges. Preserve prior releases and tags. If publication fails after tag creation, inspect the partial state and recover explicitly without overwriting an existing tag; record the chosen recovery. The existing run number is limited by the packaging script's build-number range and requires intervention before exhaustion.

## References

- [Research](research.md)
- [Windows workflow](../../../.github/workflows/windows.yml)
- [Deployment record](../../deployment/deploy-plan.md)
- [GitHub event documentation](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows)
- [GitHub commit-associated PR API](https://docs.github.com/en/rest/commits/commits#list-pull-requests-associated-with-a-commit)

## Progress

### Phase 1: PR validation and release triggering

#### Automated

- [x] 1.1 Workflow syntax and event eligibility checks pass for the specified positive and negative cases. — 98ba85d
- [x] 1.2 Release build and UnitTests pass locally using the repository project commands. — 98ba85d

#### Manual

- [x] 1.3 Review the workflow permissions, exact-SHA flow, concurrency and failed-release recovery against the contract. — 98ba85d

### Phase 2: Main protection and contributor workflow

#### Automated

- [x] 2.1 GitHub settings inspection reports the effective main protection and required check, or records the specific access or capability blocker. — 4e12c2a

#### Manual

- [x] 2.2 Contributor instructions match the configured enforcement and distinguish local UI acceptance from deferred hosted UI testing. — 4e12c2a

### Phase 3: End-to-end verification

#### Automated

- [x] 3.1 An actual PR run reports successful Release build and UnitTests, and its required check is associated with the PR. — e4f6eae
- [x] 3.2 An actual merged PR produces a published prerelease whose tag, package metadata and tested main SHA agree and whose ZIP checksum matches its sidecar. — e4f6eae
- [x] 3.3 Negative event tests show no release for an unmerged PR, direct push and manual dispatch, and a failed build or failed eligibility check cannot publish. — e4f6eae

#### Manual

- [x] 3.4 Confirm main protection prevents an unvalidated merge and ordinary direct push, or record the precise GitHub restriction that blocks enforcement. — c693b36
- [x] 3.5 Review the release assets and notes and record the local desktop UI verification status without claiming hosted UI acceptance. — c693b36
