# Potwierdzanie przeniesienia dnia — brief planu

> Pełny plan: [plan.md](plan.md)
> Badanie: [research.md](research.md)

## What & Why

S-04 umożliwia osobne potwierdzenie ręcznego przeniesienia dnia do Jiry i MyWork oraz cofnięcie tych potwierdzeń. Użytkownik widzi faktyczne zaległości, a korekta wpisów nie pozostawia mylącego stanu rozliczenia.

## Starting Point

Podsumowania kompletnego dnia już istnieją. Zaległości są wyliczane z dni roboczych, a schemat SQLite 2 nie przechowuje potwierdzeń.

## Desired End State

Po potwierdzeniu obu systemów wcześniejszy dzień znika z zaległości, ale pozostaje w historii. Cofnięcie przywraca zaległość; każda udana zmiana treści dnia resetuje oba potwierdzenia. Stan i wpisy przetrwają restart oraz aktualizację aplikacji.

## Key Decisions Made

| Decyzja | Wybór | Dlaczego | Źródło |
| --- | --- | --- | --- |
| Potwierdzenia | Niezależne, cofane dla każdego systemu | Ręczny transfer może nastąpić osobno | PRD FR-009 |
| Zmiana wpisów | Dodanie, edycja i usunięcie resetują oba stany | Potwierdzenia dotyczą treści całego dnia | Decyzja autora 2026-12-05 |
| Dawniej rozliczony pusty dzień | Poza produktem | Autor usunął to wymaganie | Decyzja autora 2026-12-05 |
| Dane | Migracja schematu 2 → 3, poprzednie dni bez potwierdzeń | Zachowanie istniejących wpisów bez domniemanego transferu | Badanie i plan |
| Akcje | W zakładkach podsumowań, dostępne także z historii | Cofnięcie pozostaje osiągalne po rozliczeniu | Plan |

## Scope

**W zakresie:** model i trwałość, migracja, stany i działania w UI, zaległości, lokalne testy i odbiór.

**Poza zakresem:** oznaczanie pustych dni jako dawniej rozliczonych, święta i urlopy (S-05), integracje i F-01; pełny zestaw UI tylko na prośbę autora.

## Architecture / Approach

Najpierw autor ocenia wyraźnie oznaczony podgląd bez zapisu; dopiero potem czyste reguły domenowe współpracują z SQLite i istniejącą stroną pracy. Stan dnia jest zapisywany transakcyjnie, pobierany zakresami dla zaległości i przedstawiany w podsumowaniach. Historia nie jest filtrowana przez stan potwierdzeń.

## Phases at a Glance

| Faza | Rezultat | Ryzyko |
| --- | --- | --- |
| 1. Podgląd interfejsu i flow | Interaktywny nietrwały podgląd do oceny autora | Pomylenie podglądu z rzeczywistym zapisem |
| 2. Mechanika i trwały zapis | Reguły, stan, migracja 2 → 3 i podłączenie UI | Utrata danych lub nieatomowy reset |
| 3. Testy desktopowe, restart i odbiór | Weryfikacja rzeczywistej aplikacji i dowody | Fałszywy sukces przy awarii zapisu lub migracji |

**Warunki:** Windows, .NET 10 i MAUI workload; działająca ścieżka lokalnych testów desktopowych.

## Open Risks & Assumptions

- Wycofanie starszego EXE po migracji wymaga kopii sprzed aktualizacji i świadomego rozstrzygnięcia późniejszych zmian danych.
- Desktopowe CI pozostaje odłożone; lokalne wyniki nie potwierdzają F-01.

## Success Criteria (Summary)

- Niezależne potwierdzenia, cofnięcie oraz reset po każdej udanej zmianie wpisów działają po restarcie.
- Migracja zachowuje wpisy i granicę zaległości, a awaria nie powoduje utraty danych ani fałszywego sukcesu.
- Przechodzą jednostkowe, ukierunkowane desktopowe i smoke; autor akceptuje interfejs i przepływ.

## References

- [PRD](../../foundation/prd.md), [roadmapa](../../foundation/roadmap.md), [instrukcja testów UI](../../../src/TimesheetAssistant.UiTests/README.md).
