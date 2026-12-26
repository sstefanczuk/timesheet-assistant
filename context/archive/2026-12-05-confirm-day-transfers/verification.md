# S-04 verification

## Phase 1 preview — 2026-12-05

- Source: working tree based on `63ccc7c2541556febe9a7686a09f8a015b329a3b`, including uncommitted changes. Package metadata names the base commit and does not include those working-tree edits.
- Release solution build: passed, 0 warnings, 0 errors. Sandbox build was blocked by Windows SDK directory permissions; the successful build ran outside the sandbox.
- Pure UnitTests: 123 passed, 0 failed.
- Local preview: `artifacts/publish-0.1.0-preview.120507/TimesheetAssistant.exe`; packaging completed. Preview state is in memory only and is reset on reopening the summary.
- Desktop smoke: 1 passed, 0 failed; `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_07_59_30_net10.0.trx`.
- Author evaluation, both themes, keyboard and visual screenshot checks remain pending. The smoke does not test the new preview controls or establish F-01 acceptance.

## Badge preview revision — 2026-12-05

- Release build passed with no warnings or errors; 123 UnitTests passed.
- Preview `artifacts/publish-0.1.0-preview.120508/TimesheetAssistant.exe` was published from the uncommitted worktree based on `63ccc7c2541556febe9a7686a09f8a015b329a3b`; the package commit metadata does not include worktree edits.
- Targeted `TransferPreviewTests` and desktop smoke passed: 2 executed, 0 failed; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_08_41_48_net10.0.trx`.
- Preview state is now per day and survives closing the dialog, but is lost when the application closes. Author acceptance, keyboard, themes and visual review remain pending.

## Persistent transfer implementation — 2026-12-05

- Author accepted the preview flow and requested implementation; explicit checks of keyboard and both themes remain unconfirmed.
- Release solution build succeeded with 0 warnings and 0 errors; pure UnitTests: 127 passed. Deliberately changing the settled rule from AND to OR made two targeted tests fail; the source was restored and all 127 passed again. An initial mutation test was blocked by sandbox access to NuGet.Config and did not establish the deliberate break.
- Published `artifacts/publish-0.1.0-preview.120509/TimesheetAssistant.exe` from uncommitted changes based on `63ccc7c2541556febe9a7686a09f8a015b329a3b`; the package commit metadata does not include worktree edits.
- Targeted transfers, version 1 refusal, version 2 migration and smoke: 5 passed, 0 failed; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_08_52_58_net10.0.trx`.
- Additional test for failed confirmation, retry, edit and delete resets: 1 passed; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_08_55_57_net10.0.trx`. Two earlier attempts failed due to test wait timeout and an incorrect row index, respectively; the test was corrected.
- Migration interruption/rollback and stale missing-entry cases from phase 3 remain unverified. Author acceptance of real persistence, restart, both themes and keyboard remains pending; desktop CI F-01 remains deferred.
- Follow-up: simulated migration failure due to an existing conflicting test-owned table left the version 2 data and schema version intact; after removing the conflict, migration succeeded. A stale UI deletion left both confirmations intact. Both scenarios passed; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_08_58_27_net10.0.trx`. This does not simulate interruption after a schema change has begun.
- Fully confirmed earlier day remained in history and out of outstanding actions after restart; undo restored its outstanding action. Passed: 1 test; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_08_59_28_net10.0.trx`.

## Author acceptance — 2026-12-05

- The author reported that manual testing of the requested real transfer, undo, correction, restart and interface checks was successful and asked to continue. This is local author acceptance of package `0.1.0-preview.120509`, not desktop CI acceptance.

## Review follow-up — 2026-12-05

- User confirmed manual checks for package `0.1.0-preview.120509`. This predates the subsequent review fixes.
- Package `0.1.0-preview.120510`: 11 targeted desktop tests passed, including summaries, transfers, migration and smoke; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_13_47_19_net10.0.trx`.
- After the review fixes for busy state and partial refresh, Release build and 127 UnitTests passed; package `0.1.0-preview.120511` passed 6 targeted transfer and smoke tests, including a real transfer-state read failure and retry; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_13_53_26_net10.0.trx`.
- Both packages were built from uncommitted changes based on `63ccc7c2541556febe9a7686a09f8a015b329a3b`; their metadata names that base commit only.
- Interruption after migration has changed the schema but before commit remains untested. Manual acceptance of the revised package remains pending.

## Final author acceptance and migration rollback — 2026-12-05

- The author manually checked package `0.1.0-preview.120511` and reported that it works.
- A test-only fault package `artifacts/migration-fault-120512/TimesheetAssistant.exe` was built by temporarily inserting a failing SQL statement after `CREATE TABLE transfer_status` and before `PRAGMA user_version = 3`; the original source bytes were restored immediately after publishing. The targeted test launched this fault package against an isolated version 2 database, verified that the created table was rolled back, version remained 2, the entry remained intact, and then used the unmodified `0.1.0-preview.120511` package to migrate successfully. It passed: 1 test, 0 failures; TRX `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-05_14_21_43_net10.0.trx`. This simulates a SQL failure inside the transaction; it is not a process-kill or power-loss test.
- The source contains no injected failure after restoration. Release build passed with 0 warnings and 0 errors; 127 UnitTests passed after restoration.
