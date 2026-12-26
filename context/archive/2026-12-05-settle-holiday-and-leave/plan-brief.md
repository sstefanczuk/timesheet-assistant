# Rozliczenie święta lub urlopu — brief planu

> Pełny plan: [plan.md](plan.md)

## What & Why

S-05 pozwala oznaczyć pojedynczy dzień jako święto lub urlop i rozliczyć go w Jirze bez wpisu w MyWork. Ostrzeżenia chronią przed przypadkową utratą zapisanych wpisów.

## Starting Point

Obecne podsumowanie tworzy wpisy dla obu systemów, a rozliczenie wymaga obu potwierdzeń. Baza SQLite w wersji 3 nie przechowuje typu dnia ani wspólnego taska.

## Desired End State

Użytkownik zarządza katalogiem Jira Work Items na osobnej stronie dostępnej na drugiej pozycji menu i wybiera jeden element jako Out of Office Work Item. Następnie oznacza dzień i otrzymuje wpis 7 h 12 min dla Jiry oraz „nie dotyczy” dla MyWork. Potwierdzenie Jiry rozlicza dzień, a jego cofnięcie przywraca zaległość. Dane i wybór pozostają po restarcie.

## Key Decisions Made

| Decyzja | Wybór | Dlaczego | Źródło |
| --- | --- | --- | --- |
| Work items | Osobna strona z CRUD Jira ID i Title; dropdown wybiera jeden element Out of Office | Użytkownik zarządza lokalnym katalogiem i wyborem | Autor, 2026-12-06 |
| Historia | Dzień zachowuje kopię wybranego elementu | Późniejsza zmiana katalogu lub wyboru nie zmienia historii | Autor, 2026-12-05 |
| Usunięcie wybranego | Zablokowane do zmiany lub wyczyszczenia wyboru | Wybór nie może wskazywać usuniętego elementu | Autor, 2026-12-06 |
| Typ dnia | Jeden wspólny Out of Office, bez rozróżnienia święta i urlopu | Oba przypadki mają ten sam przepływ | Autor, 2026-12-06 |
| Przełącznik dnia | Ikonka w wierszu podsumowania: przygaszona bez tekstu przed włączeniem, zaakcentowana z napisem „Out of Office” po włączeniu | Bezpośrednie sterowanie stanem dnia | Autor, 2026-12-06 |
| Zastąpienie | Ostrzeżenie i potwierdzenie dla święta oraz urlopu | Chroni wpisy pracy | Autor, 2026-12-05 |
| Powrót | Po ostrzeżeniu usunąć specjalny wpis i zacząć zwykły dzień od nowa | Czytelny, jawny skutek | Autor, 2026-12-05 |
| Zwykła praca | Blokada dodawania do dnia specjalnego do zmiany typu | Nie miesza dwóch reguł rozliczania | Autor, 2026-12-05 |
| Rozliczenie | Jira wymagana; MyWork nie dotyczy | Reguła dla dni wolnych | PRD FR-003, FR-009, FR-010 |

## Scope

**W zakresie:** CRUD i wybór work itemu na osobnej stronie, typ dnia, atomowe zmiany, migracja, podsumowania, zaległości i lokalna weryfikacja.

**Poza zakresem:** automatyczne kalendarze świąt, wielodniowe operacje, integracja z Jirą, szablony S-06 i desktopowe CI F-01.

## Architecture / Approach

Jawny typ dnia oraz kopia taska należą do trwałego stanu; transakcja obejmuje zastąpienie wpisów i reset potwierdzeń. Logika podsumowania i zaległości uwzględnia wymagane systemy, a interfejs korzysta z istniejących komponentów i wzorców.

## Phases at a Glance

| Faza | Rezultat | Ryzyko |
| --- | --- | --- |
| 1. UI strony Jira Work Items | Widok katalogu i wyboru na danych przykładowych | Pomylenie podglądu z trwałym zapisem |
| 2. UI strony głównej — nowy przycisk | Podgląd przełącznika dnia i ostrzeżeń | Przypadkowa zmiana danych podczas podglądu |
| 3. Logika i zapis | Model, migracja, CRUD i podłączenie widoków | Utrata danych lub niezgodność migracji |
| 4. Weryfikacja | Testy desktopowe, restart i lokalny odbiór | Zielone testy bez sprawdzenia rzeczywistej aplikacji |

**Warunki:** ukończone S-04, Windows, .NET 10 i workload MAUI; działająca lokalna ścieżka testów UI.

## Open Risks & Assumptions

- Starsza wersja aplikacji nie obsłuży nowego schematu; wycofanie wymaga zgodnej kopii danych.
- Pierwsza konfiguracja wymaga dodania work itemu i wyboru go na stronie „Jira Work Items”; bez wyboru aplikacja kieruje do konfiguracji przed oznaczeniem dnia.
- Desktopowe CI pozostaje odłożone; lokalne wyniki nie zamykają F-01.

## Success Criteria (Summary)

- Dni Out of Office i zwykłe dni mają poprawne podsumowanie, statusy i zaległości po restarcie.
- Anulowanie i awaria zapisu zachowują dane; historia nie zmienia się po zmianie ustawienia taska.
- Przechodzą testy jednostkowe, ukierunkowane testy desktopowe i smoke; autor potwierdza przepływ.

## References

- [Roadmapa](../../foundation/roadmap.md), [PRD](../../foundation/prd.md), [testy UI](../../../src/TimesheetAssistant.UiTests/README.md).
