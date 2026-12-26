# S-04: Potwierdzanie przeniesienia dnia — plan implementacji

## Overview

Użytkownik potwierdza ręczne przeniesienie pełnego dnia osobno dla Jiry i MyWork, może cofnąć potwierdzenie, a zmiana wpisów unieważnia obie decyzje. Rozliczony dzień przestaje być zaległy, lecz pozostaje w historii wraz z możliwością cofnięcia potwierdzenia.

## Current State Analysis

`OutstandingDays.Find` wylicza dni robocze przed dzisiaj na podstawie granicy śledzenia, bez stanu rozliczenia (`src/TimesheetAssistant.Core/Features/Workdays/OutstandingDays.cs`). `WorkdayPage.razor` łączy je z historią i udostępnia okno podsumowania wyłącznie dla sumy 7 h 12 min. `SqliteWorkEntryStore.Initialize` sprawdza istniejącą bazę w trybie odczytu i obsługuje schemat 2, bez migracji ze schematu 1; transakcje operacji wpisów stanowią miejsce atomowego resetu (`src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs`).

## Desired End State

Dla kompletnego zwykłego dnia każde potwierdzenie ma niezależny trwały stan. Po obu potwierdzeniach dzień nie ma znacznika zaległości; w historii pozostaje osiągalny i cofnięcie dowolnego przywraca zaległość dla wcześniejszego dnia roboczego. Dzisiejszy dzień pozostaje dniem w toku. Dodanie, edycja lub usunięcie wpisu resetuje oba stany w tej samej transakcji; operacja nieudana lub dotycząca nieistniejącego wpisu nie zmienia potwierdzeń. Istniejące wpisy i granica zaległości przetrwają migrację i restart.

### Key Discoveries

- FR-009 i FR-010 wymagają niezależnych potwierdzeń, cofania i resetu całego dnia (`context/foundation/prd.md`).
- Schemat 2 i operacje na wpisach: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:26` i `:234`.
- Podsumowanie ponownie odczytuje dzień przed otwarciem: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:294`.
- Użytkownik 2026-12-05 wykluczył oznaczanie pustego dnia jako rozliczonego i objął resetem także dodanie wpisu.

## What We're NOT Doing

- Oznaczanie dawniej rozliczonych dni bez wpisów; to wymaganie usunięto z produktu.
- Święta, urlopy i stan MyWork „nie dotyczy” — S-05; kontrakt S-04 nie może uniemożliwiać późniejszego rozszerzenia.
- Integracje z systemami, automatyczny transfer, migracja bazy wersji 1 i wznowienie F-01.
- Pełny zestaw desktopowych UI testów bez osobnej prośby użytkownika.

## Implementation Approach

Najpierw przygotować nietrwały podgląd UI i zebrać ocenę autora. Następnie rozdzielić czyste reguły dnia od SQLite, rozszerzyć schemat o stan według daty i migrować istniejący schemat 2 transakcyjnie. Dla wcześniejszych danych przyjąć brak potwierdzeń. Odczyty stanów dla zakresu wykorzystać w istniejącym stronicowaniu; historia wpisów nie jest filtrowana według potwierdzeń. Elementy interfejsu umieścić w obecnych zakładkach podsumowań i stosować UI Playbook. Wpisy do systemów zewnętrznych są nadal wykonywane ręcznie.

## Critical Implementation Details

Migracja musi najpierw sprawdzić istniejącą bazę i zakończyć zmianę schematu oraz numeru wersji w jednej transakcji; awaria pozostawia pierwotne dane w stanie umożliwiającym ponowienie. Operacje potwierdzenia muszą sprawdzić kompletność aktualnych wpisów w tej samej transakcji co zapis stanu, aby nie potwierdzić nieaktualnego podsumowania; cofnięcie nie zależy od kompletności. Zapis i odczyt stanu nie mogą sygnalizować sukcesu po błędzie trwałego zapisu.

## Phase 1: Podgląd interfejsu i flow

### Overview

Przygotować interaktywny, wyraźnie oznaczony podgląd na istniejącym widoku podsumowania do oceny przez autora przed implementacją mechaniki.

### Changes Required:

#### 1. Podgląd potwierdzeń

**File**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor` i feature-local CSS

**Intent**: Umożliwić obejrzenie i przećwiczenie osobnych akcji potwierdzenia i cofnięcia w obu zakładkach bez rzeczywistego zapisu.

**Contract**: Stan przykładowy jest lokalny w pamięci, jest przypisany do dnia i resetuje się po zamknięciu aplikacji i nie zmienia wpisów, bazy ani zaległości. Widoczne angielskie oznaczenie informuje, że to podgląd i zmiany nie są zapisywane. Kontrolki używają UI Playbook, są dostępne klawiaturą i działają w obu motywach. Ocena autora zamyka fazę; przed fazą 2 zebrać i zastosować jego uwagi.

### Success Criteria:

#### Automated Verification:

- Rozwiązanie kompiluje się w konfiguracji Release, a testy jednostkowe przechodzą przed publikacją.
- Opublikowany EXE przechodzi istniejący desktop smoke na odizolowanych danych, z co najmniej jednym wykonanym testem.

#### Manual Verification:

- Autor ocenia podgląd obu zakładek i akcji, stany, klawiaturę oraz oba motywy w rzeczywistej aplikacji; uwagi są zapisane przed implementacją mechaniki.

## Phase 2: Mechanika i trwały zapis

### Overview

Dodać reguły, migrację i trwały zapis oraz podłączyć zatwierdzony interfejs do rzeczywistych danych.

### Changes Required:

#### 1. Reguły i kontrakty

**File**: `src/TimesheetAssistant.Core/Features/Workdays/OutstandingDays.cs` i feature-local Core contracts

**Intent**: Ująć status obu systemów, kompletność dnia i kryterium zaległości w czystych regułach możliwych do sprawdzenia jednostkowo.

**Contract**: Domyślnie oba systemy są niepotwierdzone; potwierdzanie wymaga dokładnie 432 minut, cofanie jest niezależne, a wcześniejszy dzień roboczy jest zaległy do obu potwierdzeń. Dzisiaj nie jest zaległością. Odczyt zakresu zwraca stany także dla dni bez zapisanego rekordu.

#### 2. SQLite i mutacje

**File**: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs`, `StorageInitialization.cs` oraz `src/TimesheetAssistant/MauiProgram.cs`

**Intent**: Zachować stany po restarcie i migrować istniejącą bazę bez usuwania danych.

**Contract**: Nowy schemat wersji 3; migracja 2 → 3 zachowuje identyfikatory, kolejność i treść wpisów oraz granicę zaległości. Istniejące dni są niepotwierdzone. Potwierdzenie i reset zapisywane transakcyjnie; nieudana, anulowana przed mutacją lub bezskuteczna operacja nie resetuje stanu. Wersja 1 i nieznane przyszłe schematy nadal są bezpiecznie odrzucane. Zmiana daty przez dodanie kopii resetuje dzień docelowy, a źródło pozostaje bez zmian.

#### 3. Czyste testy domenowe

**File**: `src/TimesheetAssistant.UnitTests/Features/Workdays/`

**Intent**: Sprawdzić reguły bez SQLite i desktopu.

**Contract**: Scenariusze obu kolejek potwierdzeń, cofnięcia, niepełnej/nadmiarowej sumy, dzisiejszego dnia, weekendu, zakresu i resetu każdą udaną mutacją; zgodność z konwencjami Shouldly i AAA.

#### 2. Odczyt zakresu i historia

**File**: `src/TimesheetAssistant.Core/Features/Workdays/WorkEntryHistoryService.cs` oraz store contracts i `WorkdayPage.razor`

**Intent**: Połączyć stan rozliczeń z wyliczaniem zaległości, nie filtrując zapisanej historii.

**Contract**: Paginowane wcześniejsze zakresy wykluczają rozliczone dni ze zbioru zaległych, ale pozostawiają dni z wpisami w historii; cofnięcie przywraca oznaczenie zaległości dla dnia roboczego przed dzisiaj. Niepowodzenie odczytu zachowuje ostatni spójny widok i oferuje ponowienie.

### Success Criteria:

#### Automated Verification:

- Reguły potwierdzeń i zaległości przechodzą w `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj`.
- Rozwiązanie kompiluje się poleceniem `dotnet build TimesheetAssistant.sln`.

## Phase 3: Testy desktopowe, restart i odbiór

### Overview

Wykazać trwałość, zachowanie danych i widoczne skutki potwierdzeń na rzeczywistej opublikowanej aplikacji.

### Changes Required:

#### 1. Scenariusze desktopowe

**File**: `src/TimesheetAssistant.UiTests/Features/Workdays/` oraz `src/TimesheetAssistant.UiTests/README.md`

**Intent**: Zweryfikować scenariusze użytkownika oraz migrację i awarie na odizolowanych danych.

**Contract**: Pokryć niezależne potwierdzenia w obu kolejnościach, zniknięcie z zaległości i cofnięcie z historii, restart po częściowym i pełnym potwierdzeniu, reset przez dodanie/edycję/usunięcie, nieudany zapis i ponowienie, brak resetu przy braku rekordu, dzień dzisiejszy i stronicowanie. Scenariusz aktualizacji tworzy bazę wersji 2 z wpisami i granicą, uruchamia nowy EXE i porównuje dane po migracji; awaria migracji i ponowienie nie mogą utracić danych. Użyć istniejącego harnessu oraz testowych danych; nie tworzyć projektu IntegrationTests.

#### 2. Dowody

**File**: `context/changes/confirm-day-transfers/verification.md`

**Intent**: Utrwalić źródło pakietu i wyniki lokalnego odbioru.

**Contract**: Zapisać wersję i ścieżkę EXE, commit oraz stan drzewa, komendy, liczby wykonanych testów, TRX, wyniki awarii/migracji, sprzątanie oraz potwierdzenie autora. Osobno wskazać zablokowane kontrole i odłożone F-01.

### Success Criteria:

#### Automated Verification:

- Testy jednostkowe przechodzą przed pakowaniem, a Release EXE zostaje opublikowany zgodnie z `src/TimesheetAssistant.UiTests/README.md`.
- Docelowe testy S-04 migracji, potwierdzeń, resetów, historii i awarii przechodzą na opublikowanym EXE, z co najmniej jednym wykonanym testem i zapisanym TRX.
- Desktop smoke `dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj -c Release --filter "Category=Smoke" --logger trx` przechodzi na tym EXE, z co najmniej jednym wykonanym testem.

#### Manual Verification:

- Autor potwierdza rzeczywisty przepływ potwierdzenia, cofnięcia, korekty i restartu oraz zapisany wynik kontroli interfejsu z fazy 1.

## Testing Strategy

### Unit Tests

Czysta logika stanów, warunków zaległości i resetu; fakes bez SQLite lub MAUI. Uwzględnić brak wpisu i operację nieudaną.

### Desktop Tests

Izolowane dane, prawdziwy EXE, migracja wersji 2, restart, awaria transakcji i odczytu, testy historii i granicy. Selektywne testy S-04 oraz smoke; pełny zestaw wyłącznie na życzenie.

### Manual Testing Steps

1. Potwierdzić jeden system i sprawdzić zaległość; potwierdzić drugi i znaleźć dzień w historii.
2. Uruchomić ponownie, cofnąć potwierdzenie i sprawdzić powrót zaległości; zmienić wpis i sprawdzić oba resety.
3. Sprawdzić klawiaturę, oba motywy, błędy i czytelność w wąskim oknie.

## Performance Considerations

Pobierać stany według wyświetlanego zakresu, unikając odczytu całej nieograniczonej historii i zapytań dla każdego dnia oddzielnie. Zachować obecne stronicowanie.

## Migration Notes

Wersja 2 przechodzi do 3 atomowo po kontroli integralności i schematu, bez przepisywania zawartości wpisów. Kopia zapasowa testowej bazy i test przerwanej migracji potwierdzają odzyskanie lub ponowienie. Starszy EXE nie obsługuje nowego schematu: wycofanie wymaga kopii bazy sprzed migracji i nie może po cichu odrzucić późniejszych zmian.

## References

- `context/changes/confirm-day-transfers/research.md`
- `context/foundation/prd.md` — FR-005, FR-007, FR-009, FR-010
- `context/foundation/roadmap.md` — S-04, S-05 i F-01
- `src/TimesheetAssistant.UiTests/README.md` i `src/TimesheetAssistant/UI-PLAYBOOK.md`

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles.

### Phase 1: Podgląd interfejsu i flow

#### Automated

- [x] 1.1 Rozwiązanie kompiluje się w konfiguracji Release, a testy jednostkowe przechodzą przed publikacją. — 48a2ac8
- [x] 1.2 Opublikowany EXE przechodzi istniejący desktop smoke na odizolowanych danych, z co najmniej jednym wykonanym testem. — 48a2ac8

#### Manual

- [x] 1.3 Autor ocenia podgląd obu zakładek i akcji, stany, klawiaturę oraz oba motywy w rzeczywistej aplikacji; uwagi są zapisane przed implementacją mechaniki. — 48a2ac8

### Phase 2: Mechanika i trwały zapis

#### Automated

- [x] 2.1 Reguły potwierdzeń i zaległości przechodzą w `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj`. — 48a2ac8
- [x] 2.2 Rozwiązanie kompiluje się poleceniem `dotnet build TimesheetAssistant.sln`. — 48a2ac8

### Phase 3: Testy desktopowe, restart i odbiór

#### Automated

- [x] 3.1 Testy jednostkowe przechodzą przed pakowaniem, a Release EXE zostaje opublikowany zgodnie z `src/TimesheetAssistant.UiTests/README.md`. — 48a2ac8
- [x] 3.2 Docelowe testy S-04 migracji, potwierdzeń, resetów, historii i awarii przechodzą na opublikowanym EXE, z co najmniej jednym wykonanym testem i zapisanym TRX. — 48a2ac8
- [x] 3.3 Desktop smoke `dotnet test src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj -c Release --filter "Category=Smoke" --logger trx` przechodzi na tym EXE, z co najmniej jednym wykonanym testem. — 48a2ac8

#### Manual

- [x] 3.4 Autor potwierdza rzeczywisty przepływ potwierdzenia, cofnięcia, korekty i restartu oraz zapisany wynik kontroli interfejsu z fazy 1. — 48a2ac8
