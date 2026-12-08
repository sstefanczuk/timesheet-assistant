<!-- IMPL-REVIEW-REPORT -->
# Implementation Review: Reuse entry templates

- **Plan**: `context/changes/reuse-entry-templates/plan.md`
- **Scope**: Phase 2 of 3
- **Reviewed phases**: 2
- **Date**: 2026-12-07
- **Verdict**: NEEDS ATTENTION
- **Findings**: 0 critical, 2 warnings, 2 observations

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| Plan Adherence | WARNING |
| Scope Discipline | PASS |
| Safety & Quality | PASS |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | WARNING |

## Findings

### F1 — Version 4 test omits existing transfer confirmations

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Success Criteria
- **Location**: `src/TimesheetAssistant.UiTests/Features/EntryTemplates/EntryTemplateManagementTests.cs:62`
- **Detail**: The version 4 migration scenario checks that an existing work entry survives and that the template table is created, but it does not seed or assert existing `transfer_status` values. Phase 2's desktop-test contract asks for preservation of entries and confirmations; the version 3 migration scenario verifies confirmations, but version 4 is also a supported database containing that data. The verification note says confirmations were retained “where applicable,” which is not established by this version 4 scenario.
- **Fix**: Seed a Jira/MyWork confirmation for the preserved entry before setting `user_version = 4`, then assert both values remain after migration.
- **Decision**: ACCEPTED — user accepts the v4 transfer-confirmation test gap; this limitation remains documented.

### F2 — Service error branches lack the planned fake-store tests

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Adherence
- **Location**: `src/TimesheetAssistant.UnitTests/Features/EntryTemplates/EntryTemplateServiceTests.cs:5`
- **Detail**: The unit tests cover trimming, field validation, duplicate creation, Unicode case handling and same-name update. The plan's testing strategy also calls for CRUD outcomes and storage failures with fakes; the current tests do not exercise missing IDs, delete outcomes, duplicate-on-update, or `WorkEntryStoreException` mapping to a storage failure. Real desktop tests cover successful CRUD, but not those service result branches.
- **Fix**: Add focused fake-store tests for missing/update and delete outcomes plus read/write failures, asserting the returned `EntryTemplateFailure` values.
- **Decision**: FIXED — added service tests for missing IDs, duplicate update, successful/missing delete, and read/write/delete storage failures. Debug and Release unit suites pass (146/146 each).

### F3 — Retry remains enabled while a load is in progress

- **Severity**: 👀 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: `src/TimesheetAssistant/Features/EntryTemplates/TemplatesPage.razor:20`
- **Detail**: Repeated Retry clicks can start overlapping list reads. The SQLite store serializes its operations, so this does not corrupt data, but overlapping component loads can clear `_busy` before the last read finishes. Existing workday retry controls disable themselves while busy.
- **Fix**: Add `disabled="@_busy"` to the Retry button.
- **Decision**: FIXED — Retry is disabled while the template list is loading; Release build and targeted desktop tests pass.

### F4 — A recovered delete can leave its old error visible

- **Severity**: 👀 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: `src/TimesheetAssistant/Features/EntryTemplates/TemplatesPage.razor:157`
- **Detail**: `DeleteAsync` does not clear `_error` before attempting a delete or after a successful delete. If storage fails once and a retry succeeds, the previous failure alert remains visible and no longer describes the current state. `SaveAsync` clears the error before retrying.
- **Fix**: Clear `_error` when starting a delete attempt, matching `SaveAsync`.
- **Decision**: FIXED — delete clears the prior error at the start of each attempt. A real desktop test now forces a SQLite write failure, retries after releasing the lock, and verifies the old alert is gone.

## Verification

- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` — passed, 139 passed, 0 failed. The first sandboxed invocation could not read the user's NuGet configuration; rerunning with the required local configuration access succeeded.
- Published Release application desktop run — 4 passed, 0 failed: template CRUD/duplicate/restart, schema v4 migration, and existing schema v2/v3 migrations. TRX: `artifacts/desktop-ui/entry-templates-phase2.trx`.
- Debug and Release solution builds completed with zero warnings and zero errors using isolated output directories.
- Manual phase 2 author acceptance was confirmed by the author on 2026-12-08 and is recorded in `plan.md` step 2.3.

## Triage verification (2026-12-07)

- F1 accepted by the user; no code change requested. Version 4 migration test still does not assert preservation of Jira/MyWork transfer confirmations.
- F2–F4 fixed as recorded above.
- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Debug --no-restore` and `-c Release --no-restore` — both passed, 146 passed, 0 failed.
- Focused Release desktop retry test — passed, 1 passed, 0 failed. TRX: `artifacts/desktop-ui/entry-template-delete-retry.trx`.
- Existing targeted management and migration desktop tests remain green (4 passed); together with the retry test, 5 relevant scenarios have passed. The full desktop UI suite was not run.
- `git diff --check` — passed; only Git's LF-to-CRLF advisory was emitted.
- The author confirmed phase 2 manual acceptance on 2026-12-08; no additional code changes were requested.
