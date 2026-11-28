# Persistence and saving — verification

## Final local run — 2026-11-28

- Source HEAD: `8ef0a4798a91ecee6b00c0d20979ac25d40750f9` (`main`). At build and packaging, tracked source and test files matched HEAD; the working tree contained the phase 2 SHA write-back in `context/changes/testing-persistence-and-saving/plan.md` and untracked `.agents/`. Documentation edits for phase 3 were made after packaging. The commit identifier alone does not describe those worktree changes.
- Release build: `dotnet build TimesheetAssistant.sln -c Release` — passed, zero warnings and errors.
- Before packaging: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Release --no-build` — 120 executed, 120 passed, 0 failed, 0 skipped.
- Package: `./scripts/Package-Windows.ps1 -Version '0.1.0-preview.112804' -BuildNumber 11284 -Commit (git rev-parse HEAD)` — passed. EXE: `C:\Repos\10xDevs-project\artifacts\publish-0.1.0-preview.112804\TimesheetAssistant.exe`, SHA-256 `cdd72597f6d207dde22ba79196ed41a1aa58c5599068b2183b8a2fcf1e1ea50b`. ZIP SHA-256: `5d536275ad97cdab21e63a826d202f9fd60bd2844bfc2b90c5af018f2c449764`.
- Baseline: `C:\Repos\10xDevs-project\artifacts\publish-0.1.0-preview.111402\TimesheetAssistant.exe`, SHA-256 `c4383084841b4b0cb39aa0180fbed5ff55a23bf07d7a0b26cc0df4a692ddd0da`; accepted S-01 source `5622cbd00bd258b509353493eac5c57356708c4a` as documented in the UI test README.
- Desktop command: `dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj -c Release --no-build --logger 'trx;LogFileName=phase3-112804.trx'`, with `TIMESHEET_ASSISTANT_TEST_APP` and `TIMESHEET_ASSISTANT_PREVIOUS_TEST_APP` set to the respective absolute EXE paths above. Both environment variables were saved and restored in `finally` in the runner process.
- Result: exit 0; TRX `artifacts/desktop-ui/phase3-112804.trx` reports 29 total, 29 executed, 29 passed, 0 failed and 0 not executed. The prior-to-new package upgrade test passed. All 58 session logs created during this run contain `cleanup completed`; the runner exited successfully. Logs and TRX remain under `artifacts/desktop-ui/`.

## Earlier checks and limits

- Phase 1 run `phase1-112801.trx`: 26 passed and one pre-existing duplication test failed on Saturday because its expected next weekday was in the future. The test expectation was corrected to respect today's bound and a deterministic Saturday unit case was added. Rerun `phase1-112801-retry.trx`: 27 passed, 0 failed, 0 skipped.
- Phase 2 run `phase2-112803.trx`: 29 passed, 0 failed, 0 skipped. Before its package, 120 pure tests passed.
- Deliberate-break checks: a separate phase 1 package emitted a false `Entry saved.` status after a failed add; the new UI test failed at its no-success assertion. In phase 2, temporarily accepting `6h 60m` made both new add and update unit cases fail. Production files were restored; the 120 unit tests passed again after restoring the validator. The intentionally broken package `0.1.0-preview.112802` is not a release candidate.
- No additional manual acceptance was required for this test-only plan. These local results do not establish clean-device compatibility, author acceptance of a product release, or desktop CI acceptance. F-01 remains deferred and incomplete.
