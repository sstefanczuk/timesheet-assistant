# Review follow-ups: S-03

## F1 — Bound outstanding-day loading

- **Decision**: Fixed in the current follow-up.
- **Change**: Refresh loads the most recent seven calendar days through yesterday; `Load more...` appends older outstanding ranges in seven-day batches.
- **Coverage**: Desktop UI coverage verifies that an older outstanding day is initially absent and becomes visible after loading an older range.
- **Verification**: PASS — 32 desktop UI tests passed, 0 failed against `artifacts/publish-0.1.0-preview.120406/TimesheetAssistant.exe`; TRX: `artifacts/desktop-ui/sstefanczuk_SSTEFANCZUK-HPR_2026-12-04_20_07_48_net10.0.trx`. Release solution build succeeded with 0 warnings/errors; 123 UnitTests passed.
