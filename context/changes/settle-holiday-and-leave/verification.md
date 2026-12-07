# Verification — settle-holiday-and-leave

## Automated

- `dotnet build TimesheetAssistant.sln --no-restore` — passed, 0 warnings and 0 errors (2026-12-07).
- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Release` — passed, 131 tests (2026-12-07).
- Full published-app UI suite — initial run passed 39/42 tests; the three failures were stale test expectations (schema version v3 instead of v4, a Saturday without entries represented as a history row, and an “older” empty day that was still inside the recent week). Updated those assertions/seeds, then reran all three affected scenarios — passed, 3/3. Combined evidence covers all 42 scenarios. Initial TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-07_11_52_19_net10.0.trx`; rerun TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-07_12_19_03_net10.0.trx`.
- `dotnet build TimesheetAssistant.sln --no-restore` — passed, 0 warnings and 0 errors (2026-12-06).
- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Release --no-build` — passed, 130 tests (2026-12-06).
- `OutOfOfficeStorageTests` against the published Release EXE — passed, 2 tests. Covers catalog selection, confirmation and replacement of an occupied day, transfer reset, return to an empty ordinary day, and schema v3 migration. TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-06_22_58_00_net10.0.trx`.
- `Version_two_migrates_without_losing_entries_or_tracking_boundary` against the published Release EXE — passed, 1 test. TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-06_23_02_55_net10.0.trx`.
- Published-app smoke (`--filter "Category=Smoke"`) — passed, 1 test. TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-06_22_58_48_net10.0.trx`.

## Manual

- Author confirmed manual acceptance of Phase 2 (button, warnings, keyboard and light/dark themes) and Phase 4 (real-app behavior, restart and protection of existing entries) on 2026-12-07.
- Reviewed Release application: `artifacts/publish-0.1.0-preview.46/TimesheetAssistant.exe`.
