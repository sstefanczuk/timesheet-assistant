# S-03: Puste dni w tabeli wpisów — plan implementacji

## Overview

Pokazać w istniejącej tabeli dni robocze wymagające rozliczenia, także gdy nie mają żadnych wpisów. Użytkownik może rozpocząć uzupełnianie takiego dnia w istniejącym formularzu.

## Current State Analysis

Tabela grupuje zapisane wpisy według dni i pokazuje zieloną ikonę przy sumie 7 h 12 min lub żółte ostrzeżenie dla innej sumy. Dzień bez wpisów nie pojawia się w tabeli. Baza SQLite przechowuje wpisy, ale nie przechowuje granicy śledzenia ani oznaczenia wcześniejszego rozliczenia.

## Desired End State

- Tabela domyślnie pokazuje nierozliczone dni robocze z ostatnich 7 dni kalendarzowych do wczoraj; starsze dni objęte śledzeniem można wczytywać porcjami. Dzisiejszy dzień pozostaje dniem w toku.
- Pusty dzień ma standardowy wiersz podsumowania i jeden wiersz informacyjny „No entries”. Dni z wpisami zachowują obecny układ i ikony sumy.
- Przy zaległym dniu ikona plusa otwiera istniejący formularz **Add entry** z wybraną datą; przycisk stoi bezpośrednio przed **Summaries**.
- Samo osiągnięcie 7 h 12 min nie oznacza przeniesienia do systemów ani nie usuwa dnia z zaległości.
- Tabela zachowuje dotychczasową kolejność od najnowszego dnia; starsze nierozliczone dni pozostają dostępne również po przesunięciu okna tygodniowego.

### Key Discoveries

- `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor` renderuje grupy wpisów i istniejący formularz.
- `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs` przechowuje wpisy i weryfikuje wersję bazy przed otwarciem.
- `src/TimesheetAssistant/UI-PLAYBOOK.md` określa zasady dostępności, motywów i stylów.

## What We're NOT Doing

- Migracja istniejącej bazy i zachowanie dotychczasowych danych: aplikacja nie jest jeszcze produkcyjna i można rozpocząć pracę z pustą bazą.
- Osobne statusy, potwierdzanie i cofanie przeniesienia do Jiry i MyWork — **S-04**.
- Oznaczanie pominiętych dni jako wcześniej rozliczone.
- Automatyczne rozpoznawanie świąt i urlopów.

## Implementation Approach

Dodać trwałą granicę śledzenia i logikę wyznaczania zaległych dni w Core. Połączyć jej wynik z istniejącą tabelą wpisów, bez osobnej listy. Nowa baza ma aktualny schemat; stara wersja bazy jest rozpoznawana i zgłaszana użytkownikowi z instrukcją rozpoczęcia od pustej bazy, bez automatycznego usuwania danych.

Przy pierwszym uruchomieniu granicą jest wcześniejsza z dat: poniedziałek poprzedniego tygodnia albo najstarszy istniejący wpis. Gdy w nowej bazie zostanie dodany starszy wpis, granica przesuwa się wstecz. Raz ustalona granica nie przesuwa się naprzód wraz z upływem czasu ani po usunięciu wpisów.

## Phase 1: Implementacja i weryfikacja

### Overview

Wprowadzić stan dni, obsługę tabeli i zweryfikować funkcję w rzeczywistej aplikacji.

### Changes Required

#### 1. Stan dni i reguły domenowe

**File**: `src/TimesheetAssistant.Core/Features/Workdays/`

**Intent**: Wyznaczać zaległe dni robocze niezależnie od tego, czy mają wpisy, i zachować je po przesunięciu kalendarza.

**Contract**: Granica śledzenia jest trwała i może przesuwać się wyłącznie wstecz; zakres obejmuje poniedziałek–piątek do wczoraj.

#### 2. Lokalna baza danych

**File**: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs` oraz istniejąca inicjalizacja magazynu.

**Intent**: Trwale przechowywać granicę śledzenia.

**Contract**: Nowy schemat zawiera stan śledzenia. Nieobsługiwana stara baza pozostaje nietknięta; komunikat wskazuje konieczność ręcznego rozpoczęcia od pustej bazy. Nie wdrażać migracji.

**Szczegóły implementacji:**

1. Zachować ścieżkę `DataDirectory.Resolve()` i blokadę katalogu. Gdy `timesheet.db` nie istnieje, `StorageInitialization.InitializeNewDatabase` tworzy nową bazę w unikalnym pliku tymczasowym; `SqliteWorkEntryStore.Initialize(isNew: true)` tworzy w jednej transakcji tabelę wpisów i trwałą granicę śledzenia oraz ustawia `PRAGMA user_version = 2`. Dopiero po zatwierdzeniu transakcji i zamknięciu połączeń plik jest przenoszony na `timesheet.db` bez nadpisywania istniejącego pliku.
2. Przechowywać jedną granicę jako datę ISO `yyyy-MM-dd`. Przy pierwszym odczycie stanu nowej bazy ustalić i zapisać granicę zgodnie z sekcją Implementation Approach; późniejszy starszy wpis przesuwa ją wstecz w tej samej transakcji co zapis wpisu. Nie wyliczać granicy ponownie na podstawie samego aktualnego tygodnia po restarcie.
3. Przy istniejącej bazie zachować odczyt tylko do inspekcji przed jakimkolwiek zapisem, kontrolę integralności i sprawdzenie oczekiwanego schematu. Akceptować wersję 2; wersji 1 nie migrować ani nie usuwać. Dla wersji 1 `StorageGate` pokazuje angielski komunikat, że baza pochodzi z poprzedniej wersji, dane nie zostały zmienione i aby rozpocząć od zera należy zamknąć aplikację oraz przenieść lub usunąć `timesheet.db` z katalogu danych, a następnie uruchomić ją ponownie. Dla innych nieobsługiwanych wersji i uszkodzeń zachować odmowę bez modyfikacji danych.
4. W transakcji udanego dodania, edycji lub usunięcia wpisu przesunąć granicę wstecz, jeśli wpis jest starszy. Przy nieudanej walidacji, braku pasującego wpisu lub błędzie zapisu granica pozostaje bez zmian.
5. Zaktualizować scenariusze desktopowe zależne od starej bazy: zamiast oczekiwać migracji i odczytu danych v1 sprawdzić odmowę, zachowanie pliku v1 i utworzenie pustej bazy v2 po ręcznym przeniesieniu starego pliku. Zachować inne scenariusze trwałości, izolacji i awarii magazynu.

#### 3. Tabela i formularz

**File**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor` i powiązane style.

**Intent**: Umożliwić uzupełnianie zaległości bez opuszczania obecnego przepływu.

**Contract**: Puste dni mają nagłówek dnia oraz wiersz „No entries”; akcja dodania wpisu ustawia jego datę w istniejącym formularzu. Zachować istniejące grupowanie wpisów, obsługę klawiatury, motywy i komunikaty błędów.

### Success Criteria

#### Automated Verification

- Testy jednostkowe obejmują dni robocze, weekend, poniedziałkową zmianę tygodnia, utrzymanie starszych zaległości oraz brak dzisiejszego dnia na liście zaległości. Test desktopowy sprawdza cofnięcie trwałej granicy po dodaniu starszego wpisu i restart.
- Testy sprawdzają, że pełny dzień pozostaje widoczny jako zaległy.
- `dotnet build TimesheetAssistant.sln` i testy projektu `src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` przechodzą.
- Po publikacji testy rzeczywistej aplikacji z projektu `src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj` przechodzą na odizolowanych danych. Obejmują pusty dzień, dodanie wpisu, restart, starsze zaległości, odmowę otwarcia starej bazy bez jej usunięcia oraz utworzenie pustej bazy v2 po ręcznym przeniesieniu starej.

#### Manual Verification

- Autor sprawdza w opublikowanej aplikacji czytelność pustego dnia, otwieranie formularza z właściwą datą oraz tabelę w obu motywach i przy użyciu klawiatury.
- Wyniki testów i decyzja autora o odbiorze zostają zapisane przy zmianie; lokalny sukces nie jest traktowany jako ukończenie F-01.

## Testing Strategy

Testy jednostkowe korzystają z kontrolowanej daty i fikcyjnego magazynu. Testy desktopowe korzystają z własnej bazy i obejmują ponowne uruchomienie. Autor sprawdza pusty dzień i dodawanie wpisu oraz weryfikuje oba motywy i nawigację klawiaturą.

## Performance Considerations

Widok musi zachować możliwość przejrzenia starszych zaległości nawet wtedy, gdy obejmują wiele tygodni; obsługa historii wpisów nie może ich usuwać. Początkowo wczytuje ostatnie 7 dni kalendarzowych, a starsze zakresy wczytuje na żądanie, po 7 dni.

## Migration Notes

Starej bazy nie należy nadpisywać ani kasować automatycznie. Przed lokalnym testem nowego schematu należy użyć nowego katalogu danych; istniejące dane można usunąć ręcznie, zgodnie z decyzją o rozpoczęciu od zera.

## References

- `context/foundation/roadmap.md` — S-03 i S-04.
- `context/foundation/prd.md` — FR-001, FR-002, FR-009 i FR-010.
- `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor` — obecna tabela i formularz.
- `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs` — obecny schemat i operacje na wpisach.
- `src/TimesheetAssistant/UI-PLAYBOOK.md` — zasady interfejsu.

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles.

### Phase 1: Implementacja i weryfikacja

#### Automated

- [x] 1.1 Testy jednostkowe obejmują dni robocze, weekend, poniedziałkową zmianę tygodnia, utrzymanie starszych zaległości oraz brak dzisiejszego dnia na liście zaległości. Test desktopowy sprawdza cofnięcie trwałej granicy po dodaniu starszego wpisu i restart. — c6921a7
- [x] 1.2 Testy sprawdzają, że pełny dzień pozostaje widoczny jako zaległy. — c6921a7
- [x] 1.3 `dotnet build TimesheetAssistant.sln` i testy projektu `src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` przechodzą. — c6921a7
- [x] 1.4 Po publikacji testy rzeczywistej aplikacji z projektu `src/TimesheetAssistant.UiTests/TimesheetAssistant.UiTests.csproj` przechodzą na odizolowanych danych. Obejmują pusty dzień, dodanie wpisu, restart, starsze zaległości, odmowę otwarcia starej bazy bez jej usunięcia oraz utworzenie pustej bazy v2 po ręcznym przeniesieniu starej. — c6921a7

#### Manual

- [x] 1.5 Autor sprawdza w opublikowanej aplikacji czytelność pustego dnia, otwieranie formularza z właściwą datą oraz tabelę w obu motywach i przy użyciu klawiatury. — c6921a7
- [x] 1.6 Wyniki testów i decyzja autora o odbiorze zostają zapisane przy zmianie; lokalny sukces nie jest traktowany jako ukończenie F-01. — c6921a7
