---
date: 2026-12-03T11:59:33+01:00
researcher: Codex
git_commit: 9470dfc39ec15549553ea6d0d9d8d553138edb70
branch: main
repository: 10xDevs-project
topic: "Feature branch validation and automated releases"
tags: [research, ci, cd, github-actions]
status: complete
last_updated: 2026-12-03
last_updated_by: Codex
---

# Research: Feature branch validation and automated releases

**Date**: 2026-12-03T11:59:33+01:00  
**Researcher**: Codex  
**Git Commit**: 9470dfc39ec15549553ea6d0d9d8d553138edb70  
**Branch**: main  
**Repository**: 10xDevs-project

## Research Question

How does the existing repository support feature branches, pull-request build and unit validation, deferred desktop UI testing, and an automatic release after merging to main?

## Summary

The existing Windows workflow already runs a Release build and unit tests on pull requests, then packages an artifact. Successful main pushes can create a versioned GitHub prerelease; publication depends on a repository variable. This also applies to direct main pushes, and a manual dispatch on main is eligible for the release job, so the workflow does not itself enforce the requested PR-only process ([windows.yml:3](../../../.github/workflows/windows.yml#L3), [windows.yml:62](../../../.github/workflows/windows.yml#L62)). Repository branch protection and the current variable value were not inspected.

Desktop CI remains deferred in the existing F-01 work; local desktop verification remains required. Reuse F-01 for the eventual gate rather than creating a duplicate ([roadmap.md:26](../../foundation/roadmap.md#L26), [deploy-plan.md:163](../../deployment/deploy-plan.md#L163)).

## Detailed Findings

### Pull request validation

- `Windows preview` runs on pull requests, pushes to main and manual dispatch; the PR trigger is not restricted to main as a base ([windows.yml:3](../../../.github/workflows/windows.yml#L3)). It uses a Windows 2025 runner, pinned actions, the configured .NET SDK and MAUI workload; restore and build use Release and win-x64 ([windows.yml:20](../../../.github/workflows/windows.yml#L20)).
- The build job runs the separate UnitTests project, audits dependencies, packages and uploads the release inputs even on PR runs. A failing unit test exits the step ([windows.yml:39](../../../.github/workflows/windows.yml#L39)). The release job is excluded on PR events ([windows.yml:62](../../../.github/workflows/windows.yml#L62)).
- The workflow defines no branch protection or rulesets. Whether main requires a PR, passing checks, reviews or restrictions on bypass is a GitHub repository setting and is unverified in this research. The workflow alone does not establish those guarantees.

### Release and packaging

- For a successful build, the release job runs on non-PR events when the ref is main; it downloads the artifact from that run, creates a tag pointing to `GITHUB_SHA`, and creates a prerelease with ZIP and checksum. It marks the release as a draft unless `AUTO_PUBLISH_PRERELEASES` equals `true` ([windows.yml:62](../../../.github/workflows/windows.yml#L62)). The deployment record says that variable was enabled after the first publication, but its current remote value is unverified ([deploy-plan.md:144](../../deployment/deploy-plan.md#L144)).
- The current version derives from `0.1.0-preview.<run number>` ([windows.yml:46](../../../.github/workflows/windows.yml#L46)); the packaging script validates that pattern and requires the commit SHA, publishes the executable and creates the ZIP and SHA-256 sidecar ([Package-Windows.ps1:3](../../../scripts/Package-Windows.ps1#L3), [Package-Windows.ps1:22](../../../scripts/Package-Windows.ps1#L22), [Package-Windows.ps1:54](../../../scripts/Package-Windows.ps1#L54)). Existing refs fail rather than being overwritten ([windows.yml:82](../../../.github/workflows/windows.yml#L82)). A regular release or a different versioning policy would therefore require an explicit design decision and packaging changes.
- A push to main can correspond to a merged PR or a direct push. The current trigger does not distinguish them; main workflow dispatch also meets the release condition. Decide whether automatic release means every successful main update or strictly a merged PR, and how to handle retries and partial tag creation.

### Desktop UI testing

- The current Windows workflow has no desktop test execution; the manually dispatched WebView2 diagnostic workflow is a separate investigation path, not an accepted gate ([windows.yml:39](../../../.github/workflows/windows.yml#L39), [webview2-native-diagnostics.yml:3](../../../.github/workflows/webview2-native-diagnostics.yml#L3), [webview2-native-diagnostics.yml:145](../../../.github/workflows/webview2-native-diagnostics.yml#L145)).
- The F-01 candidate is preserved at local branch `wip/f-01-desktop-ui-gate-20261111`, commit `8980a91`; the deployment record describes its TRX and runner-exit conditions, diagnostic artifact, and pending passing and controlled-failure evidence ([deploy-plan.md:163](../../deployment/deploy-plan.md#L163), [deploy-plan.md:181](../../deployment/deploy-plan.md#L181), [deploy-plan.md:288](../../deployment/deploy-plan.md#L288)). Local packaging and execution instructions remain in the UI test README ([README.md:8](../../../src/TimesheetAssistant.UiTests/README.md#L8)).
- The roadmap keeps F-01 pending until the product slices are complete, before closing M-1; local real-application verification remains the interim acceptance path ([roadmap.md:42](../../foundation/roadmap.md#L42), [roadmap.md:49](../../foundation/roadmap.md#L49)).

## Code References

- `.github/workflows/windows.yml:3` — triggers, permissions, PR build and release job.
- `.github/workflows/webview2-native-diagnostics.yml:3` — manual diagnostics, separate from the release gate.
- `scripts/Package-Windows.ps1:3` — preview version and commit inputs; packaging.
- `src/TimesheetAssistant.UiTests/README.md:160` — deferred desktop CI gate.

## Architecture Insights

The current build job couples validation, dependency audit, packaging and artifact upload. The release job consumes its artifact and depends on its success. Planning should preserve artifact-to-commit provenance and least-privilege separation while deciding whether packaging belongs in PR validation and how main protection is applied.

## Historical Context

The deployment record documents a successful technical prerelease and subsequent enablement of automatic previews, but those historical facts do not prove current remote configuration ([deploy-plan.md:119](../../deployment/deploy-plan.md#L119), [deploy-plan.md:144](../../deployment/deploy-plan.md#L144)). The older note describing an empty unit suite is historical, not evidence of present coverage; the current workflow explicitly runs the UnitTests project ([deploy-plan.md:94](../../deployment/deploy-plan.md#L94), [windows.yml:39](../../../.github/workflows/windows.yml#L39)).

## Related Research

Not assessed; this investigation used the active workflow, release record, roadmap and test instructions directly.

## Open Questions

- What rulesets, branch protections, bypass permissions and required checks are currently configured on GitHub? Remote settings were not inspected.
- Should automatic releases remain published prereleases with run-number versions, or become stable releases with a different version policy?
- Should every successful main push/manual run release, or only merges of PRs? What should happen for documentation-only changes and failed release retries?
- Which PR review and merge requirements should be enforced, and should the PR continue to package and audit dependencies?
