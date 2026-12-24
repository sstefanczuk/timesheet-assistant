---
title: "Timesheet Assistant — mapa domeny"
created: 2026-12-20
type: domain-distillation
head: "00f5eb7"
dirty: false
---

# Od zapisu pracy do rozliczenia

**432 minuty otwierają podsumowanie, ale nie zamykają dnia.** Dopiero deklaracja autora o ręcznym przeniesieniu do wymaganych systemów usuwa zaległość. Zmiana nawet samego opisu unieważnia wcześniejsze deklaracje. Dlatego granicą spójności jest data, nie ticket ani pojedynczy wpis.

## 0. Odkrycie

Pierwszy przebieg; dirty opisuje stan przed utworzeniem raportu. Cel: „potwierdza ich ręczne przeniesienie” D:32, przez tydzień codziennego użycia. Źródło problemu: context/foundation/idea-notes.md:4, README.md:5. Analiza statyczna, nie dowód użycia ani wykonania testów. [Inwentarz](evidence/0-sources.md), [dokumenty](evidence/0-documents.md), niezależne odczyty [wymagań](evidence/1-docs-language.md), [kodu](evidence/2-code-language.md) i [reguł](evidence/3-code-rules.md).

Windows .NET 10 (src/TimesheetAssistant/TimesheetAssistant.csproj:4), MAUI Blazor Hybrid i WebView2 (context/foundation/tech-stack.md:32). Razor P:536 wywołuje port TransferStatus.cs:16 bez osobnego API HTTP; inne operacje przechodzą przez serwis WorkdayService.cs:158. Core liczy, SQLite S:8 przechowuje i chroni zmiany. scripts/webview2-probe/driver/Program.cs:6 otwiera lokalny nasłuch diagnostyczny, nie API biznesowe.

Ścieżki względem korzenia. D = context/foundation/prd.md; H = context/archive/2026-12-05-settle-holiday-and-leave/plan.md; pliki bez katalogu w src/TimesheetAssistant.Core/Features/Workdays/; A = src/TimesheetAssistant/Features/Workdays; P = A/WorkdayPage.razor; S = A/SqliteWorkEntryStore.cs.

## 1. Język wspólny

Definicje są syntezą; w cudzysłowie fragmenty źródeł. Numeracja łączy słownik z klasyfikacją.

ID | Termin | Znaczenie | Źródło | Kod i lokalizacja
---|---|---|---|---
T1 | Dzień pracy | Wpisy jednej daty i jej typ | „selected day” D:97 | WorkdaySnapshot · WorkdayService.cs:38
T2 | Wpis czasu | Osobne wykonanie pracy, nawet dla tego samego ID Jiry | „keep repeated entries for the same task separate” D:93 | WorkEntry · WorkEntry.cs:3
T3 | Czas wpisu | Liczba minut jednego wykonania | „duration” D:93 | DurationMinutes · WorkEntry.cs:4
T4 | Bilans | Suma, niedobór i nadwyżka względem 432 minut | „remaining time to 7 h 12 min” D:97 | WorkdayTotals · WorkdayTotals.cs:7
T5 | Dzień zwykły | Pełny wymaga dwóch rozliczeń | „zwykłego dnia” D:130 | Ordinary · WorkEntry.cs:12
T6 | Święto lub urlop | Jedna nieobecność rozliczana tylko w Jirze | „Święto lub urlop” D:136 | OutOfOffice · WorkEntry.cs:13
T7 | Zestawienie Jiry | Wiersze z czasami zapisanymi przez autora | „Zestawienie Jiry zachowuje zapisane czasy” D:132 | JiraSummaryRow · WorkdaySummary.cs:48
T8 | Zestawienie MyWork | Opis i czas do ręcznego przeniesienia | „Work description, Time” D:62 | MyWorkSummaryRow · WorkdaySummary.cs:51
T9 | Doliczenie | 48 minut tylko dla jednego wiersza MyWork | „całe brakujące 48 min” D:130 | MyWorkAdjustmentMinutes · WorkdaySummary.cs:15
T10 | Kolejność zapisu | Rozstrzyga remis długości wpisów | „pierwszy zalogowany” D:132 | CreationOrder · WorkdaySummary.cs:44
T11 | Potwierdzenie | Odwracalna deklaracja użytkownika dla systemu i daty | „confirm or undo” D:106 | TransferStatus · TransferStatus.cs:9
T12 | Rozliczony | Potwierdzono wszystkie wymagane systemy | „all required transfers are confirmed” D:106 | IsSettled · TransferStatus.cs:13
T13 | Nie dotyczy | MyWork niewymagany, nie oczekuje na potwierdzenie | „not applicable” D:108 | MyWork = null · S:284
T14 | Zaległość | Śledzony wcześniejszy dzień roboczy bez kompletu potwierdzeń | „older unresolved days” D:80 | OutstandingDays · P:906
T15 | Dzisiaj | Lokalna data w toku, poza zaległościami | „day in progress” D:82 | Today · P:303
T16 | Historia | Zapisane dni dostępne do jawnego usunięcia wpisów | „without a retention time limit” D:110 | WorkEntryHistoryService · WorkEntryHistoryService.cs:39
T17 | Duplikowanie | Przygotowanie nowego wpisu z istniejącego | „copy selected entries” D:95 | OpenDuplicateAsync · P:392
T18 | Szablon | Nazwany zestaw wartości do ponownego użycia | „reusable templates” D:91 | EntryTemplate · A/EntryDraft.cs:14
T19 | Zadanie Jiry | Lokalna pozycja z ID Jiry i tytułem | „Jira ID i Title” H:13 | JiraWorkItem · WorkEntry.cs:16
T20 | Wybór dla nieobecności | Wskazanie specjalnego zadania do skopiowania | „Out of Office Work Item” H:13 | SelectOutOfOfficeWorkItemAsync · S:456
T21 | Sugestie z Jiry | Opcjonalne pobieranie z systemu klienta | „retrieve task suggestions from Jira” D:115 | BRAK w kodzie · N1
T22 | Magazyn lokalny | Trwałe dane na urządzeniu autora | „Dane pozostają na urządzeniu” D:140 | SqliteWorkEntryStore · S:8

N1: git grep bez rozróżnienia wielkości liter w src/TimesheetAssistant.Core i src/TimesheetAssistant/Features (serwisy, porty, SQLite, Razor): JiraClient, fetchIssues, searchIssues, atlassian, suggest.*(task|issue), HttpClient, RestClient, /rest/api, FromJira. S:294 czyta lokalne rekordy. Brak zdalnych sugestii jest zamierzony (D:146).

### Granice kontekstów — hipotezy

- B1 **Work item**: katalog Jiry identyfikuje pozycję (WorkEntry.cs:16); ewidencja liczy „existing work item(s)” przez liczbę wpisów (P:714). Dwa wpisy jednego ticketa to dwa usuwane zapisy, nie dwie pozycje katalogu.
- B2 **Czas**: ewidencja/Jira zachowuje minuty; rozliczenie MyWork przedstawia czas po doliczeniu (WorkdaySummary.cs:48, WorkdaySummary.cs:55). Analogicznie Description jest opcjonalną notatką, a WorkDescription zawiera też ID i tytuł (WorkdaySummary.cs:52).
- B3 **Gotowy dzień**: ewidencja sprawdza sumę (WorkdaySummary.cs:37), kontrola zaległości sprawdza deklaracje (TransferStatus.cs:13). „Potwierdź” w edycji zezwala na zastąpienie danych (P:169), w rozliczeniu poświadcza wcześniejszą czynność poza aplikacją (P:245).

## 2. Klasyfikacja — wniosek z celów

Terminy | Kategoria | Uzasadnienie
---|---|---
T1–T6 | Core | Ewidencja rozróżnia pracę i nieobecność; od tego zależy obowiązek 432/480 albo 432/0 (D:33).
T7–T10 | Core | Przekształcenie jednego zapisu w dwa różne zestawienia usuwa podwójną pracę (D:20, D:132).
T11–T14 | Core | Autor ma wiedzieć, czego jeszcze nie przeniósł, także po dwóch tygodniach (D:32, D:42).
T15–T18 | Supporting | Bieżące wprowadzanie, odtwarzanie i ponowne użycie skracają codzienną pracę, ale nie rozstrzygają rozliczenia (D:26, D:91, D:95).
T19–T21 | Supporting | Katalog dostarcza cel nieobecności; zdalna podpowiedź nie jest konieczna do ręcznej pracy (D:84, D:146).
T22 | Generic | Trwałość jest obowiązkowa, sam mechanizm lokalnego zapisu jest standardowy (D:41, D:148).

## 3. Granice spójności i polityki

Kandydaci są wnioskami, nie nazwami gotowych agregatów. Status dotyczy ścieżek aplikacji, nie ręcznej edycji bazy.

ID / kandydat | Niezmiennik i cytat | Status i mechanizm
---|---|---
A1 Dzień z wpisami i potwierdzeniami | „keep repeated entries for the same task separate” D:93; „both transfer confirmations for the entire day reset” D:108 | **Egzekwuje**. Unikalny jest identyfikator wpisu (S:146). Dodanie, edycja i usunięcie kasują stan daty w transakcji (S:830, S:865, S:892, S:240); zmiana typu również (S:623, S:653).
A1 · typ | „dokładnie jeden specjalny wpis 432 minut” H:13; „only after a warning and explicit confirmation” D:84 | **Egzekwuje** zastąpienie i ochronę przed zwykłym CRUD (S:563, S:598, S:611, S:809, S:841, S:877). **Deklaruje** zgodę na poziomie domeny: dialog wymusza ją w UI (P:166, P:714), zapis sprawdza migawkę, nie sam akt zgody (S:684).
A1 · rozliczenie | „confirm or undo transfer confirmation for Jira and MyWork separately” D:106, „no MyWork entry” D:84 | **Egzekwuje**: przy potwierdzaniu sprawdza 432, zmienia jedną kolumnę, odrzuca MyWork dla nieobecności (S:500, S:506, S:512, S:521). NULL wynika z odczytu (S:273, S:284), nie z wartości zapisanej w kolumnie (S:155).
A2 Szablon | „Required, case-insensitively unique” context/archive/2026-12-07-reuse-entry-templates/plan-brief.md:23; „without later template changes affecting existing entries” D:91 | **Egzekwuje** nazwę w src/TimesheetAssistant.Core/Features/EntryTemplates/EntryTemplateService.cs:19 i S:172; formularz kopiuje wartości, nie referencję (A/EntryDraft.cs:16, WorkEntry.cs:3).
A3 Katalog i wybór zadania | „Usunięcie aktualnie wybranego elementu jest zablokowane” H:50; „kopią wybranego elementu” H:13 | **Egzekwuje** ochronę wyboru (S:448), porównanie ID i odczyt danych do kopii (S:573, S:591). Tożsamość wyboru nie dowodzi niezmienności tytułu.
P1 Podsumowanie A1 | „dokładnie do 7 h 12 min” D:134; „najdłuższego pojedynczego wpisu” D:130; „pierwszy zalogowany” D:132 | **Egzekwuje** dla zapisanych wpisów: jedna data, dokładna suma, malejąco czas i rosnąco kolejność, +48 po ID (WorkdaySummary.cs:30, WorkdaySummary.cs:37, WorkdaySummary.cs:43, WorkdaySummary.cs:44, WorkdaySummary.cs:55). Nadwyżka jest dozwolona (WorkdayTotals.cs:9). Nieobecność daje zero wierszy MyWork (WorkdaySummary.cs:81).
P2 Zaległości | „od najstarszego do wczoraj” D:78 | **Egzekwuje** wyłączenie dziś, weekendów i rozliczonych (OutstandingDays.cs:24, OutstandingDays.cs:26, P:906); **przeczy** kolejności w widoku (P:45, R1).
P3 Historia | „three most recent earlier days” i „one additional older day” D:95 | **Egzekwuje** stronicowanie po datach, nie wpisach (WorkEntryHistoryService.cs:5, WorkEntryHistoryService.cs:39, WorkEntryHistoryService.cs:49, S:717). To nie limit retencji.

Podsumowanie, historia i zaległości są wynikami odczytu, nie osobnymi właścicielami wpisów. Przykład kontrolny D:132: A 120 + 120 i B 192 → MyWork 120 + 120 + 240. Po potwierdzeniu tylko Jiry dzień nadal wymaga MyWork; dla nieobecności ta sama deklaracja wystarcza.

## 4. Model a kod

ID | Dokument | Zachowanie i dowód | Strona naprawy
---|---|---|---
R1 | „ordered from oldest to newest” D:80 i „od najstarszego” context/foundation/roadmap.md:60 | P:40 łączy historię i zaległości, P:45 sortuje malejąco, zgodnie z „od najnowszego dnia” context/archive/2026-12-04-track-outstanding-days/plan.md:17. Dwie zaległości z poniedziałku i wtorku pokażą wtorek pierwszy. | **Decyzja**: plan i wymagania są sprzeczne; archiwizacja sama nie rozstrzyga priorytetu.
R2 | „Użytkownik może oznaczyć dzień jako już rozliczony bez odtwarzania wpisów” context/foundation/shape-notes.md:52 | S:506 i S:512 blokują potwierdzenie pustego dnia. | **Dokument** historyczny, nie defekt: „usunięto z zakresu produktu” D:81, potwierdzone 2026-12-05 w context/foundation/roadmap.md:246.
R3 | „work entries replaced by a leave entry” D:84; H:13 odróżnia zadanie katalogowe od wpisu | Ostrzeżenie P:714 nazywa usuwane wpisy „existing work item(s)”, choć usuwa wpisy daty (S:598), a nie katalog (S:448). | **Kod**: poprawić nazwę usuwanych danych w ostrzeżeniu, nie operację.

### Propozycje, nie usterki obowiązującego modelu

- „z dokładnością do 15m” context/changes/mywork-hours-calculation-rules/change.md:12 (status new:4). Dla 15, 180, 90, 147 obecna P1 daje 15, **228**, 90, **147**. Suma 480 jest poprawna, dwa wiersze nie są kwadransami. Zachowanie pozostałych czasów z D:130 wyklucza spełnienie obu zasad naraz. W zakresie N1 sprawdzono też quarter, rounding, Round(, 15.minute, kwadrans, % 15, / 15; rozstrzyga wzór WorkdaySummary.cs:55.
- context/changes/show-today-in-workday-list/change.md:12 chce dzisiaj na liście. P:40 i P:434 już uwzględniają dzisiaj z wpisami i podsumowanie, ale P:45 pomija pusty dzień. D:83 wyłącza dziś z zaległości. Nie utożsamiać widoczności z zaległością.

## 5. Ranking kandydatów

Priorytet dotyczy ryzyka zmiany, nie liczby znalezionych błędów.

Miejsce | Wartość i ryzyko | Gotowe, gdy…
---|---|---
1 · A1 Dzień | Najwyższa wartość, średnie ryzyko. Jedna edycja może zmienić odbiorcę +48 i unieważnia oba potwierdzenia (D:109). Chronią to różne miejsca: WorkdaySummary.cs:55 i S:865, a wynik interpretuje P:906. Sam wpis nie wystarczy do oceny skutków. | Test po potwierdzeniu obu systemów i zmianie jedynie opisu wpisu we wczorajszym dniu roboczym o sumie 432 po restarcie pokaże nadal 432, dwa niepotwierdzone systemy i powrót zaległości.
2 · A3 Katalog i wybór | Wysoki koszt błędnego zastąpienia, mniejsze ryzyko dzięki kontroli daty i ID (S:563, S:573). | Test zmiany wyboru między ostrzeżeniem a zapisem zwróci WorkItemChanged i zachowa wszystkie wpisy i potwierdzenia.
3 · A2 Szablon | Wartość pomocnicza, niskie ryzyko dzięki kopiowaniu pól (A/EntryDraft.cs:16). | Test po edycji i usunięciu szablonu oraz restarcie odczyta identyczny zapisany wpis.

**Pytania do rozstrzygnięcia**

- Właściciel produktu (R1): gdy zaległe są poniedziałek i wtorek, który ma być pierwszy we wspólnej tabeli?
- Kontraktor rozliczający MyWork (P1): jakie cztery wartości akceptuje dla przykładu 15/180/90/147? Czy kwadranse obowiązują każdy wiersz?
- Autor aplikacji (T15): czy pusty dzień dzisiejszy ma być widoczny także w weekend?
- Właściciel produktu (A3): czy zmiana tytułu przy tym samym ID po ostrzeżeniu wymaga ponownej zgody? P:735 przekazuje ID, S:582 pobiera aktualny tytuł. Nie potwierdzono możliwości takiej zmiany w otwartym dialogu.

Brak wcześniejszej mapy do porównania. [Słownik dla agentów](glossary.md) pomija dowody i zachowuje te same znaczenia.
