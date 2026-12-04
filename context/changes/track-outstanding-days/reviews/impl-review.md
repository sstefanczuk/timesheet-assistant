<!-- IMPL-REVIEW-REPORT -->
# Implementation Review: S-03 Puste dni w tabeli wpisów

- **Plan**: `context/changes/track-outstanding-days/plan.md`
- **Scope**: Phase 1 of 1 / Full plan
- **Reviewed phases**: 1
- **Date**: 2026-12-04
- **Verdict**: NEEDS ATTENTION
- **Findings**: 0 critical, 2 warnings, 1 observation

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| Plan Adherence | WARNING |
| Scope Discipline | PASS |
| Safety & Quality | WARNING |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | WARNING |

## Findings

### F1 — Outstanding history is loaded and rendered without a bound

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:508`
- **Detail**: Each successful history refresh enumerates every tracked weekday from the persistent start through yesterday and reads the entire corresponding entry range, then stores all resulting day snapshots for rendering. The tracking boundary only moves backwards and S-03 intentionally has no settlement action, so this collection and the page's DOM can grow for the lifetime of the app. This also bypasses the existing bounded history page. The plan explicitly calls out retaining older days across many weeks, but does not define a scale boundary or bounded presentation.
- **Fix**: Keep all older outstanding days reachable while loading/rendering them incrementally, and retrieve each visible range in bounded batches.
  - Strength: Preserves the S-03 requirement that older outstanding days remain accessible while bounding per-refresh work and rendered rows.
  - Tradeoff: Adds paging/virtualization state and needs tests that older days remain reachable as the window advances.
  - Confidence: HIGH — current code materializes the entire range before rendering.
  - Blind spot: Expected maximum history size for the author's personal use is not established.
- **Decision**: FIXED — the table loads the most recent seven calendar days on refresh and appends older outstanding ranges in seven-day batches through “Load more...”. A desktop UI regression test verifies the initial bound and older-day reachability.

### F2 — Manual acceptance record does not evidence all checked items

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Success Criteria
- **Location**: `context/changes/track-outstanding-days/verification.md:26`
- **Detail**: Progress marks manual criterion 1.5 complete, which requires checking the empty-day presentation, selected form date, both themes, and keyboard navigation. The verification record only says the author confirmed that the visible app changes look good; it does not explicitly record the theme and keyboard checks.
- **Fix**: Record whether both themes and keyboard navigation were checked; if not, leave criterion 1.5 pending until those checks are completed.
- **Decision**: PENDING

### F3 — Failed-operation boundary behavior lacks a direct regression test

- **Severity**: ℹ️ OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Success Criteria
- **Location**: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:234`
- **Detail**: Add/update/delete write the tracking boundary in the same SQLite transaction as the entry change, and update/delete only adjust it when a matching row exists. This is consistent with the plan. The test suite does not directly assert that a failed write or a missing entry leaves the boundary unchanged, so this rollback guarantee currently relies on transaction behavior rather than a regression test.
- **Fix**: Add a focused storage scenario that induces an unsuccessful or missing-entry operation and asserts that the persisted tracking start is unchanged.
- **Decision**: PENDING

## Automated Criteria

- `dotnet build TimesheetAssistant.sln` — PASS; 0 warnings, 0 errors.
- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` — PASS; 123 passed, 0 failed.
- Published application UI suite before F1 follow-up: `TIMESHEET_ASSISTANT_TEST_APP=artifacts/publish-s03-final/TimesheetAssistant.exe dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj --configuration Release --no-build --logger trx` — PASS; 31 passed, 0 failed. TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-04_15_26_40_net10.0.trx`.
- F1 follow-up: `TIMESHEET_ASSISTANT_TEST_APP=artifacts/publish-0.1.0-preview.120406/TimesheetAssistant.exe dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj -c Release --no-build --logger trx` — PASS; 32 passed, 0 failed. TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-04_20_07_48_net10.0.trx`.

## Scope and Safety Notes

- The implementation matches the planned persistent, backward-only tracking boundary, v2 initialization, read-only refusal of v1 databases, empty-day rows, and selected-date add flow.
- No Jira/MyWork status, prior-settlement control, unrelated endpoint, or extra UI table was introduced.
- No critical security or data-loss issue was found. Existing SQL values are parameterized, and entry/boundary writes share a transaction.
- The user confirmed the visible app changes look good. Desktop CI remains deferred under F-01.
