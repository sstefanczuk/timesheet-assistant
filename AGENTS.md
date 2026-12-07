# Repository Guidelines

Timesheet Assistant is a Windows desktop application built with .NET 10 MAUI Blazor Hybrid, C#, Razor, and WebView2. The repository contains workday recording with SQLite persistence, a portable Core library, pure-logic xUnit tests and real desktop UI scenarios.

## Critical Rules

- Write all Git commit subjects and bodies in English.

- Keep the application Windows-only: `net10.0-windows10.0.19041.0`. Retain the `TargetFrameworks` property in @src/TimesheetAssistant/TimesheetAssistant.csproj; do not reintroduce Android, iOS, MacCatalyst, or Tizen targets without an explicit request.
- Use English for all content under `src/`, including comments, documentation, tests, and UI text; see @src/AGENTS.md.
- Treat `context/archive/` as immutable. Create new change documentation under `context/changes/` instead of editing archived changes.
- Keep credentials, signing certificates, build output, and Visual Studio state out of commits; follow @.gitignore.

## Feature Branch and PR Workflow

Create a feature branch from `main` and make feature commits there. Open a pull request to `main` and wait for the Windows build and pure unit tests before merging. As of 2026-12-03, GitHub protects main, requires a pull request and the successful GitHub Actions `build` check, enforces restrictions for administrators, and blocks force pushes and deletion. No second reviewer is required. Do not treat a green build as desktop UI acceptance: run the applicable real desktop UI tests locally, and retain F-01 for the deferred hosted gate.

## Build and Verification

Run commands from the repository root on Windows with the .NET 10 SDK and `maui-windows` workload installed.

- `dotnet build TimesheetAssistant.sln` builds the application and all test projects.
- `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` runs pure-logic tests before packaging.
- After publishing, set `TIMESHEET_ASSISTANT_TEST_APP` to the absolute path of the Release `TimesheetAssistant.exe`, then run `dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj --filter "Category=Smoke" --logger trx` for frequent checks; run the full `src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj` only at the user's request. Windows and WebView2 Evergreen Runtime are required; see @src/TimesheetAssistant.UiTests/README.md for publication commands. A request to review or accept a feature is not authorization to run the full UI suite; if the user has not explicitly asked for the full suite, stop before that command and ask.
- `dotnet list TimesheetAssistant.sln package --vulnerable --include-transitive --source https://api.nuget.org/v3/index.json` audits direct and transitive dependencies.

Launch the application from Visual Studio using the Windows target. Report blocked checks separately from successful checks.

## Layout and Implementation

@TimesheetAssistant.sln contains the application in `src/TimesheetAssistant/` and tests in `src/TimesheetAssistant.UnitTests/` and `src/TimesheetAssistant.UiTests/`. Organize product code and tests by feature under `Features/<FeatureName>/` within each applicable project, following @src/AGENTS.md; keep feature-owned Razor pages with their feature. Shared Razor layouts/routing remain in `Components/`; web assets belong in `wwwroot/`, MAUI assets in `Resources/`, and Windows integration in `Platforms/Windows/`. Register application services in @src/TimesheetAssistant/MauiProgram.cs. Follow @.editorconfig and the C# style and spacing rules in @src/AGENTS.md.

Use @context/foundation/prd.md for product scope and @context/foundation/tech-stack.md for stack decisions. Local persistence is required by the MVP; Jira/MyWork integrations and authentication remain out of scope.

## Tests and Delivery

@src/TimesheetAssistant.UnitTests/README.md and @src/TimesheetAssistant.UiTests/README.md record the current test setup. Playwright .NET launches the real Release application and connects to its WebView2 for isolated workday CRUD, restart, ownership and storage-failure scenarios. Current execution and author-acceptance evidence is recorded in context/changes/record-persistent-workday/verification.md; clean-device compatibility remains unverified. See @context/deployment/deploy-plan.md for release gates and the pending CI evidence.

The implemented test architecture uses separate `TimesheetAssistant.UnitTests` (pure logic, without Playwright, WebView2, an EXE or real storage) and `TimesheetAssistant.UiTests` (real application workflows). S-01 includes explicit persistence/restart scenarios and scenario-owned domain-storage isolation; acceptance requires recorded successful execution and author confirmation. Do not introduce an IntegrationTests project. See @context/foundation/tech-stack.md.

Run UnitTests before packaging and the UiTests smoke group against `artifacts/publish-<version>/TimesheetAssistant.exe` after packaging. Run the full UiTests suite only at the user's request, including before a larger release when they decide. Add targeted verification appropriate to the changed feature. Separate unit and UI suites by project paths; select the UI smoke group with `--filter "Category=Smoke"` and verify at least one test executed. `artifacts/desktop-ui/` holds TRX and per-session logs, plus screenshots/traces when available on failure. CDP and unique profiles apply only to the launched child, never global debug settings.

The desktop CI gate is deferred as of 2026-11-11. Its workflow candidate is preserved in local branch `wip/f-01-desktop-ui-gate-20261111` at `8980a91`; main retains its existing build/package/release workflow without the desktop gate. The candidate requires a successful runner exit and a TRX with at least one executed test and no failures, and uploads `desktop-ui-diagnostics` separately even after failure with three-day retention. Continue local desktop verification; a green main build does not establish desktop CI acceptance. F-01 remains incomplete until successful and controlled-failure CI runs are recorded.

Under roadmap v3, F-01 does not block planning, implementation or local acceptance of product slices S-01–S-08. Verify each feature with appropriate local unit and real desktop UI tests and record the results; S-01 must cover isolated storage and save/restart/read behavior. Resume the remaining CI work in the existing F-01 after all product slices, before closing M-1. Do not create a duplicate CI item or treat the earlier Counter smoke as evidence for new features.

Follow the observed commit style: `chore: initialize Windows MAUI Blazor solution`, `docs: add root agent instructions`.

<!-- BEGIN @przeprogramowani/10x-cli -->

## Zestaw narzędzi AI 10xDevs — Moduł 2, Lekcja 5 (interfejs 10xDevs 4.0)

**W przypadku prac nad interfejsem w widoku, który jest już renderowany, zacznij od `/10x-ui <view>`.** To
punkt wejścia: krótki audyt wstępny, sugerowany change-id oraz polecenie `/10x-new`, które należy
uruchomić, a następnie opis audytu dla `/10x-research`. Zmiana wizualna przechodzi przez ten sam łańcuch
co każda inna zmiana (`/10x-new` → `/10x-research` → `/10x-plan` → `/10x-implement` →
`/10x-impl-review`); `/10x-ui <change-id>` wznawia proces na pierwszym kroku, który nie został jeszcze wykonany. Obejmuje
zasady:
kiedy zacząć i który widok wybrać, audyt pod kątem opłat, kontrakt systemu projektowego w formie,
w jakiej realizuje go to repozytorium, stany komponentów, bramkę zrzutu ekranu oraz zasadę, która
utrzymuje kolejnego agenta w ramach kontraktu. Katalog `references/` zawiera listę kontrolną jakości.

Tworzenie widoku po raz pierwszy nie jest zadaniem dla `/10x-ui` — zbuduj go poprzez
zwykły łańcuch, a następnie wróć do niego z `/10x-ui`.

<!-- END @przeprogramowani/10x-cli -->
