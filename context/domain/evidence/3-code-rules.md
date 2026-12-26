# Dowody: reguły egzekwowane w kodzie

00f5eb7. Core, Razor i SQLite; przeszukanie warunków, ograniczeń, odczytów, transakcji i wywołań w src; testy nie są ścieżkami produkcyjnymi. Bez nieaktywnych platform, skryptów i uruchamiania. W tabeli pierwsza kolumna i ocena siły to wnioski; lokalizacje i cytaty to dowody. „Dane” = hard (data), „aplikacja” = hard (app), „miękka” = soft, „UI” = client-only.

## Chronione reguły

| Reguła (wniosek) | Warstwa i dowód | Ścieżki | Siła | Reakcja |
|---|---|---|---|---|
| Nie można wybrać przyszłości ani przenieść wpisu przy edycji | Razor src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:148 `max="@DateText(Today)"`, `disabled="@(_editing is not null)"` | formularz | aplikacja, także niżej | blokada kontrolki |
| Dzień nie późniejszy niż dziś | Core src/TimesheetAssistant.Core/Features/Workdays/WorkEntryValidator.cs:16 `date > today`; src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:141,167,205,232,243 `date > localToday()` lub walidator | odczyt dnia, dodanie, edycja, usunięcie, obie zmiany nieobecności | aplikacja dla tych operacji | błąd nazwany |
| Wpis należy do wskazanej daty | Core src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:148 `entry.Id == requiredEntryId.Value`; SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:847,880 `entry_id = $id AND work_date = $date` | odczyt, edycja, usunięcie | aplikacja | brak wpisu, błąd nazwany |
| Jira ID i tytuł obowiązkowe, czas wpisu i szablonu 1–1440 min | Core src/TimesheetAssistant.Core/Features/Workdays/WorkEntryValidator.cs:21,26,31; src/TimesheetAssistant.Core/Features/EntryTemplates/EntryTemplateService.cs:19,24,29,34; src/TimesheetAssistant.Core/Features/Workdays/JiraWorkItemService.cs:24,29; src/TimesheetAssistant.Core/Features/Workdays/DurationParser.cs:37,44 `total is < 1 or > 1440` | tworzenie i edycja; katalog bez czasu; szablon także z nazwą | aplikacja | błędy pól |
| Te same granice czasu i niepuste pola po SQLite trim | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:148,149,151,171,173,174,176,189,190 `duration_minutes BETWEEN 1 AND 1440` | wszystkie zapisy, także generowany wpis | dane | błąd ogólny |
| Nazwa szablonu unikatowa po normalizacji | Core src/TimesheetAssistant.Core/Features/EntryTemplates/EntryTemplate.cs:20 `name.Trim().ToUpperInvariant()`; src/TimesheetAssistant.Core/Features/EntryTemplates/EntryTemplateService.cs:53,58,72; adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:326,348,353,380,386 `EntryTemplateDuplicateNameException` | dodanie, edycja z wyłączeniem własnego ID | aplikacja | błąd nazwany |
| Unikatowy jest zapisany klucz | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:172 `COLLATE BINARY UNIQUE` | oba zapisy szablonu | dane | błąd ogólny |
| Jira ID unikatowe bez rozróżnienia wielkości liter | Core src/TimesheetAssistant.Core/Features/Workdays/JiraWorkItemService.cs:41,46 `StringComparison.OrdinalIgnoreCase` | tworzenie i edycja katalogu | aplikacja | błąd nazwany |
| Baza porównuje inaczej niż Core | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:189 `COLLATE NOCASE UNIQUE` | katalog, nie wpisy | dane dla NOCASE | błąd ogólny |
| Jeden wybór nieobecności | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:193 `CHECK(id = 1)` | ustawienie lub wyczyszczenie | dane | błąd ogólny |
| Wybrany element musi istnieć i nie wolno go usunąć | Core src/TimesheetAssistant.Core/Features/Workdays/JiraWorkItemService.cs:69; adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:448 `AND NOT EXISTS`, src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:465,468,476 `ON CONFLICT(id) DO UPDATE` | usunięcie i wybór | aplikacja | odmowa, false lub błąd nazwany |
| Nieobecność wyklucza zwykłe zmiany wpisów | Core src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:174,210 `WorkdayType.OutOfOffice` | zapis i usunięcie | aplikacja | błąd nazwany |
| Ponowna kontrola w transakcji | adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:249,255,809,841,877 `EnsureOrdinaryDay(connection, transaction, date)` | dodanie, edycja, usunięcie | aplikacja | WorkdayFailure.OutOfOffice |
| Zmiana typu wymaga aktualnego stanu, włączenie też bieżącego ID i istniejącego zadania | adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:563,573,586,635,640 `!SameSnapshot(current, expected)` | włączenie i wyłączenie; wyłączyć można tylko nieobecność | aplikacja | StateChanged, NoWorkItemSelected, WorkItemChanged |
| Podsumowanie tylko dla 432 minut | Razor src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:83,435,455 `snapshot.Totals.TotalMinutes != WorkdayTotals.TargetMinutes` | otwarcie i ponowny odczyt | aplikacja | blokada widoku |
| Jeden niepusty dzień, dokładnie 432 min; nieobecność ma jeden wpis | Core src/TimesheetAssistant.Core/Features/Workdays/WorkdayTotals.cs:5 `TargetMinutes = 432`; src/TimesheetAssistant.Core/Features/Workdays/WorkdaySummary.cs:23,30,37,71,72 `day.Entries.Count != 1` | oba podsumowania | aplikacja | ArgumentException |
| MyWork dodaje 48 min najdłuższemu, remis rozstrzyga kolejność utworzenia; brak MyWork dla nieobecności | Core src/TimesheetAssistant.Core/Features/Workdays/WorkdaySummary.cs:15,43,44,55,81 `.ThenBy(entry => entry.CreationOrder)` | projekcja bez zapisu | aplikacja | wyliczenie, nie korekta danych |
| Potwierdzić można tylko 432 min, MyWork niedostępne przy nieobecności | adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:487,500,506,512 `if (confirmed)`, `isOutOfOffice && system == TransferSystem.MyWork` | ustawienie; cofnięcie bez progu sumy | aplikacja | false, nieznany system: wyjątek |
| Jedna para flag na datę | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:81,155 `CHECK(jira IN (0, 1))` | migracja i nowa baza | dane | błąd ogólny |
| Historia pobiera dziś osobno, początkowo do trzech wcześniejszych dni z danymi | Core src/TimesheetAssistant.Core/Features/Workdays/WorkEntryHistoryService.cs:5,38,39,49 `InitialDayCount = 3`; adapter src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:716,717 `work_date < $before` | odczyt i dogranie po jednym dniu | aplikacja | filtrowanie |
| Zaległości to wcześniejsze dni pon.–pt. bez kompletu wymaganych potwierdzeń | Core src/TimesheetAssistant.Core/Features/Workdays/OutstandingDays.cs:17,24,26 `date < today`; src/TimesheetAssistant.Core/Features/Workdays/TransferStatus.cs:13 `Jira && MyWork is not false`; Razor src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:870,906 `!GetTransferState(date).IsSettled` | lista zaległości, nie zakaz pracy w weekend | UI dla filtra statusów | pominięcie rozliczonych |
| Początek śledzenia to wcześniejsza z dat: poprzedni poniedziałek tygodnia poprzedzającego bieżący lub pierwszy wpis; może się cofać | SQLite src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:154,219,235 `MIN(start_date, $date)`; Core src/TimesheetAssistant.Core/Features/Workdays/OutstandingDays.cs:17 `today.AddDays(-daysSinceMonday - 7)` | inicjalizacja i zmiany dnia | aplikacja | automatyczna aktualizacja |

## Reguły miękkie i tylko w UI

- Potwierdzenia usunięcia i zmiany typu: src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:160,166,714, src/TimesheetAssistant/Features/EntryTemplates/TemplatesPage.razor:95, src/TimesheetAssistant/Features/JiraWorkItems/JiraWorkItemsPage.razor:131 `WorkdayConfirmation`. Bezpośrednie wywołania np. src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:202 nie wymagają dialogu.
- Sugestia pomija weekendy i pełne dni, z powrotem do dziś (src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:105,107,120 `totalMinutes < WorkdayTotals.TargetMinutes`). To nie limit: zapis w src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:167,174 nie sprawdza sumy ani weekendu. Filtr zaległości nie ogranicza zwykłej historii (src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:717).
- Ograniczenie przyszłości nie jest globalne: src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:147 sprawdza kształt daty, src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:506,512,521 nie sprawdzają dziś dla statusu; bezpośrednie cofnięcie może utworzyć zerowe flagi. Nie ustalono drogi przez widok do przyszłego dnia.

## Zapisy działające przeciwnie do blokad

src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:598,606,611,618 zastępuje wpisy jednym o czasie docelowym, src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:648 usuwa wpis i oznaczenie, nie odtwarza poprzednich danych. Obie operacje omijają zwykły zakaz edycji celowo, z kontrolą stanu. src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:240 `DELETE FROM transfer_status WHERE work_date = $date;` automatycznie kasuje oba potwierdzenia po zmianie (src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:623,653,830,865,892), także po edycji bez porównania wartości.

## Obsługa niepowodzeń

src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:921 `The local database operation failed.` to ogólny błąd magazynu; rozpoznane konflikty stanu mają osobne wyniki (src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:565,575,588,637,642). Reset statusu jest automatyczny, nie jest błędem zapisu.

## Atomowość

- SQLite: wpis i aktualizacja początku śledzenia oraz reset potwierdzeń w jednej transakcji (src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:235,239,240; początek i commit src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:808,831; src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:840,868; src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:876,895). Również zastąpienie dnia src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:560,624 i wyłączenie nieobecności src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:632,654.
- Sprawdzenie i zapis szablonu src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:325,334 i src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:342,359; usunięcie zadania src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:445,451, wybór src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:459,479; kontrola i zapis flag src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:492,521,525. Usunięcie szablonu i zapis danych zadania to pojedyncze instrukcje src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:369,416,429. Wstępny odczyt katalogu Core nie jest częścią zapisu; pozostaje UNIQUE src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:189.
- Odświeżenie po zmianie nie jest częścią transakcji (src/TimesheetAssistant.Core/Features/Workdays/WorkdayService.cs:278 `result.IsSuccess`; src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:536,544). Błąd odczytu nie wycofa zatwierdzonego zapisu.

## Praca planowana i asynchroniczna

Nie znaleziono harmonogramu dla reguł. src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:836,840,844 wywołuje odczyty zaległości i statusów; src/TimesheetAssistant.Core/Features/Workdays/WorkEntryHistoryService.cs:36 `previous.LocalToday != today` sprawdza zmianę daty przy wywołaniu, nie samoczynnie o północy.

## Niewiadome

Nie ustalono, czy różne porównania Unicode w katalogu mają skutki w praktyce ani czy otwarty bezczynny widok odświeża się po północy. Nie dowiedziono zgodności zapisanej nazwy z kluczem poza aplikacją ani ograniczenia liczby wpisów nieobecności przez sam schemat.

Polecenia: Get-Content, git ls-files, git grep -nE, Select-String, Select-Object; rg --files niedostępne.
