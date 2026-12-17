## Description
A minimal .NET MAUI Blazor Hybrid Windows application starts locally, but its WebView2 fails to initialize on GitHub-hosted Windows runners. The issue reproduces without remote debugging or Playwright. The application process remains alive while observed WebView2 child processes exit with `0x80000003` before cleanup.

## Reproduction
Source and workflow: https://github.com/sstefanczuk/timesheet-assistant/tree/5effe0173be3d32fd6bf4069e48e2cc624c0b713/scripts/maui-probe and https://github.com/sstefanczuk/timesheet-assistant/blob/5effe0173be3d32fd6bf4069e48e2cc624c0b713/.github/workflows/webview2-minimal-probe.yml

The workflow publishes the minimal app for win-x64, launches it with an isolated WebView2 profile, and waits for a Razor OnAfterRender marker. It runs separate cases without and with CDP. WebView2 initialization starts but the initialized and render markers never arrive within 60 seconds. In the CDP case Playwright cannot connect. Cleanup succeeds.

Windows 2022 run: https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49081607535
Windows 2025 run: https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49080168822

## Expected
The WebView2 initializes and the Razor component renders as it does locally; with CDP enabled Playwright can click its button.

## Environment and controls
.NET SDK 10.0.403; pinned MAUI workload set 10.0.402.1; Windows x64; Release, unpackaged and self-contained. Windows 2022 image win22 20261207.389.1; Windows 2025 image win25-vs2026 20261207.335.1. A separate WinForms WebView2 control passed on each hosted runner. Both MAUI scenarios passed locally. The driver launches the process in a private Windows job using a medium-integrity token when elevated. Logs in the linked runs include observed process exits; Actions artifacts may expire.

## Notes
The exact crashing native module and cause are unknown. This is not a claim that CDP causes the crash. Related but not confirmed equivalent: https://github.com/actions/runner-images/issues/9537. Is this a known limitation or is there a recommended way to diagnose WebView2 initialization on hosted Windows agents?
