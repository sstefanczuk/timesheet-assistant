---
date: 2026-11-28T06:21:21+01:00
researcher: Codex
git_commit: 6a36ebb447a7ebe4b3c95db845fb004aa0478111
branch: main
repository: 10xDevs-project
topic: "Persistence, save failures and unusual input test coverage"
tags: [research, workdays, persistence, validation, desktop-ui]
status: complete
last_updated: 2026-11-28
last_updated_by: Codex
---

# Research: Persistence and saving

## Research Question

For test-plan risks #1 and #5, trace save/restart, storage failure and unusual input; assess current coverage and identify the cheapest useful pure-unit or real-desktop-UI checks without adding an integration-test layer.

## Summary

- The inspected save path validates before storage, commits SQLite writes before returning, and displays the success message only after a successful service result. Existing desktop tests exercise saved edits across restarts and an update blocked by a real SQLite transaction. These are source observations and test definitions, not a new execution result.
- A useful test gap is the absence of an explicit assertion against a success message in the current blocked-update test, even though it checks the error, draft and persisted record. A separate blocked-add scenario would exercise the create path, but its value versus extending existing coverage should be decided during planning.
- The validator and parser already have boundary tests and service tests block invalid add/update before storage. The inspected UI validation case combines invalid duration with missing required fields, so it does not isolate invalid duration or prove the failed edit after restart.
- The inspected rendering uses Razor text expressions and SQLite parameters, but no inspected test demonstrates a markup-like value through save, render and restart. Treat this as a coverage gap, not an observed injection vulnerability.

## Detailed Findings

### Save, commit and error boundaries

The editor builds an input, calls add or update, retains the form and shows an error on a failed result; dismissal and the saved/updated status occur on the success branch ([WorkdayPage.razor:388](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L388)). `WorkdayService` validates before either store call, returns `NotFound` for a missing update and updates its snapshot after a successful store return; `WorkEntryStoreException` becomes a storage failure ([WorkdayService.cs:162](../../../src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs#L162), [WorkdayService.cs:217](../../../src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs#L217)).

The SQLite add and update paths use transactions, `RETURNING` and commit before returning the entry ([SqliteWorkEntryStore.cs:195](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L195), [SqliteWorkEntryStore.cs:225](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L225)); selected SQLite, IO and conversion exceptions are translated to a store exception ([SqliteWorkEntryStore.cs:295](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L295)). This does not establish behavior for arbitrary exceptions or every possible storage failure.

The fake-store unit theory checks failure results, unchanged snapshot and retained records for add, update, delete and load ([WorkdayServiceTests.cs:151](../../../src/TimesheetAssistant.UnitTests/Features/Workdays/WorkdayServiceTests.cs#L151)). The desktop recording scenario checks exact rows and identity after restart, then another edit/delete and restart ([WorkdayRecordingTests.cs:13](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayRecordingTests.cs#L13)). Scenario-owned data survives relaunch while WebView2 profiles are isolated ([UiTests README:36](../../../src/TimesheetAssistant.UiTests/README.md#L36)).

The blocked-update desktop test asserts the error, preserved draft, old visible row, old record after restart and a later successful update ([WorkdayStorageTests.cs:153](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayStorageTests.cs#L153)). Its current inspected body does not explicitly assert absence of the success status: a regression that shows both error and success is not directly ruled out. The same inspected test does not cover a failed insert. Extend the existing test with a precise status assertion; evaluate a bounded failed-add case using a prior committed entry, an isolated test-owned lock, restart and retry. A lock failure does not prove resilience to power loss, disk-full or all commit failures.

### Input and rendering

The validator trims user text, requires ID and title, and rejects an invalid duration before producing values ([WorkEntryValidator.cs:10](../../../src/TimesheetAssistant.Core/Features/Workdays/WorkEntryValidator.cs#L10)). The parser restricts the grammar and range to 1–1440 minutes ([DurationParser.cs:8](../../../src/TimesheetAssistant.Core/Features/Workdays/DurationParser.cs#L8)). Existing parser examples include zero, overflow, malformed combinations and 1441 minutes ([DurationParserTests.cs:34](../../../src/TimesheetAssistant.UnitTests/Features/Workdays/DurationParserTests.cs#L34)); the service's invalid-field test checks no store calls for add and update, but combines three invalid fields ([WorkdayServiceTests.cs:32](../../../src/TimesheetAssistant.UnitTests/Features/Workdays/WorkdayServiceTests.cs#L32)). The existing desktop validation example also combines missing ID, missing title and `6h 60m`, then checks a previously saved row and preserved draft without a restart ([WorkdayRecordingTests.cs:84](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayRecordingTests.cs#L84)).

The inspected SQLite binding supplies text as parameters ([SqliteWorkEntryStore.cs:323](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L323)); the current table renders ID, title and description through Razor expressions ([WorkdayPage.razor:57](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L57)). These implementation facts suggest literal text handling but do not replace a runtime assertion across persistence and rendering. Searches and inspection of the Workdays unit/UI test files did not identify a dedicated markup-like text round-trip scenario. A focused desktop case can assert exact visible text, absence of an injected element or effect, preservation of a pre-existing entry, and the same values after restart. Do not assert whitespace that validation intentionally trims.

For invalid duration, a pure unit test with otherwise valid input is the cheapest way to isolate validation; a desktop edit scenario is justified if the desired claim includes the real persisted old value after failed submission and restart. Existing tests already cover broad parser boundaries, so do not duplicate those cases without a distinct failure signal.

## Architecture Insights

The user's chosen layers are sufficient for these questions: pure xUnit for deterministic rules and service results; published Windows EXE with Playwright/WebView2 and SQLite for rendering, commit/restart and real storage failures. No separate integration-test project is needed. The archived S-01 record reports a successful nine-case desktop run on 2026-11-14 for package `0.1.0-preview.111402`, followed by author acceptance ([verification.md:173](../../archive/2026-11-11-record-persistent-workday/verification.md#L173), [verification.md:234](../../archive/2026-11-11-record-persistent-workday/verification.md#L234)); it is historical evidence for that package, not a current run or CI acceptance.

The historical record describes a no-success-status assertion for its failed-update run ([verification.md:205](../../archive/2026-11-11-record-persistent-workday/verification.md#L205)); the present test body cited above does not contain that explicit assertion. This comparison concerns the current test definition and the historical report, not proof of when or why they diverged.

## Open Questions and Limits

- Planning should decide whether failed-add protection adds sufficient signal over the current blocked-update scenario, and choose exact deterministic markup-like values and observable assertions.
- No build or tests were run during this read-only research. Current local execution, clean-device behavior and deferred F-01 CI acceptance remain unverified here.
- Parallel workers could not access repository tools in their sessions; the primary agent inspected the cited paths directly. Findings on unusual input are limited to the inspected Workdays production paths and unit/UI test files.

## Related Research

Historical S-01 artifacts reside in `context/archive/2026-11-11-record-persistent-workday/`; they are read-only. Further implementation planning should use the current file:line evidence above rather than assume historical test code is unchanged.
