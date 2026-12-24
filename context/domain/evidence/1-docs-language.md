# Dowody: język dokumentów

Przeczytano oba inwentarze, całe PRD oraz fragmenty README, idea-notes, shape-notes, roadmap i tech-stack definiujące produkt. Z 90 plików Markdown w archive i changes: w całości 9 archiwalnych plan-brief.md oraz change.md zmian clickable-jira-links, mywork-hours-calculation-rules, show-today-in-workday-list, status-bar-always-visible; 77 tylko tytuł lub nazwa (pozostałe plany, badania, recenzje, weryfikacje i infrastruktura). Bez kodu. Cytaty są dowodami, klasyfikacja i opis przejść — interpretacją dokumentów, nie oceną implementacji.

## Terminy

Termin | Warianty | Rodzaj | Cytat i źródło
---|---|---|---
autor aplikacji | użytkownik | rola | „kontraktor rozliczający własny czas” context/foundation/prd.md:26
Jira | Jira/Clockwork Pro | wartość | „w systemie Jira/Clockwork Pro klienta” context/foundation/prd.md:26
MyWork | drugi system | wartość | „w systemie MyWork kontraktorni” context/foundation/prd.md:26
dzień roboczy | workday | encja | „Standardowo rozliczane są dni poniedziałek–piątek” context/foundation/prd.md:78
dzień w toku | today | stan | „today available in the entries table as a day in progress” context/foundation/prd.md:82
zaległości | outstanding weekdays | stan | „Starsze zaległości pozostają na liście aż do potwierdzenia przeniesienia wymaganych wpisów” context/foundation/shape-notes.md:32
Pusty dzień | No entries | stan | „dni robocze bez wpisów” context/archive/2026-12-04-track-outstanding-days/plan-brief.md:7
kompletny dzień | fully recorded day | stan | „przy dokładnej sumie” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:24
rozliczenie | dzień rozliczony | stan | „dzień znika z zaległości po wymaganych potwierdzeniach” context/foundation/roadmap.md:61
Out of Office | święto, urlop | stan | „Jeden wspólny Out of Office, bez rozróżnienia święta i urlopu” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:24
wpisy pracy | time entries | encja | „a task ID, title, duration and optional work description” context/foundation/prd.md:93
ticket | task, zadanie | wartość wpisu | „numer i tytuł ticketa” context/foundation/roadmap.md:36
Jira Work Items | katalog | encja (element) | „CRUD Jira ID i Title” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:21
Out of Office Work Item | specjalny task | rola | „wybiera jeden element jako Out of Office Work Item” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:15
szablony | Templates | encja | „reusable named templates for recurring work” context/archive/2026-12-07-reuse-entry-templates/plan-brief.md:7
Szkic | draft | stan | „Niezapisany nowy wpis można przywrócić w bieżącej sesji” context/archive/2026-11-20-redesign-entry-experience/plan-brief.md:16
duration | czas | miara | „1–1440 whole minutes” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:22
suma | total | miara | „total recorded time and the remaining time to 7 h 12 min” context/foundation/prd.md:97
przekroczenie | excess | miara | „wpis powodujący przekroczenie 7 h 12 min” context/foundation/prd.md:134
Doliczenie | różnica | miara | „48 minut do najdłuższego pojedynczego wpisu” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:21
podsumowanie | zestawienie, summary | wartość | „lista zadań z tekstem do łatwego skopiowania oraz czasem dla danego systemu” context/foundation/prd.md:102
historia | history | wartość | „Historia obejmuje również dni rozliczone” context/foundation/roadmap.md:113
Duplicate | powielenie | operacja | „Duplicate one entry at a time” context/archive/2026-11-23-copy-earlier-day-entries/plan-brief.md:21
przeniesienie | transfer | operacja | „ręcznego przeniesienia do Jiry i MyWork” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:7
potwierdzenie | transfer confirmation | stan | „Niezależne, cofane dla każdego systemu” context/archive/2026-12-05-confirm-day-transfers/plan-brief.md:22
nie dotyczy | not applicable | stan | „Jira wymagana; MyWork nie dotyczy” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:29
zmiana wpisów | korekta | zdarzenie | „Dodanie, edycja i usunięcie resetują oba stany” context/archive/2026-12-05-confirm-day-transfers/plan-brief.md:23
lokalny profil | bez logowania | polityka | „korzysta z lokalnego profilu bez logowania do konta aplikacji” context/foundation/prd.md:140

## Cykle życia

- Wpis: użytkownik wprowadza szkic ręcznie, z kopii lub szablonu → „Explicit Save commits changes” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:15 → „edit or delete saved entries even after transfer confirmation” context/foundation/prd.md:93. „Stable record ID and creation order retained on edit/restart” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:33. Nie opisano odzyskania usuniętego wpisu.
- Dzień: pusty → użytkownik zmienia sumę → dokładnie 432 min otwiera podsumowanie, poniżej lub powyżej „Niepełny lub przekroczony dzień nie udostępnia podsumowania” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:15. Odrębna oś: ręczne potwierdzenia → „wcześniejszy dzień znika z zaległości, ale pozostaje w historii. Cofnięcie przywraca zaległość” context/archive/2026-12-05-confirm-day-transfers/plan-brief.md:16.
- Typ dnia: po wyborze elementu katalogu użytkownik zastępuje zwykły dzień nieobecnością; „Potwierdzenie Jiry rozlicza dzień” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:15. Powrót: „Po ostrzeżeniu usunąć specjalny wpis i zacząć zwykły dzień od nowa” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:27.
- Element katalogu: użytkownik tworzy, edytuje, wybiera lub usuwa (context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:21). Usunięcie wybranego „Zablokowane do zmiany lub wyczyszczenia wyboru” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:23.
- Szablon: użytkownik może „create, edit and delete reusable templates” context/foundation/prd.md:91; zastosowanie „immediately fills the entry fields while retaining the date” context/archive/2026-12-07-reuse-entry-templates/plan-brief.md:15. Zapis wpisu to osobna decyzja.

## Reguły

Zakres i powiązanie | Dowód
---|---
Wpis — data i treść | „Local today or any past date, including weekends” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:24; „Trim outer whitespace; ID/title required, description optional; no Jira-key pattern” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:23
Wpis — czas i usunięcie | „1–1440 whole minutes; mixed minutes 0–59; no fractions, bare numbers or colons” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:22; „Confirm ticket and duration, Delete/Cancel” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:26
Wpis — tożsamość | „Kolejne wpisy do tego samego ticketa pozostają osobne, każdy z własnym czasem i opisem” context/foundation/shape-notes.md:60
Kopia — data i zapis | „Earliest incomplete Monday–Friday after source through today; otherwise today” context/archive/2026-11-23-copy-earlier-day-entries/plan-brief.md:22; „Less than 432 minutes is incomplete; exact and excess are skipped” context/archive/2026-11-23-copy-earlier-day-entries/plan-brief.md:23; „zapis tworzy niezależny wpis, a anulowanie nie zapisuje zmian” context/foundation/roadmap.md:58
Szablon — nazwa i kopia | „Required, case-insensitively unique” context/archive/2026-12-07-reuse-entry-templates/plan-brief.md:23; „Later item changes or deletion do not alter templates” context/archive/2026-12-07-reuse-entry-templates/plan-brief.md:25; „późniejsza zmiana szablonu nie zmienia istniejących wpisów” context/foundation/roadmap.md:63
Dzień — limit nie blokuje zapisu | „Aplikacja pokazuje przekroczenie i blokuje końcowe podsumowanie do poprawienia sumy” context/foundation/prd.md:134
Dzień — czas systemów | „Zestawienie Jiry zachowuje zapisane czasy” context/foundation/prd.md:132; „8 h w MyWork, doliczając całe brakujące 48 min do najdłuższego pojedynczego wpisu w danym dniu, a czasy pozostałych wpisów pozostawia bez zmian” context/foundation/prd.md:130
Dzień — remis i grupowanie | „Przy remisie najdłuższych czasów różnicę otrzymuje pierwszy zalogowany spośród najdłuższych wpisów. Reguła obejmuje także spotkania i komunikację. Wpisów nie sumuje się według ticketa” context/foundation/prd.md:132
Podsumowanie — opis | „opis MyWork łączy ID i tytuł ticketa oraz, jeśli podano opis pracy, dodaje go po „ - ”. Pusty opis nie dodaje separatora” context/foundation/prd.md:69
Dzień — transfer | „confirm or undo transfer confirmation for Jira and MyWork separately” context/foundation/prd.md:106; „both transfer confirmations for the entire day reset after adding, editing or deleting an entry, while a system not requiring an entry remains not applicable” context/foundation/prd.md:108
Dzień — nieobecność | „7 h 12 min on a special Jira task and no MyWork entry” context/foundation/prd.md:84; „Ostrzeżenie i potwierdzenie dla święta oraz urlopu” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:26; „Blokada dodawania do dnia specjalnego do zmiany typu” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:28
Dzień — kopia i atomowość | „Późniejsza zmiana katalogu lub wyboru nie zmienia historii” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:22; „transakcja obejmuje zastąpienie wpisów i reset potwierdzeń” context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:39
Polityka — zaległości | „Od wcześniejszej z dat: najstarszy wpis lub początek poprzedniego tygodnia” context/archive/2026-12-04-track-outstanding-days/plan-brief.md:23; „Trwała granica cofa się, gdy pojawi się starszy wpis” context/archive/2026-12-04-track-outstanding-days/plan-brief.md:24; „ordered from oldest to newest” context/foundation/prd.md:80
Polityka — historia | „three most recent earlier days containing entries and load one additional older day on demand” context/foundation/prd.md:95; „Historia jest przechowywana bez limitu czasu, dopóki użytkownik sam nie usunie wpisów” context/foundation/shape-notes.md:72
Polityka — lokalność | „Zapisane wpisy pozostają dostępne po zamknięciu i ponownym otwarciu aplikacji” context/foundation/prd.md:120; „Niedostępność Jiry nie uniemożliwia lokalnej pracy” context/foundation/prd.md:122; „Integracje Jira/MyWork, uwierzytelnianie i przesyłanie wpisów pozostają poza MVP” context/foundation/tech-stack.md:32

## Wieloznaczności

- „Podsumowanie i „No entries”” context/archive/2026-12-04-track-outstanding-days/plan-brief.md:22 to wiersz dnia, nie eksport: „Niepełny lub przekroczony dzień nie udostępnia podsumowania” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:15.
- „kopiować ID oraz opisy” context/archive/2026-11-23-prepare-dual-system-summaries/plan-brief.md:15 to tekst do schowka, a „powielić pojedynczy wpis” context/foundation/roadmap.md:58 tworzy szkic.
- Historia „newest first” context/archive/2026-11-15-browse-entry-history/plan-brief.md:28 i zaległości „ordered from oldest to newest” context/foundation/prd.md:80 to różne porządki; „Jedna tabela pokazuje dni od najnowszego” context/archive/2026-11-20-redesign-entry-experience/plan-brief.md:16. Nie rozstrzygam zgodności wspólnego widoku.

## Sprzeczności i zmiany decyzji

- „Użytkownik może oznaczyć dzień jako już rozliczony bez odtwarzania wpisów” context/foundation/shape-notes.md:52 → 05.12 „usunięto z zakresu produktu” context/foundation/prd.md:81.
- „Today separate” context/archive/2026-11-15-browse-entry-history/plan-brief.md:28 → 21.11 „dzisiejsze i wcześniejsze wpisy we wspólnej tabeli” context/foundation/roadmap.md:57. „confirm discard” context/archive/2026-11-11-record-persistent-workday/plan-brief.md:25 → „Zamknięcie odrzuca zmiany bez ostrzeżenia” dla edycji context/archive/2026-11-20-redesign-entry-experience/plan-brief.md:30.
- Dwa pojęcia święta i urlopu context/foundation/prd.md:84 → 06.12 jeden typ context/archive/2026-12-05-settle-holiday-and-leave/plan-brief.md:24. Nie są to dwa odrębne przepływy.

## Niewiadome

Nowsze zgłoszenia mają status „new” (wiersz 4 każdego pliku), nie stanowią dowodu zmiany kontraktu. „z dokładnością do 15m” context/changes/mywork-hours-calculation-rules/change.md:12 nie określa rozdziału zaokrągleń względem context/foundation/prd.md:130. „zwykły dzień taki jak poprzednie” context/changes/show-today-in-workday-list/change.md:12 nie mówi, czy zmienić klasyfikację zaległości context/foundation/prd.md:82. „URL do Jiry” context/changes/clickable-jira-links/change.md:12 nie przesądza o integracji API.

Polecenia: Get-Content, Get-ChildItem, git ls-files, Select-String, git grep, Measure-Object; rg niedostępne.
