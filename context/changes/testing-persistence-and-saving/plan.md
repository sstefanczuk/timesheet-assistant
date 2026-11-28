# Persistence and Saving Test Implementation Plan

## Overview

Strengthen the existing tests for test-plan risks #1 and #5: a failed save must not look successful or damage committed work, and invalid duration and unusual text must be handled safely. Reuse the existing pure-unit and published-desktop suites.

## Current State Analysis

The research describes validation before storage, transactional SQLite writes and an error branch that retains the draft ([research.md](research.md)). The existing desktop failed-update scenario verifies the error, draft, prior data after restart and a later successful update, but lacks an explicit absence-of-success assertion ([WorkdayStorageTests.cs:153](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayStorageTests.cs#L153)). Parser boundary and invalid-field service tests exist, but combine invalid fields; an HTML-like round trip is not covered by the inspected Workdays tests ([research.md](research.md)).

## Desired End State

The test suite detects misleading success after failed writes, loss or accidental modification of previously saved entries, acceptance of an isolated invalid duration and interpretation of user-provided markup as UI structure. Evidence identifies the tested published executable and actual test results; it does not imply desktop CI acceptance.

### Key Discoveries

- Unit tests use xUnit and Shouldly with a fake store, not SQLite ([WorkdayServiceTests.cs:32](../../../src/TimesheetAssistant.UnitTests/Features/Workdays/WorkdayServiceTests.cs#L32)).
- The desktop scenario retains its own domain data across process restarts, while each launch receives an isolated WebView2 profile ([UiTests README](../../../src/TimesheetAssistant.UiTests/README.md)).
- The existing SQLite lock case exercises an update, and the current UI branch reports success after the service returns success ([WorkdayPage.razor:388](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L388)).

## What We're NOT Doing

- No IntegrationTests project, independent intermediate integration layer, schema change or new product feature.
- No desktop CI workflow changes or new F-01 item; F-01 remains deferred per roadmap.
- No claim of protection against every storage failure, a power outage or clean-device incompatibility.
- No production modifications unless a test reveals a defect; investigate and agree any material scope change before implementing a fix.

## Implementation Approach

Use independent expected values and the existing fixture patterns. Test validation cheaply in the pure suite; use the published executable for persistence, rendering and SQLite failure boundaries. Add a failed-create case because insert and update have distinct SQL paths and the requested guarantee includes the first save. Existing restart and broad parser tests remain the baseline, not new duplicate tests. Update §6 cookbook patterns only after verification.

## Critical Implementation Details

The desktop suite requires Windows, WebView2, a freshly packaged Release EXE and the accepted prior EXE for the upgrade scenario. Build, unit test and packaging must run sequentially; preserve and restore both test-app environment variables as documented in the UiTests README. Use test-owned SQLite locks and release them in `finally`; avoid relying on an earlier transient success message when asserting a new failed operation.

## Phase 1: Save failure protection

### Overview

Make failed update and failed create observable as failures and verify previously committed data survives the actual SQLite write lock.

### Changes Required:

#### 1. Desktop storage scenarios

**File**: `src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayStorageTests.cs`

**Intent**: Strengthen the existing failed-update scenario and add a focused failed-add scenario rather than duplicate its entire restart path.

**Contract**: For the existing update, assert the failure message, retained draft and absence of the update-success status associated with the failed attempt; keep existing restart and recovery checks. For add, first persist a distinct entry, lock the scenario-owned database, submit another valid entry and assert an error, retained draft, no new success status and no new entry; release the lock, restart and assert the original entry survives and the failed entry is absent, then retry the add successfully. Avoid stale status false positives and use the existing bounded timeout and cleanup pattern. Reference research: risk #1; regression caught: falsely acknowledged or partial write; edge: locked database; anti-pattern: a test that only asserts the error while ignoring a simultaneous success.

### Success Criteria:

#### Automated Verification:

- Existing failed-update and new failed-add desktop scenarios pass against a freshly published Release EXE and assert the specified failure, absence of success, data after restart and recovery.
- Pure UnitTests pass before the package used by the desktop scenarios is produced.

## Phase 2: Input safety and persistence

### Overview

Isolate invalid duration and exercise markup-like user text across the actual UI, storage and restart boundaries.

### Changes Required:

#### 1. Pure validation

**File**: `src/TimesheetAssistant.UnitTests/Features/Workdays/WorkdayServiceTests.cs`

**Intent**: Prove invalid duration alone blocks a write when the other fields are valid.

**Contract**: Exercise add and update with valid ID/title and `6h 60m`; assert the duration validation error, no store mutation and preservation of an existing entry for update. Use Shouldly and Arrange/Act/Assert. Reference research: risk #5; regression caught: isolated invalid duration reaching storage; boundary: mixed hours and 60 minutes; anti-pattern: missing ID/title causing a passing test independently of duration.

#### 2. Desktop input and literal rendering

**File**: `src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayRecordingTests.cs` or `WorkdayInputTests.cs`, using the existing feature helpers.

**Intent**: Verify invalid edits preserve the committed record, and markup-like text survives as literal data.

**Contract**: With an existing entry, edit only its duration to `6h 60m`; assert the duration error, retained input and no success, then restart and verify the original values. In a separate or clearly isolated scenario save literal `<b>literal</b>` and `O'Reilly & Co` in text fields, assert exact text and no resulting `b` element within the value cell, preserve a distinct existing row, restart and assert the same literal values and original row. Respect trimming of outer whitespace; use synthetic data and no global debug settings. Reference research: risk #5; regressions caught: failed validation mutating data or markup interpreted as UI; anti-pattern: asserting only `textContent`, which can pass when tags were rendered as elements.

### Success Criteria:

#### Automated Verification:

- Pure UnitTests pass, including isolated invalid-duration add and update without store mutation.
- Desktop UI scenarios pass against a freshly published Release EXE, including invalid edit and literal text before and after restart.

## Phase 3: Verification and cookbook

### Overview

Record reproducible local evidence and document the patterns established by the preceding phases.

### Changes Required:

#### 1. Evidence and test cookbook

**Files**: `context/changes/testing-persistence-and-saving/verification.md`, `context/foundation/test-plan.md` §6.1–6.2; update test README only if its documented coverage or commands need correction.

**Intent**: Make results and the correct test layers reusable for the next change.

**Contract**: Record exact source/worktree provenance, package path/version, unit and UI commands, actual executed/passed/failed/skipped counts, TRX and cleanup evidence, environment restoration and any blocked checks. Replace relevant §6.1–6.2 placeholders with actual paths, commands and shipped failure/restart and input patterns. Do not modify frozen test-plan strategy or claim F-01 completion.

### Success Criteria:

#### Automated Verification:

- Release solution build and pure UnitTests pass before packaging; the full UiTests project passes against the freshly published EXE and configured prior baseline with a nonempty TRX and no failures or skips.
- Verification evidence and §6.1–6.2 cookbook entries match the shipped tests and actual results; `git diff --check` passes.

## Testing Strategy

### Unit Tests

Run `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Release` before packaging. Existing parser tests remain authoritative for the documented boundaries.

### Desktop UI Tests

Follow the sequential build, UnitTests, packaging and full UiTests commands in `src/TimesheetAssistant.UiTests/README.md`. Assign `TIMESHEET_ASSISTANT_TEST_APP` to the absolute new EXE and `TIMESHEET_ASSISTANT_PREVIOUS_TEST_APP` to the documented accepted prior EXE, restoring both in `finally`. Do not filter by categories or substitute the historical Counter smoke for workday coverage. Inspect the recorded TRX and owned-session cleanup; retain failure diagnostics.

### Manual Testing Steps

No additional manual acceptance is required for this test-only change. The author acceptance and clean-device requirements for product/releases remain separate and must not be marked complete by this plan.

## Performance Considerations

Reuse the existing desktop fixtures and scoped locking. A real lock failure may take the configured SQLite busy timeout; do not add fixed sleeps or retries that hide failures.

## Migration Notes

No data migration. All desktop test data must be scenario-owned and synthetic; preserve the accepted previous package required for upgrade coverage.

## References

- Research: `context/changes/testing-persistence-and-saving/research.md`
- Test strategy: `context/foundation/test-plan.md`
- Desktop execution: `src/TimesheetAssistant.UiTests/README.md`
- Pure test conventions: `src/TimesheetAssistant.UnitTests/README.md`, `src/AGENTS.md`

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles.

### Phase 1: Save failure protection

#### Automated

- [x] 1.1 Existing failed-update and new failed-add desktop scenarios pass against a freshly published Release EXE and assert the specified failure, absence of success, data after restart and recovery. — 93a30b0
- [x] 1.2 Pure UnitTests pass before the package used by the desktop scenarios is produced. — 93a30b0

### Phase 2: Input safety and persistence

#### Automated

- [x] 2.1 Pure UnitTests pass, including isolated invalid-duration add and update without store mutation. — 8ef0a47
- [x] 2.2 Desktop UI scenarios pass against a freshly published Release EXE, including invalid edit and literal text before and after restart. — 8ef0a47

### Phase 3: Verification and cookbook

#### Automated

- [x] 3.1 Release solution build and pure UnitTests pass before packaging; the full UiTests project passes against the freshly published EXE and configured prior baseline with a nonempty TRX and no failures or skips. — d6b6afc
- [x] 3.2 Verification evidence and §6.1–6.2 cookbook entries match the shipped tests and actual results; `git diff --check` passes. — d6b6afc
