---
date: 2026-12-05T07:32:44+01:00
researcher: Codex
git_commit: 63ccc7c2541556febe9a7686a09f8a015b329a3b
branch: feature/ui-smoke-tests
repository: 10xDevs-project
topic: "S-04: potwierdzenia przeniesienia dnia"
tags: [research, workdays, persistence]
status: partial
last_updated: 2026-12-05
last_updated_by: Codex
---

# Research: Potwierdzenia przeniesienia dnia

## Research Question

Jak istniejące podsumowania, zaległości i zapis danych umożliwiają realizację S-04 oraz jakie kontrakty wymagają rozstrzygnięcia przed planowaniem?

## Summary

S-04 wymaga trwałych, niezależnych potwierdzeń i wpływu ich stanu na zaległości. Obecny stan zaległości zawiera datę początku, a nie potwierdzenia; obecna baza używa schematu wersji 2. Istnieje istotna rozbieżność pomiędzy zapisanym w roadmapie wynikiem S-03 a jego faktycznie zaakceptowanym zakresem. Badanie jest częściowe: szczegóły wszystkich ścieżek serwisowych i wymaganych scenariuszy awarii należy prześledzić w planowaniu.

## Detailed Findings

- FR-009 wymaga niezależnego potwierdzenia i cofnięcia dla systemów; FR-010 wymaga resetu obu potwierdzeń po edycji lub usunięciu wpisu ([PRD](../../foundation/prd.md#L106)).
- `OutstandingDaysState` zawiera datę początku, a `Find` wylicza dni robocze przed dzisiaj bez sprawdzania potwierdzeń ([OutstandingDays.cs](../../../src/TimesheetAssistant.Core/Features/Workdays/OutstandingDays.cs#L3)). Widok pobiera zakres i buduje zbiór zaległych dat ([WorkdayPage.razor](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L559)).
- Dla istniejącej bazy inicjalizacja sprawdza `user_version`, integralność i kolumny; wersja 2 jest obsługiwana, wersja 1 jest odrzucana, a nowa baza otrzymuje wersję 2 ([SqliteWorkEntryStore.cs](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L26)). Zmiana schematu musi zachować dane obecnych użytkowników; brak migracji w tej ścieżce jest istotnym ograniczeniem.
- Dodanie, aktualizacja i usunięcie wpisu korzystają z transakcji; aktualizacja i usunięcie wywołują `EntryChanged` po udanej zmianie ([SqliteWorkEntryStore.cs](../../../src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs#L234)). Plan powinien przeanalizować atomowość zapisu potwierdzeń i ich resetu z korektą wpisu.
- Okno podsumowań ma osobne zakładki Jira i MyWork i otwiera się dla dnia o wymaganej sumie po ponownym odczycie ([WorkdayPage.razor](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L107), [otwieranie](../../../src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor#L294)). Testy UI obejmują podsumowania, korektę, restart i błąd odczytu ([WorkdaySummaryTests.cs](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdaySummaryTests.cs#L122)).

## Historical Context

- Roadmapa nadal przypisuje S-03 oznaczenie dawniej rozliczonego dnia ([roadmap](../../foundation/roadmap.md#L60)), ale zapis odbioru mówi, że autor odrzucił ten przepływ i zawężono implementację do listy pustych dni i formularza ([verification](../../archive/2026-12-04-track-outstanding-days/verification.md#L3)). Nie należy wnioskować z ukończenia S-03, że ten przepływ istnieje.

## Open Questions

- Jak powinno zachować się dodanie wpisu po potwierdzeniu? FR-010 wymienia edycję i usunięcie; zmiana treści dnia może wymagać doprecyzowania.
- Jak zapewnić możliwość cofnięcia potwierdzenia dla dnia, który zniknął z zaległości, w tym dnia bez wpisów?
- Czy i gdzie pozostaje wymaganie oznaczania wcześniej rozliczonych dni, skoro autor odrzucił zaproponowany przepływ S-03? Nie zakładać przywrócenia odrzuconego rozwiązania.
- Konieczne są szczegółowe badanie aktualnych ścieżek serwisowych, migracji i obsługi awarii oraz lokalne testy rzeczywistej aplikacji.
