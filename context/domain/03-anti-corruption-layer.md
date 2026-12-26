---
title: "ACL lokalnego magazynu: odizolowanie dostawcy SQLite"
created: 2026-12-20
type: refactor-plan
---

# Co trzeba odizolować

**Decyzja:** zamknąć Microsoft.Data.Sqlite za portami magazynu i osobną sondą testową. Nie zmieniać silnika, schematu ani formatu pliku. Największy problem to nie SQL w repozytorium, lecz fakt, że otwieranie bazy i interpretacja jej stanu są też obowiązkami hosta i scenariuszy akceptacyjnych.

## 0. Kontekst i zakres dowodów

Stan 00f5eb7. Ścieżki poniżej względem korzenia; skróty: A = src/TimesheetAssistant, C = src/TimesheetAssistant.Core, T = src/TimesheetAssistant.UiTests, U = src/TimesheetAssistant.UnitTests, W = Features/Workdays, E = Features/EntryTemplates, P = scripts/webview2-probe. S = A/W/SqliteWorkEntryStore.cs, B = A/W/StorageInitialization.cs. Numery dotyczą stanu przed zmianą.

README.md:5 opisuje przygotowanie wpisów dla Jira i MyWork, nie wywołania ich SDK. context/foundation/prd.md:116 wymaga pracy lokalnej mimo awarii Jiry. context/foundation/tech-stack.md:32 mówi „bez backendu chmurowego; wpisy pozostają lokalne”, a :38–39 oddzielają czystą logikę od rzeczywistego EXE. **Nie ma obietnicy wymienności dostawcy ani Playwright.** Izolacja danych testowych nie oznacza wymienności biblioteki.

Windows .NET 10 MAUI Blazor Hybrid, Razor/WebView2 (A/TimesheetAssistant.csproj:4, README.md:5, context/foundation/tech-stack.md:32). Core → brak bezpośrednich pakietów; host i UnitTests zależą od Core, UiTests sterują osobnym procesem. Bezpośrednie zależności manifestów (nie tranzytywne):

- A/TimesheetAssistant.csproj:62–65,69 — Microsoft.Maui.Controls i Microsoft.AspNetCore.Components.WebView.Maui (MauiVersion), Microsoft.Extensions.Logging.Debug 10.0.0, Microsoft.Data.Sqlite 10.0.11, referencja Core.
- T/TimesheetAssistant.UiTests.csproj:12–16 — Microsoft.Playwright 1.64.1, Microsoft.Data.Sqlite 10.0.11, Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3, xunit.runner.visualstudio 3.1.4.
- U/TimesheetAssistant.UnitTests.csproj:11–15,24 — te same trzy pakiety testowe, Shouldly 4.3.0, coverlet.collector 6.0.4, Core.
- Poza produktem: P/WebView2Probe.csproj:10 i P/Program.cs:2 — Microsoft.Web.WebView2 1.0.3179.45; sterownik poniżej.

## 1–2. Inwentaryzacja i ranking

Liczenie: unikalne pliki z nazwą pakietu w kodzie i manifestach, następnie osobno zależności pośrednie. Nie liczę dokumentacji, wyników kompilacji ani każdego konsumenta portu jako importu.

| Priorytet | Zasięg | Koszt wymiany dziś | Deklaracja |
|---|---|---|---|
| 1. Microsoft.Data.Sqlite | 11 plików: adapter, rozruch, testy; pośrednio DI i bramka Razor | wysoki: ryzyko zmiany trybu tworzenia, blokad, migracji i odczytu istniejących danych | brak; obowiązuje trwałość i atomowość |
| 2. Microsoft.Playwright | 20 plików: fixture, obiekty ekranów, scenariusze i osobny sterownik sondy | wysoki nakład przepisywania lokatorów i oczekiwań, ale bez ryzyka dla danych użytkownika | brak; technologia wybrana jawnie |

**#1 — pełna lista bezpośrednia i los plików.** Po zmianie żaden z tych plików w obecnej lokalizacji nie zawiera nazwy pakietu.

| Dziś | Po |
|---|---|
| A/TimesheetAssistant.csproj:65; T/TimesheetAssistant.UiTests.csproj:13 | referencje do neutralnie nazwanych projektów ACL zamiast pakietu |
| S:2 | implementacja przeniesiona do ACL, typ wewnętrzny |
| B:3,13,59,72,96 | wyłącznie fabryka portów, stan i czas życia |
| T/E/EntryTemplateEntryFlowTests.cs:1,94; T/E/EntryTemplateManagementTests.cs:1,73,86,113 | przygotowanie szablonów i inspekcja przez sondę |
| T/W/OutOfOfficeStorageTests.cs:1,61,82,106; T/W/TransferPreviewTests.cs:1,20,39,68,80,100,128 | stan dnia, potwierdzenia i blokada przez sondę |
| T/W/WorkEntryHistoryUpgradeTests.cs:2,20,47,74,92,112; T/W/WorkdayStorageTests.cs:1,297 | historyczne bazy, kontrola stanu i awarie przez sondę |
| T/W/WorkdaySummaryTests.cs:1,187,194,207 | usunąć zbędny import; blokada jest plikowa, nie przez SDK |

Pośrednio A/MauiProgram.cs:29,32,35,38,41,44 i A/W/StorageGate.razor:13 używają właściwości o konkretnym typie. T/DesktopScenario.cs:15 zna nazwę pliku; T/W/WorkEntryDuplicationTests.cs:153 i T/W/WorkEntryHistoryTests.cs:140 znają blokadę plikową, nie bibliotekę. Przenieść obsługę pliku do sondy, przekazywać jej katalog scenariusza.

**#2 — pełna lista bezpośrednia** (bez zmian w tym planie):

- P/driver/ProbeDriver.csproj:9, P/driver/Program.cs:4, T/TimesheetAssistant.UiTests.csproj:12, T/DesktopAppFixture.cs:5.
- T/E/EntryTemplateEntryFlowTests.cs:2, T/E/EntryTemplateManagementTests.cs:2.
- T/W/EntryExperienceTests.cs:1, T/W/OutOfOfficeStorageTests.cs:2, T/W/OutstandingDaysTests.cs:2, T/W/TransferPreviewTests.cs:2, T/W/WorkdayInputTests.cs:1, T/W/WorkdayRecordingTests.cs:1, T/W/WorkdayScreen.cs:1, T/W/WorkdayStorageTests.cs:2, T/W/WorkdaySummaryScreen.cs:1, T/W/WorkdaySummaryTests.cs:2, T/W/WorkEntryDuplicationTests.cs:1, T/W/WorkEntryHistoryScreen.cs:2, T/W/WorkEntryHistoryTests.cs:1, T/W/WorkEntryHistoryUpgradeTests.cs:3.

T/W/WorkdayScreen.cs:11 wystawia „public ILocator Editor”, a T/W/WorkdayRecordingTests.cs:2 importuje „using static Microsoft.Playwright.Assertions;”. To przeciek przez abstrakcję ekranu, nie do domeny. MAUI/Blazor obsługują host i prezentację, pozostałe narzędzia testowe nie definiują kontraktów produktu. Brak granicy HTTP i dowodu na SDK serwera w bundlu klienta.

## 3. Diagnoza i before/after

| Przed — fragment | Po — wywołanie |
|---|---|
| B:13 „public SqliteWorkEntryStore? Store”; A/W/StorageGate.razor:13 „Storage.Store is null” | bramka widzi tylko stan IsReady, bez dostępu do magazynu |
| B:59,96 dwukrotne „new SqliteWorkEntryStore”; B:72 i S:918 rozpoznają SqliteException | fabryka OpenExistingOrCreate i wspólny translator błędów ACL, osobne wyniki startu i operacji |
| T/E/EntryTemplateEntryFlowTests.cs:94 i T/W/TransferPreviewTests.cs:20 „Data Source={scenario.DatabasePath};Pooling=False” | probe.SeedTemplates(...) / probe.SeedTransfers(...); jeden konstruktor połączeń sondy |
| T/E/EntryTemplateManagementTests.cs:86 i T/W/OutOfOfficeStorageTests.cs:61 „Mode=ReadOnly;Pooling=False” | probe.InspectTemplates() / probe.InspectDay(date), bez SQL w scenariuszu |
| S:225,283,734,772 powtarzają DateOnly.ParseExact; S:959 to samo dla wpisu | jeden kodek daty w ACL; format formularza A/W/EntryDraft.cs:8 pozostaje niezależny |

Najgroźniejsza różnica: brak Mode może utworzyć pusty plik zamiast wykryć jego brak. T/W/WorkdayStorageTests.cs:302 już rozróżnia ReadWriteCreate i ReadWrite. To ryzyko fałszywego wyniku testu, nie stwierdzona utrata danych. Nie duplikować istniejącej centralizacji: S:541,677,791,827,855 już delegują do ReadEntry. A/W/WorkEntryHistory.razor:102 już otrzymuje WorkEntryHistorySnapshot — zachować ten kontrakt.

## 4. Projekt granicy

Wykorzystać encję WorkEntry (C/W/WorkEntry.cs:3–4), nie dodawać jej metod przyjmujących SqliteDataReader. Jedynym właścicielem **kształtu wpisu na styku z biblioteką** będzie niezmienny VO WorkEntryRecord w ACL. Domena zna tożsamość i korektę, VO zna projekcję, parametry i odtworzenie encji. Nie mapować szablonów jako wpisów. Pseudokod:

```text
Core: WorkEntry.Correct(WorkEntryValues validated) -> WorkEntry
  return copy changing JiraId, Title, Description, DurationMinutes only

ACL: internal WorkEntryRecord(Guid id, DateOnly day, WorkEntryValues values, long? order)
  FromDomain(WorkEntry e) -> record(e.Id, e.WorkDate, fields(e), e.CreationOrder)
  ForInsert(Guid id, DateOnly day, WorkEntryValues v) -> record(id, day, v, null)
  Read(SqliteDataReader r) -> record
    parse Guid "D", invariant day "yyyy-MM-dd", three strings, Int32 minutes, Int64 order
    reject missing/invalid required fields as storage error
  Bind(SqliteCommand cmd) -> void
    bind $id, $date as canonical text; $jira, $title, $description trimmed; $minutes as integer
    never write creation_order
  ToDomain() -> WorkEntry
    require order present; restore all seven fields without trimming historical data
```

Zachować kolejność kolumn S:12, wiązanie S:948–953 i RETURNING S:812–815. Dla INSERT odczytać wynik przed ToDomain; UPDATE zachowuje klucz, datę i kolejność (C/W/IWorkEntryStore.cs:18–19). Kodeki skalarne współdzielić wewnątrz ACL, nie eksportować czytnika.

**Wąski port historii** zamiast całego IWorkdayStore w C/W/WorkEntryHistoryService.cs:3. Potrzebne są dokładnie odczyty z :39,49,60,61,65,93:

```text
Core: IHistoryReader
  ReadDayAsync(DateOnly date, CancellationToken ct = default) -> Task<WorkdaySnapshot>
  ReadHistoryAsync(DateOnly beforeExclusive, int dayLimit, CancellationToken ct = default) -> Task<WorkEntryHistoryPage>
  ReadHistoryRangeAsync(DateOnly fromInclusive, DateOnly beforeExclusive, CancellationToken ct = default) -> Task<WorkEntryHistoryPage>

ACL: internal SqliteWorkEntryStore : IHistoryReader, ...existing ports
  ReadHistoryAsync(before, limit, ct):
    validate limit; enter serialized execution honoring ct
    begin deferred transaction; select complete dates newest first and detect older
    load day types and entries within same snapshot; map via WorkEntryRecord.Read(...).ToDomain()
    commit; return page(days, hasOlder); dispose on every exit
```

Wspólne sygnatury wydzielić do bazowych interfejsów odczytu stron i dnia, dziedziczonych odpowiednio przez istniejące porty i IHistoryReader, bez powielania implementacji. Zachować atomowość C/W/IWorkEntryStore.cs:3 i snapshot S:709. Pozostałe operacje zostają za obecnymi portami (S:8–9).

Host rejestruje stabilną fasadę AddLocalStorage i pobiera z jednej sesji tylko odpowiednie porty. B zachowuje lease katalogu, Retry i kolejność zwalniania; ACL przejmuje kontrolę pliku, migracje, publikację tymczasowego pliku bez nadpisania i sprzątanie. Jeden właściciel sesji, nie sześć niezależnych połączeń singleton. UI → serwis → port → ACL; w drugą stronę strona domenowa → snapshot → Razor. Żadnego SQL, wyjątku dostawcy ani uchwytu w publicznym kontrakcie.

### Decyzje wynikające z dokumentacji Microsoft

- [Connection strings](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/connection-strings): domyślne ReadWriteCreate może tworzyć, pooling jest domyślnie włączony. W fabryce ACL stosować builder, ReadOnly do inspekcji, ReadWrite dla istniejącego pliku i utworzonego wcześniej pliku tymczasowego, jawne tworzenie tylko dla nowych fixture, Pooling=false. Zachować S:22–23,35 i B:102.
- [Async limitations](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async): metody async wykonują się synchronicznie. Utrzymać wykonywanie poza wątkiem UI (S:908), nie obiecywać przerwania trwającego SQL przez token.
- [Transactions](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions): transakcja odroczona rozpoczyna się przy pierwszym poleceniu; nie eskalować odczytu do zapisu. Zapisy pozostawić w jednej transakcji jak S:808. [Data types](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/types): zachować jawne TEXT i INTEGER, nie polegać na automatycznej reprezentacji GUID nowego dostawcy.

## 5. Dowód projektowy wymiany

Docelowo src/ACL/LocalStorage/ zawiera projekt adaptera zależny od Core, a src/ACL/StorageProbe/ osobny projekt wyłącznie dla UiTests. Neutralne nazwy projektów i fasad pozostają stałe. Oba manifesty pakietu wewnątrz ACL. Sonda ma niezależne historyczne skrypty i inspekcje (T/W/WorkEntryHistoryUpgradeTests.cs:33,96,115), bez korzystania z produkcyjnego mappera do weryfikacji własnych wyników. Blokada zwraca IDisposable, nie połączenie. Sonda nie trafia do EXE.

Próba wymiany na innego dostawcę **tego samego SQLite**:

1. Zmieniają się tylko manifesty, otwieranie, komendy, transakcje, kodeki i tłumaczenie błędów w obu adapterach ACL.
2. Bez DDL i zmiany wersji: te same tabele, plik, formaty, sortowanie, parametry logiczne i semantyka RETURNING. Dostawca nieobsługujący ich wymaga emulacji w ACL albo odpada.
3. Bez zmian w Core, API portów, DI hosta, Razor, UnitTests i scenariuszach UiTests: przekraczają granicę tylko modele, stan, operacje sondy i wyniki. Zmiana silnika nie jest objęta dowodem. To warunek projektu, nie wykonany eksperyment.

## 6. Fazy i odbiór

1. **Charakterystyka.** Gałąź z main, zmiana w context/changes/, spisać zachowanie istniejących baz, uszkodzenia, wersji przyszłej, braku pliku, blokad i Retry. Utrwalić oczekiwane wartości po restarcie i po korekcie.
2. **Core i host.** Wydzielić odczyty, dostosować fake i DI. Czyste testy granic stron, korekty i zachowania kolejności. Zastąpić Store w bramce stanem gotowości.
3. **Adapter produktu.** Przenieść S i techniczną część B, wdrożyć VO i fabrykę. Bez migracji danych. Sprawdzić build, round-trip, rollback, brak nadpisania i zwolnienie blokad.
4. **Adapter testowy.** Przenieść wszystkie wymienione fixture, SQL i blokady do sondy. Sprawdzić, że inspekcja brakującej bazy nie tworzy pliku, a bazy historyczne sprawdzane są niezależnie.
5. **Bramki.** Po dodaniu nowych plików do indeksu uruchomić z korzenia:

```powershell
git grep -inF 'Microsoft.Data.Sqlite' -- '*.cs' '*.razor' '*.csproj' '*.props' '*.targets'
git grep -inE 'Sqlite(Connection|Command|Transaction|DataReader|Exception|WorkEntryStore)|PRAGMA user_version|sqlite_master' -- src ':!src/ACL/**' ':!*.md'
dotnet build TimesheetAssistant.sln
dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj
```

Pierwszy grep: wynik niepusty, wyłącznie src/ACL/; drugi: zero trafień. Dokumentacja i archiwum nie są zależnościami kompilacji. Sprawdzić też publiczne sygnatury ACL i kierunek referencji. Dla próbnej podmiany po refaktorze git diff --name-only poza src/ACL/ ma być pusty.

Po UnitTests opublikować Release według T/README.md, ustawić TIMESHEET_ASSISTANT_TEST_APP na bezwzględną ścieżkę artifacts/publish-<version>/TimesheetAssistant.exe. Uruchomić dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj --filter "Category=Smoke" --logger trx (co najmniej jeden wykonany, zero błędów), następnie filtrowane scenariusze magazynu, upgrade, historii, szablonów, nieobecności i transferów. Pełny zestaw tylko na żądanie. Zapisać wyniki i blokady osobno w verification.md zmiany; PR do main, wymagany build i testy jednostkowe nie zastępują lokalnej weryfikacji desktopowej.
