# Rozliczenie święta lub urlopu — plan implementacji

## Overview

Umożliwić ręczne oznaczenie pojedynczego dnia jako święta lub urlopu, jego rozliczenie w Jirze oraz bezpieczny powrót do zwykłego dnia. Zmiana realizuje S-05 i FR-003, FR-009 oraz FR-010.

## Current State Analysis

`WorkdaySummary.Create` wymaga 432 minut i zawsze tworzy podsumowanie MyWork z dodatkowymi 48 minutami. `TransferStatus.IsSettled` wymaga obu potwierdzeń. `SqliteWorkEntryStore` obsługuje schematy 2 i 3, a edycje wpisów transakcyjnie resetują statusy. `WorkdayPage.razor` łączy historię, podsumowania i listę zaległości; nie ma typu dnia ani ustawień specjalnego taska.

## Desired End State

Na stronie „Jira Work Items” użytkownik zarządza lokalnymi elementami zawierającymi Jira ID i Title oraz wybiera jeden w sekcji „Out of Office Work Item”. Dla święta i urlopu istnieje dokładnie jeden specjalny wpis 432 minut z kopią wybranego elementu. Jira wymaga potwierdzenia, MyWork jest nie dotyczy; zatwierdzenie i cofnięcie Jiry odpowiednio usuwa i przywraca zaległość. Zmiany typu, wpisów i statusów są trwałe i atomowe.

### Key Discoveries

- `src/TimesheetAssistant.Core/Features/Workdays/WorkdaySummary.cs:16` generuje obecnie oba zestawienia.
- `src/TimesheetAssistant.Core/Features/Workdays/TransferStatus.cs:9` reprezentuje dwa stany logiczne bez „nie dotyczy”.
- `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:32` sprawdza wersję i migruje dane, a `:130` resetuje potwierdzenia.
- `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:313` odświeża dzień przed podsumowaniem, a `:693` filtruje zaległości.

## What We're NOT Doing

- Automatycznego wykrywania świąt, seryjnego ustawiania dni, integracji z Jirą ani szablonów S-06.
- Przywracania poprzednich wpisów po zatwierdzonym zastąpieniu lub uruchamiania pełnego zestawu UI bez prośby autora.
- Zamykania F-01 ani uznawania kompilacji CI za odbiór desktopowy.

## Implementation Approach

Rozszerzyć domenę o typ dnia, wymagane systemy oraz lokalny katalog Jira Work Items i wybór jednego elementu. Zachować kopię wybranego elementu na dniu. W SQLite wykonać migrację i zmiany dnia w transakcjach, z kontrolą nieaktualnego stanu. Wykorzystać istniejące wzorce interfejsu oraz `src/TimesheetAssistant/UI-PLAYBOOK.md`; dodać dostępne ostrzeżenia, obsługę błędu i ponowienia. Widoczne teksty pod `src/` pozostają po angielsku.

## Critical Implementation Details

Potwierdzenie zastąpienia musi dotyczyć świeżo odczytanej zawartości dnia: jeżeli wpisy lub typ zmieniły się po ostrzeżeniu, przerwać operację i zażądać ponownego potwierdzenia. Usunięcie wpisów, utworzenie specjalnego wpisu, typ dnia, granica zaległości i reset potwierdzeń muszą zatwierdzać się razem albo wcale.

## Phase 1: UI strony Jira Work Items

### Overview

Przygotować widok na danych przykładowych, bez zapisu produktu.

### Changes Required:

#### 1. Jira Work Items i nawigacja

**File**: `src/TimesheetAssistant/Components/Layout/NavMenu.razor`, nowa strona funkcji pod `src/TimesheetAssistant/Features/`

**Intent**: Umieścić „Jira Work Items” na drugiej pozycji lewego menu i udostępnić osobną stronę do zarządzania katalogiem.

**Contract**: Pierwsza sekcja strony zapewnia prosty, interaktywny podgląd CRUD elementów z polami Jira ID i Title, oparty na przykładowych danych w pamięci. Druga sekcja, „Out of Office Work Item”, zawiera dropdown z tymi elementami i pozwala wybrać jeden dla dni Out of Office albo wyczyścić wybór. Usunięcie aktualnie wybranego elementu jest zablokowane z wyjaśnieniem, że należy najpierw zmienić lub wyczyścić wybór. Pokazać pusty stan, walidację i potwierdzenie usunięcia; zmiany są tymczasowe i nie zapisują się po opuszczeniu strony ani restarcie. Strona korzysta ze wspólnych wzorców nawigacji, formularzy i stylów. Trwałość, rzeczywiste błędy zapisu i ponawianie należą do fazy 3.

### Success Criteria:

#### Automated Verification:

- Rozwiązanie kompiluje się: `dotnet build TimesheetAssistant.sln`.

#### Manual Verification:

- Autor ocenia stronę Jira Work Items i stany widoku w rzeczywistej aplikacji; podgląd jest oznaczony jako nietrwały.

## Phase 2: UI strony głównej — nowy przycisk

### Overview

Przygotować przełącznik do oceny autora bez zmiany rzeczywistych danych.

### Changes Required:

#### 2. Zmiana typu

**File**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor`

**Intent**: Umożliwić zmianę dowolnego dostępnego dnia, również pustego zaległego dnia i dzisiaj, przy użyciu wybranego elementu Out of Office.

**Contract**: Bez wyboru użytkownik otrzymuje czytelną informację i drogę do strony „Jira Work Items”. Włączenie Out of Office wymaga ostrzeżenia i jawnego potwierdzenia zastąpienia istniejących wpisów. Powrót do pracy ostrzega o usunięciu specjalnego wpisu. Anulowanie zachowuje stan, a zapis i błędy są widoczne. Edycja, usuwanie i duplikacja specjalnego wpisu nie mogą obejść niezmienników typu dnia; zwykłe dodawanie jest zablokowane do zmiany typu.

**Sterowanie w wierszu dnia**: W wierszu podsumowania każdego dostępnego dnia umieścić dodatkowy przycisk z grafiką kojarzącą się z urlopem. W stanie wyłączonym jest delikatnie wyszarzony i nie ma widocznego tekstu; w stanie aktywnym używa mocnego akcentu i pokazuje na przycisku tekst „Out of Office”. Kliknięcie rozpoczyna włączenie, ponowne kliknięcie rozpoczyna wyłączenie. Wymagane ostrzeżenia i jawne potwierdzenia nadal obowiązują przed zapisaniem zmian; anulowanie i błąd nie zmieniają stanu przycisku. Przycisk ma dostępną nazwę, stan oraz obsługę klawiatury, z czytelnym wyglądem w obu motywach.

### Success Criteria:

#### Automated Verification:

- Rozwiązanie kompiluje się: `dotnet build TimesheetAssistant.sln`.

#### Manual Verification:

- Autor ocenia przycisk, ostrzeżenia, klawiaturę i oba motywy w rzeczywistej aplikacji; podgląd nie zmienia danych.

## Phase 3: Logika i zapis

### Overview

Podłączyć zaakceptowane widoki do reguł domeny i trwałego zapisu.

### Changes Required:

#### 1. Domena i kontrakty

**File**: `src/TimesheetAssistant.Core/Features/Workdays/`

**Intent**: Rozróżnić zwykły dzień i jeden wspólny typ Out of Office oraz wyliczać wymagane potwierdzenia i podsumowania według typu; nie przechowywać osobnego rozróżnienia święta i urlopu.

**Contract**: Dla dnia specjalnego Jira ma 432 minuty, MyWork nie ma wpisu ani doliczenia; tylko potwierdzenie Jiry decyduje o rozliczeniu. Zwykłe dni zachowują dotychczasowe reguły. Operacje zwykłych wpisów odrzucają dzień specjalny także poza UI.

#### 2. SQLite i konfiguracja

**File**: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs`

**Intent**: Dodać trwały typ dnia, katalog work itemów, wybór elementu Out of Office i bezpieczną zmianę dnia bez naruszenia danych.

**Contract**: Migracja 2 → aktualny schemat oraz 3 → aktualny schemat zachowuje wpisy, granicę zaległości i istniejące potwierdzenia; stare dni pozostają zwykłe. Katalog obsługuje trwałe dodawanie, odczyt, edycję i usuwanie elementów z Jira ID i Title zgodnymi z walidacją wpisów. Wybór wskazuje najwyżej jeden element katalogu i można go zmienić lub wyczyścić. Usunięcie wybranego elementu jest blokowane również w warstwie zapisu, dopóki wybór nie zostanie zmieniony lub wyczyszczony. Nowe dni zachowują kopię jego danych, a późniejsza edycja lub usunięcie nie zmieniają wcześniej zapisanych dni ani ich potwierdzeń. Zmiana typu resetuje potwierdzenia; powrót do zwykłego dnia usuwa specjalny wpis wyłącznie po potwierdzeniu. Odrzucone, anulowane i nieudane operacje nie zmieniają danych.

#### 3. Podsumowania i zaległości

**File**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor`, `src/TimesheetAssistant/Features/Workdays/TransferStatusBadge.razor`

**Intent**: Pokazać właściwe zestawienie i statusy oraz zachować dostęp do cofnięcia potwierdzenia w historii.

**Contract**: Jira pozwala kopiować dane i potwierdzać lub cofać transfer; MyWork wyświetla „Not applicable” bez kopiowania ani potwierdzania. Lista zaległości uwzględnia typ dnia, w tym po restarcie i cofnięciu; zwykłe dni działają jak wcześniej. Historyczny task nie zmienia się po edycji ustawienia.

### Success Criteria:

#### Automated Verification:

- Testy jednostkowe przechodzą: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj`.
- Scenariusze bazy potwierdzają migrację, atomowość, zachowanie danych i blokadę niedozwolonych zapisów.
- Rozwiązanie kompiluje się: `dotnet build TimesheetAssistant.sln`.

## Phase 4: Weryfikacja

### Overview

Sprawdzić rzeczywistą aplikację, izolowane dane i zachowanie po restarcie; zapisać dowody w folderze zmiany.

### Changes Required:

#### 1. Scenariusze i dowody

**File**: `src/TimesheetAssistant.UiTests/Features/Workdays/`, `context/changes/settle-holiday-and-leave/verification.md`

**Intent**: Pokryć istotne przepływy w opublikowanej aplikacji i zachować wynik oraz ograniczenia środowiska.

**Contract**: Obejmij CRUD work itemów, wybór i jego wyczyszczenie, blokadę usunięcia wybranego elementu, usunięcie po zmianie wyboru, brak wyboru, edycję i usunięcie elementu bez zmiany historii, trwałość po restarcie, dzień Out of Office, pusty i zajęty dzień, anulowanie i potwierdzenie, powrót, blokadę dodawania, Jira potwierdź/cofnij, MyWork nie dotyczy, migrację i błąd zapisu z ponowieniem. Dowody podają uruchomione testy, liczbę i wyniki; wymagany jest co najmniej jeden smoke.

### Success Criteria:

#### Automated Verification:

- Przechodzą ukierunkowane testy desktopowe oraz smoke opublikowanej aplikacji z `TIMESHEET_ASSISTANT_TEST_APP`, `--filter "Category=Smoke" --logger trx`; TRX potwierdza wykonanie co najmniej jednego testu.
- Testy jednostkowe przechodzą przed publikacją, a wyniki i ewentualne blokady są zapisane w `verification.md`.

#### Manual Verification:

- Autor potwierdza działanie i wygląd rzeczywistej aplikacji, w tym restart oraz ochronę wpisów; wynik zapisano w `verification.md`.

## Testing Strategy

Testy czystej domeny obejmują dzień Out of Office, zwykłe dni, kompletność i stany przeniesienia. Testy desktopowe na izolowanej bazie obejmują migrację i transakcyjne przypadki awarii, ponieważ osobny projekt IntegrationTests jest wykluczony. Przed pakowaniem uruchomić UnitTests, następnie opublikować Release według README UiTests i uruchomić testy ukierunkowane oraz smoke. Pełny zestaw UI tylko na prośbę użytkownika.

## Performance Considerations

Pobierać typy i statusy zakresami wraz z historią i zaległościami, unikając dodatkowego odczytu bazy dla każdego dnia.

## Migration Notes

Wersje 2 i 3 zachowują wszystkie istniejące dane; nie przypisywać dawnym dniom typu specjalnego na podstawie treści taska. Nieznane lub uszkodzone schematy nadal nie mogą być nadpisane. Starsza aplikacja może nie obsłużyć nowego schematu; przed wycofaniem wymagane jest świadome użycie zgodnej kopii danych.

## References

- [Roadmapa](../../foundation/roadmap.md), [PRD](../../foundation/prd.md), [UI Playbook](../../../src/TimesheetAssistant/UI-PLAYBOOK.md), [testy UI](../../../src/TimesheetAssistant.UiTests/README.md).

## Progress

### Phase 1: UI strony Jira Work Items

#### Automated

- [x] 1.1 Rozwiązanie kompiluje się: `dotnet build TimesheetAssistant.sln`.

#### Manual

- [x] 1.2 Autor ocenia stronę Jira Work Items i stany widoku w rzeczywistej aplikacji; podgląd jest oznaczony jako nietrwały.

### Phase 2: UI strony głównej — nowy przycisk

#### Automated

- [x] 2.1 Rozwiązanie kompiluje się: `dotnet build TimesheetAssistant.sln --no-restore` (0 ostrzeżeń, 0 błędów).

#### Manual

- [x] 2.2 Autor potwierdził ręczny odbiór przycisku, ostrzeżeń, klawiatury i obu motywów w rzeczywistej aplikacji.

### Phase 3: Logika i zapis

#### Automated

- [x] 3.1 Testy jednostkowe przechodzą: 131 testów, 0 błędów (Release, 2026-12-07).
- [x] 3.2 Ukierunkowane scenariusze desktopowe potwierdzają atomową konwersję i powrót Out of Office oraz migracje v2 i v3.
- [x] 3.3 `dotnet build TimesheetAssistant.sln --no-restore` przechodzi: 0 ostrzeżeń i błędów (2026-12-06).

### Phase 4: Weryfikacja

#### Automated

- [x] 4.1 Pełna suita desktopowa: 39/42 początkowo; po korekcie trzech nieaktualnych asercji wszystkie 3 wcześniej nieudane scenariusze przeszły. Łącznie potwierdzono 42 scenariusze; szczegóły i TRX w `verification.md`.
- [x] 4.2 Testy jednostkowe przechodzą przed publikacją; wyniki zapisano w `verification.md`.

#### Manual

- [x] 4.3 Autor potwierdził działanie i wygląd rzeczywistej aplikacji, w tym restart oraz ochronę wpisów; wynik zapisano w `verification.md`.
