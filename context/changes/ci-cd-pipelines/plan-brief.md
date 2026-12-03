# CI/CD Pipelines — Plan Brief

> Full plan: [plan.md](plan.md)  
> Research: [research.md](research.md)

## What & Why

Use feature branches and validated pull requests to protect main, then publish a technical preview from the exact resulting commit after a PR merges. The flow should make the source of each artifact traceable.

## Starting Point

The existing workflow already builds, unit-tests and packages PRs and can publish previews on main pushes. It also permits manual releases and does not itself enforce branch protection; current GitHub settings are unverified.

## Desired End State

A PR to main must pass the Windows build and UnitTests before merging. A merged PR triggers a fresh exact-commit build and a published preview with ZIP and checksum; direct pushes, unmerged closures and manual runs do not publish. UI tests remain local until existing F-01 is completed.

## Key Decisions Made

| Decision | Choice | Why | Source |
| --- | --- | --- | --- |
| Release | Published prerelease with existing preview version | Retains the project's technical-preview model | Plan |
| Main protection | Require PR and passing build/unit check, without mandatory second reviewer | Enforces the requested solo workflow | Plan |
| Release trigger | Merged PR to main only | Excludes manual and direct-push releases | Plan |
| UI testing | Local now; hosted gate remains F-01 | Existing hosted runner work is deferred | Research |
| Provenance | Verify merged PR association and build its exact resulting SHA | Prevents a later main update being packaged by mistake | Research / Plan |

## Scope

**In scope:** Windows workflow and release eligibility, main protection, contributor guidance and recorded end-to-end verification.

**Out of scope:** Hosted UI gate implementation, stable releases, mandatory second-person review and overwriting releases.

## Architecture / Approach

A read-only PR validation check protects main. A main push is eligible for publication only after checking that its exact SHA is the resulting commit of a PR merged to main; the resulting commit is built, tested and packaged before a separate write-permission job publishes the preview. Errors and ambiguous eligibility fail closed.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. PR validation and release triggering | Validated PRs and exact-commit preview release path | Incorrect event association or permissions |
| 2. Main protection and contributor workflow | Effective branch rules and documented process | GitHub plan, permissions or bypass limitations |
| 3. End-to-end verification | Recorded PR, merge and release evidence | Live release or negative scenario cannot be verified |

**Prerequisites:** Repository administration and Actions access; .NET 10 and MAUI Windows workload for local verification.  
**Estimated effort:** Approximately 2–3 sessions across three phases, depending on GitHub access and runner time.

## Open Risks & Assumptions

- Existing GitHub rules, bypasses and variable state must be inspected; unavailable enforcement is a reported blocker, not a pass.
- API eligibility failures must fail closed; concurrent merges must retain separate exact SHAs.
- Existing tags are not overwritten and packaging's build-number limit needs monitoring.

## Success Criteria (Summary)

- An actual PR is protected by passing build and unit checks before merge.
- Its merged commit produces a published preview with matching tag, package and checksum; ineligible events do not publish.
- Documentation and verification distinguish local UI checks from the deferred F-01 gate.
