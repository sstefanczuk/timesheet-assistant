# Test Plan

> Phased test rollout for this project. Strategy is frozen at the top
> (§1–§5); cookbook patterns at the bottom (§6) fill in as phases ship.
> Read before writing any new test.
>
> Refresh: re-run `/10x-test-plan --refresh` when stale (see §8).
>
> Last updated: 2026-11-28

## 1. Strategy

1. **Cost × signal.** Wybierz najtańszy test wykrywający dane ryzyko. Szybkie testy czystej logiki uzupełniaj testami rzeczywistej aplikacji, gdy potrzebny jest sygnał z UI, SQLite lub restartu.
2. **User concerns are first-class evidence.** Obawy użytkownika dotyczące krytycznej ścieżki, CI i UX mają wagę równą wymaganiom oraz historii zmian.
3. **Risks are scenarios, not code locations.** This plan documents *what
   could fail* and *why we believe it's likely* — drawn from documents,
   interview, and codebase *signal* (churn, structure, test base). It does
   NOT claim to know which line owns the failure. That knowledge is
   produced by `/10x-research` during each rollout phase. If the plan and
   research disagree about where the failure lives, research is the
   ground truth.

Zakres hot-spotów zaakceptowany przez użytkownika: `src/TimesheetAssistant/`, `src/TimesheetAssistant.UnitTests/`, `src/TimesheetAssistant.UiTests/`, bez wyników builda i generowanych plików. W 30 dniach znaleziono 27 commitów w tym zakresie; zestawienie ścieżek wskazuje intensywne zmiany w katalogach funkcji aplikacji i testów. Jest to sygnał zmian, nie dowód lokalizacji błędu.

## 2. Risk Map

Ocena High/Medium/Low: wpływ według utraty danych, błędnego rozliczenia lub utrudnienia pracy; prawdopodobieństwo według częstotliwości zmian i znanych problemów, nie jako pomiar częstości awarii.

| # | Risk (failure scenario) | Impact | Likelihood | Source (evidence — not anchor) |
|---|---|---|---|---|
| 1 | Zapisany wpis znika lub zmienia się po restarcie, albo błąd zapisu wygląda na sukces. | High | High | PRD: Guardrails, FR-005, NFR; roadmap: Verification during product development |
| 2 | Podsumowanie błędnie przypisuje czas lub tekst i prowadzi do błędnego rozliczenia. | High | High | PRD: US-01, FR-007–008, Business Logic; roadmap: S-02 |
| 3 | Zmiana przechodzi do maina mimo regresji krytycznej ścieżki lub braku wykonanych testów UI. | High | High | Wywiad: krytyczna ścieżka i CI; roadmap: F-01; UiTests README: deferred CI release gate |
| 4 | Użytkownik nie może sprawnie zapisać lub poprawić wpisu albo nie rozumie stanu i błędów. | Medium | High | Wywiad: znaczenie UX; PRD: FR-002, FR-005, FR-007 |
| 5 | Nieprawidłowy czas lub nietypowy tekst powoduje uszkodzenie widoku albo istniejących danych. | High | Medium | PRD: FR-005, FR-007, Guardrails; aplikacja przyjmuje dane użytkownika |
| 6 | Niepełny lub przekroczony dzień dopuszcza końcowe podsumowanie albo kompletny dzień go nie udostępnia. | Medium | High | PRD: FR-007–008; roadmap: S-02 |

### Risk Response Guidance

| Risk | What would prove protection | Must challenge | Context `/10x-research` must ground | Likely cheapest layer | Anti-pattern to avoid |
|---|---|---|---|---|---|
| #1 | Wpis przetrwa restart; błąd nie potwierdzi zapisu i nie usunie wcześniejszych danych. | Widoczny wpis oznacza trwały zapis. | Granica zapisu, stan danych, scenariusze awarii i istniejące testy. | UI rzeczywistego EXE | Sam happy path bez restartu. |
| #2 | Wyniki US-01, remis i osobne wpisy mają wartości z PRD. | Najdłuższy ticket to najdłuższy pojedynczy wpis. | Reguły i istniejące przypadki, dane i kolejność. | Unit; UI dla ścieżki | Wyliczenie oczekiwań kodem produkcyjnym. |
| #3 | Wykonany test ścieżki przechodzi; kontrolowana awaria i brak testów blokują wymagany check. | Zielony build albo samo uruchomienie runnera dowodzi ochrony maina. | F-01, workflow, wymagane kontrole gałęzi, dowody TRX i przyczyna awarii środowiska. | Desktop UI i kontrolowana próba CI | Osobne zadanie dublujące F-01 lub uznanie lokalnego sukcesu za CI. |
| #4 | Można wykonać i poprawić podstawową pracę; stan, fokus i komunikaty są zrozumiałe. | Samo przejście klikanej ścieżki dowodzi użyteczności. | Widoczne interakcje, klawiatura, ręczne kryteria autora. | UI + ręczna ocena autora | Kruchy snapshot jako dowód UX. |
| #5 | Tekst z potencjalnie aktywną składnią pozostaje danymi; błędny czas nie niszczy wpisów. | Walidacja poprawnych danych wystarczy dla nietypowego wejścia. | Rzeczywiste granice wejścia, renderowania i zapisu. | Unit lub UI, zależnie od granicy | Wymyślone zagrożenia sieciowe poza zakresem MVP. |
| #6 | Podsumowanie dostępne dokładnie dla odpowiedniego stanu dnia; przekroczenie pozostaje widoczne. | Jeden kompletny przykład dowodzi stanów brzegowych. | Reguły gotowości i istniejące przypadki. | Unit + celowy UI | Test lustrzany implementacji. |

## 3. Phased Rollout

Każda faza bada istniejące pokrycie przed dodaniem testów. `change opened` w pierwszym wierszu rezerwuje identyfikator dla przekazania `/10x-new`; folder powstaje w kolejnym kroku. Faza 4 odwołuje się do istniejącego F-01 i czeka na zakończenie wycinków produktowych zgodnie z roadmapą.

| # | Phase name | Goal (one line) | Risks covered | Test types | Status | Change folder |
|---|---|---|---|---|---|---|
| 1 | Persistence and Saving | Udowodnić zachowanie wpisów po restarcie i czytelne skutki błędu zapisu. | #1, #5 | unit, desktop UI | change opened | context/changes/testing-persistence-and-saving |
| 2 | Summaries and Critical Path | Udowodnić wartości PRD oraz przepływ zapis → restart → Jira/MyWork. | #1, #2, #6 | unit, desktop UI | not started | — |
| 3 | Usability | Ustalić i sprawdzić kryteria pracy z wpisami, klawiaturą i komunikatami. | #4, #5 | desktop UI, manual | not started | — |
| 4 | Desktop CI F-01 | Udowodnić bramkę krytycznej ścieżki, w tym kontrolowany błąd i ochronę maina. | #3 | desktop UI, CI | implementing | context/changes/verify-desktop-ui-path |

Faza 4 korzysta z istniejącej zmiany i jej planu; nie otwieraj duplikatu. Rozpocznij ją dopiero po S-01–S-08, przed zamknięciem M-1. Zgodnie z roadmapą lokalna weryfikacja UI nie czeka na F-01. Nie uznawaj testów za gwarancję 100% poprawności.

## 4. Stack

Profil: `sparse` — 15 plików testowych, skoncentrowanych na Workdays; infrastruktura istnieje, a inne funkcje MVP są jeszcze planowane. Liczba plików nie dowodzi pokrycia ryzyk.

| Layer | Tool | Version | Notes |
|---|---|---|---|
| Pure logic | .NET / xUnit / Shouldly | 10 / 2.9.3 / 4.3.0 | Bez Playwright, EXE, WebView2 i rzeczywistego storage. |
| Desktop UI | Playwright .NET / xUnit | 1.64.1 / 2.9.3 | Publikowany Windows EXE, odizolowane dane i profile; SQLite w scenariuszach UI. |
| UX | Ręczna ocena autora + istniejące UI | — | Kryteria do doprecyzowania w fazie 3; nie udawać, że sam test automatyczny dowodzi użyteczności. |

**Stack grounding tools (current session):**
- Docs: Context7/framework docs MCP — not available in current session; oficjalny [Playwright WebView2](https://playwright.dev/dotnet/docs/webview2) i [Microsoft unit testing](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-best-practices) przez web; checked: 2026-11-27.
- Search: Exa.ai — not available in current session; dostępny web, otwarto oficjalne strony; checked: 2026-11-27.
- Runtime/browser: narzędzie browser dostępne, Playwright MCP not available in current session; nie użyto; checked: 2026-11-27.
- Provider/platform: GitHub connector not available in current session; lokalne dowody workflow i F-01; checked: 2026-11-27.

## 5. Quality Gates

| Gate | Where | Required? | Catches |
|---|---|---|---|
| Build i pure UnitTests | lokalnie i obecne CI przed pakowaniem | wymagane obecnie | Błędy builda i regresje logiki. |
| Opublikowany EXE i UiTests | lokalnie dla każdego wycinka | wymagane obecnie | Regresje przepływów desktopowych i trwałości; dowody przy zmianie. |
| Ocena UX autora | lokalnie | planowana w fazie 3 | Problemy użyteczności, których nie rozstrzygają asercje. |
| Desktop UI i kontrolowany błąd w CI | istniejące F-01, faza 4 | planowane po wycinkach, przed zamknięciem M-1 | Niedziałający krytyczny przepływ i nieskuteczna bramka; sprawdzić wymagany check przed scaleniem. |

Zielony obecny build CI nie dowodzi działania desktop UI. Odbiór F-01 wymaga udanego uruchomienia oraz kontrolowanej awarii, zgodnie z jego planem. Dodatkowo wymagane są właściwa konfiguracja ochrony `main` i jej weryfikacja, zanim będzie można twierdzić, że check blokuje scalanie.

## 6. Cookbook Patterns

### 6.1 Czysta logika i granice czasu
`src/TimesheetAssistant.UnitTests/Features/Workdays/WorkdayServiceTests.cs` sprawdza osobno dodanie i edycję z poprawnym ID i tytułem oraz `6h 60m`. Oczekuje błędu czasu, braku wywołania magazynu i zachowania wcześniej zapisanego wpisu. Fake store nie używa SQLite ani dysku. Granice parsera znajdują się w `DurationParserTests.cs`; oczekiwania podawaj niezależnie od kodu produkcyjnego. Uruchom `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj -c Release`.

### 6.2 Zapis, błąd i restart
`src/TimesheetAssistant.UiTests/Features/Workdays/WorkdayStorageTests.cs` zapisuje dane przez UI, blokuje SQLite transakcją należącą do scenariusza i sprawdza błąd, zachowany formularz oraz brak komunikatu sukcesu dla nieudanej operacji. Po zwolnieniu blokady restart potwierdza wcześniejszy wpis i brak nieudanego zapisu; ponowna próba sprawdza odzyskanie. Nie opieraj asercji na starym komunikacie sukcesu. `WorkdayRecordingTests.cs` sprawdza błędną edycję czasu po restarcie oraz dokładny tekst `<b>literal</b>` i `O'Reilly & Co`, brak elementu `b` w komórce i zachowanie osobnego wpisu. `DesktopScenario` izoluje dane, a każdy start ma własny profil WebView2. Uruchom pełny projekt UiTests na świeżo opublikowanym EXE oraz z poprzednim EXE według `src/TimesheetAssistant.UiTests/README.md`; wynik lokalny nie potwierdza F-01.

### 6.3 Podsumowania obu systemów
TBD — see §3 Phase 2: zapis → restart → podsumowania i przypadki remisów.

### 6.4 Obsługa klawiaturą i komunikaty
TBD — see §3 Phase 3: obserwowalne kryteria UI oraz ocena autora.

### 6.5 Bramka desktopowa
TBD — see §3 Phase 4 and existing F-01: wynik runnera, niepusty TRX i kontrolowana awaria.

## 7. What We Deliberately Don't Test

- **Osobna pośrednia warstwa testów integracyjnych** — użytkownik wybrał szybkie testy czystej logiki i testy UI rzeczywistej aplikacji; ponownie ocenić tylko po zmianie tej decyzji. Testy UI nadal obejmują rzeczywiste SQLite i restart.
- Integracje Jira/MyWork, konta, synchronizacja i systemy inne niż Windows — poza MVP według PRD; ponownie ocenić po zmianie zakresu.

## 8. Freshness Ledger

- Strategy (§1–§5) last reviewed: 2026-11-27
- Stack versions last verified against local project manifests: 2026-11-27
- AI-native tool references: brak rekomendacji; availability checked: 2026-11-27

Uruchom `/10x-test-plan --refresh`, gdy pojawi się nowe istotne ryzyko, data sprawdzenia narzędzia przekroczy trzy miesiące, zmieni się stos albo wykluczenia przestaną odpowiadać decyzjom użytkownika.

Decyzja 2026-12-05: częste lokalne sprawdzenie UI po publikacji uruchamia grupę `Category=Smoke` w projekcie UiTests; pełny projekt UiTests uruchamia się wyłącznie na żądanie użytkownika, także przed większym wydaniem według jego decyzji. Scenariusze właściwe dla zmiany mogą wymagać dodatkowej weryfikacji. F-01 pozostaje odłożone.
