# Dowody: język kodu

Zakres: 00f5eb7, śledzone pliki Features w src, C# Core, SQL i Razor aplikacji Windows; testy tylko według nazw plików. Szukano deklaracji, DDL/DML, tras, etykiet i odwołań do stanów. Pominięto skrypty, nieaktywne platformy, dokumentację i komentarze. Cytaty poniżej to fragmenty wierszy. Skróty ścieżek: C = src/TimesheetAssistant.Core/Features/Workdays, A = src/TimesheetAssistant/Features/Workdays, T = src/TimesheetAssistant.Core/Features/EntryTemplates, S = A/SqliteWorkEntryStore.cs, P = A/WorkdayPage.razor, J = src/TimesheetAssistant/Features/JiraWorkItems/JiraWorkItemsPage.razor, E = src/TimesheetAssistant/Features/EntryTemplates/TemplatesPage.razor. „—” oznacza brak odrębnej nazwy w próbie.

## Pojęcia i nazwy w warstwach — dowody

| Pojęcie | SQLite | Typ | Operacje | Wejście | UI | Etykieta (ang.) |
|---|---|---|---|---|---|---|
| Wpis pracy | work_entries S:144, entry_id S:146, work_date S:147 | WorkEntry C/WorkEntry.cs:3, WorkEntryInput :6, WorkEntryValues :8 | AddAsync C/WorkdayService.cs:158, UpdateAsync :161, DeleteAsync :202 | / P:1 | EntryDraft A/EntryDraft.cs:6 | Add entry / Edit entry P:117, Duplicate entry P:100 |
| Czas | duration_minutes S:151 | DurationMinutes C/WorkEntry.cs:8 | TryParse C/DurationParser.cs:11, Format :54 | / P:1 | _form.Duration P:152 | Duration P:152 |
| Dzień | workdays S:196, day_type S:198 | WorkdaySnapshot C/WorkdayService.cs:38, WorkdayType C/WorkEntry.cs:10 | LoadAsync C/WorkdayService.cs:132, SuggestNextIncompleteWeekdayAsync :58 | / P:1 | WorkdayPage P:1 | Work date P:148, Out of Office P:79 |
| Historia | ReadHistoryAsync S:686, ReadHistoryRangeAsync S:694 | WorkEntryHistoryPage C/WorkEntryHistoryPage.cs:3, WorkEntryHistorySnapshot :17 | LoadAsync C/WorkEntryHistoryService.cs:15, LoadOlderAsync :18, RefreshAsync :21 | / P:1 | LoadOlderAsync P:108 | Load more... P:108 |
| Dni nierozliczone | outstanding_tracking, start_date S:154 | OutstandingDaysState C/OutstandingDays.cs:3 | InitialStart C/OutstandingDays.cs:13, Find :20 | / P:1 | ReadOutstandingRangeAsync P:894 | Outstanding days could not be refreshed. P:858 |
| Bilans i podsumowania | — | WorkdayTotals C/WorkdayTotals.cs:3, JiraSummaryRow C/WorkdaySummary.cs:3, MyWorkSummaryRow :5, WorkdaySummary :7 | Calculate C/WorkdayTotals.cs:11, Create C/WorkdaySummary.cs:17 i :62 | / P:1 | SummaryTab.Jira P:183, SummaryTab.MyWork P:186 | Workday summaries P:175 |
| Potwierdzenie przeniesienia | transfer_status, jira, mywork S:155 | TransferSystem C/TransferStatus.cs:3, TransferStatus :9 | ReadTransfersAsync S:259, SetTransferAsync S:484 | / P:1 | _jiraConfirmed P:245, _myWorkConfirmed P:256 | Confirm Jira transfer P:245, Confirm MyWork transfer P:256 |
| Szablon wpisu | entry_templates S:169, template_id S:170, name_key S:172 | EntryTemplate T/EntryTemplate.cs:3, EntryTemplateInput :9, EntryTemplateValues :12 | ReadAsync T/EntryTemplateService.cs:7, SaveAsync :10, DeleteAsync :92, ApplyTemplate A/EntryDraft.cs:14 | /templates E:1 | TemplatesPage E:1 | Saved templates E:61, Use template P:140 |
| Pozycja Jira | jira_work_items S:187, work_item_id S:188, jira_id S:189 | JiraWorkItem C/WorkEntry.cs:16, JiraWorkItemInput :18 | ReadAsync C/JiraWorkItemService.cs:5, SaveAsync :17, DeleteAsync :67 | /jira-work-items J:1 | JiraWorkItemsPage J:1 | Work Items J:48 |
| Wybór dla nieobecności | out_of_office_selection S:192, work_item_id S:194 | Guid? S:401 | ReadSelectedAsync C/JiraWorkItemService.cs:8, SelectAsync :79, SelectOutOfOfficeWorkItemAsync S:456 | /jira-work-items J:1 | out-of-office-item J:21 | Out of Office Work Item J:12, Selected Work Item J:21 |

## Jedno pojęcie, wiele nazw

- Dowód: „Item title” P:150 i E:35, „Title” J:64; „description” S:150, „Work description (optional)” P:151. Wniosek: nazwy formularza zależą od ekranu, nie dowodzą wspólnej tożsamości rekordów.
- „TargetMinutes = 432” C/WorkdayTotals.cs:5 i „exactly 7h 12m” P:82 wyrażają ten sam cel.

## Jedna nazwa, wiele pojęć

- „Work Items” J:48 to katalog Jira, lecz komunikat „existing work item(s)” P:714 liczy „day.Entries.Count”. Wniosek: tekst potwierdzenia nazywa wpisy dnia tak samo jak pozycje katalogu.
- „Duplicate entry” P:100 to akcja; „JiraWorkItemFailure.Duplicate” C/JiraWorkItemService.cs:48 to błąd.

## Pojęcia niejawne — wnioski

- Wybór do nieobecności to pojedyncze powiązanie (S:193 „CHECK(id = 1)”, S:194 „REFERENCES jira_work_items”), a nie oddzielna odmiana JiraWorkItem. „jira_id” wpisu S:148 i szablonu S:173 to tekst, nie ten klucz obcy.
- Nierozliczenie wynika z filtrowania „!GetTransferState(date).IsSettled” P:906, nie z kolumny outstanding_tracking (S:154). Nie jest synonimem niedoboru minut („RemainingMinutes” C/WorkdayTotals.cs:7).

## Stany i przejścia — dowody

- WorkdayType: Ordinary C/WorkEntry.cs:12, OutOfOffice :13. MarkOutOfOfficeAsync C/WorkdayService.cs:229 → „INSERT INTO workdays” S:618; ReturnToOrdinaryAsync :240 → „DELETE FROM workdays” S:648. S:198 dopuszcza wyłącznie „OutOfOffice”; zwykłość jest niejawna.
- TransferSystem: Jira C/TransferStatus.cs:5 i MyWork :6. „Pending” :11, „IsSettled => Jira && MyWork is not false” :13. Potwierdzenie i cofnięcie P:245, P:256 → „UPDATE transfer_status” S:521; reset „DELETE FROM transfer_status” S:240. „bool? MyWork” C/TransferStatus.cs:9 dopuszcza brak zastosowania (P:219), mimo „mywork INTEGER NOT NULL” S:155.
- „StateChanged”, „WorkItemChanged”, „NoWorkItemSelected” C/WorkEntry.cs:40–42 to przyczyny odmowy zmiany, nie typy dnia.

## Gdzie mieści się logika

- Wpis: Core „Validate” C/WorkEntryValidator.cs:10 i SQLite „BETWEEN 1 AND 1440” S:151. Duplikowanie uruchamia Razor „OpenDuplicateAsync” P:392.
- Bilans: Core „RemainingMinutes” C/WorkdayTotals.cs:7, „ExcessMinutes” :9; podsumowanie „MyWorkAdjustmentMinutes = 48” C/WorkdaySummary.cs:15, kontrola celu :37 i P:82.
- Szablon: Core „Normalize” T/EntryTemplate.cs:20 oraz „name_key TEXT NOT NULL COLLATE BINARY UNIQUE” S:172. Katalog Jira: „COLLATE NOCASE UNIQUE” S:189.
- Historia i zaległości: usługa Core C/WorkEntryHistoryService.cs:3 oraz łączenie dat i potwierdzeń w Razor P:905–906.

## Niewiadome

Nazwy i przyciski potwierdzania nie dowodzą faktycznej wysyłki do zewnętrznych systemów. Nie ustalono uzasadnienia wartości 432 i 48 ani tego, czy osobny komponent WorkEntryHistory (A/WorkEntryHistory.razor:4 „Earlier days”) jest montowany. Ustawienia wyglądu poza słownikiem biznesowym (src/TimesheetAssistant/Features/Settings/SettingsPage.razor:9 „Appearance”).

Polecenia: Get-Content (instrukcja i inwentarz), rg (niedostępne), git ls-files, git grep -n -E, ForEach-Object (skracanie ścieżek).
