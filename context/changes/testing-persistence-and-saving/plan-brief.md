# Persistence and Saving — Plan Brief

> Full plan: `context/changes/testing-persistence-and-saving/plan.md`
> Research: `context/changes/testing-persistence-and-saving/research.md`

## What & Why

Close specific gaps in the tests for storage failures, invalid duration and literal user input. The goal is to detect misleading save confirmation and loss or alteration of committed entries.

## Starting Point

Existing desktop tests already cover restart and a SQLite-blocked update; pure tests cover parser boundaries and invalid fields. The inspected failed-update test lacks a direct no-success assertion, and the current UI validation case combines several invalid fields.

## Desired End State

Failed update and add operations produce clear failures without false success or loss of previously saved work. Invalid duration cannot overwrite an entry, and markup-like text remains literal after saving and restart.

## Key Decisions Made

| Decision | Choice | Why | Source |
|---|---|---|---|
| Test layers | Pure unit and real desktop UI | Fast logic checks plus real storage and rendering evidence. | User, test plan |
| Failed writes | Extend update and add a locked-create scenario. | Insert and update have distinct storage paths. | Research, plan |
| User text | Use deterministic markup-like and punctuation values with DOM and restart assertions. | Text alone does not prove markup stayed inert. | Research, plan |
| CI | Leave F-01 deferred and unchanged. | Existing roadmap owns desktop CI acceptance. | Test plan |

## Scope

**In scope:** failure status, retained data and draft, invalid duration, literal text, restart, local verification and cookbook entries.

**Out of scope:** intermediate integration suite, production feature or schema changes, desktop CI changes, clean-device acceptance and a guarantee against every storage failure.

## Architecture / Approach

Extend the existing xUnit/Shouldly suite for isolated validation and the Playwright desktop suite for the packaged Windows EXE, real SQLite locks and relaunch. Each desktop scenario uses its own data and profile; the existing test README defines packaging and prior-version setup.

## Phases at a Glance

| Phase | What it delivers | Key risk |
|---|---|---|
| 1. Save failure protection | Explicit no-success checks and failed-create recovery. | A lock scenario could accidentally reuse a stale status. |
| 2. Input safety and persistence | Isolated duration checks and literal text round trip. | Text-only assertions could miss rendered elements. |
| 3. Verification and cookbook | Full local evidence and reusable §6 patterns. | Missing prior EXE or runtime blocks the full suite. |

**Prerequisites:** Windows, .NET 10 and MAUI workload, WebView2 runtime, and the accepted previous EXE documented in the UI test README.
**Estimated effort:** Small change across three phases; full desktop verification time depends on the local environment.

## Open Risks & Assumptions

- A SQLite lock represents a bounded failure mode, not every disk or power failure.
- Historical local evidence is not a current passing run or desktop CI acceptance.

## Success Criteria (Summary)

- Failed writes do not show success or damage committed data after restart; recovery succeeds.
- Invalid duration is rejected and markup-like input stays literal across restart.
- Pure and desktop suites pass with recorded package/TRX evidence; cookbook patterns reflect the resulting tests.
