# S-03: Puste dni w tabeli wpisów — Plan Brief

> Full plan: `context/changes/track-outstanding-days/plan.md`

## What & Why

S-03 uzupełnia istniejącą tabelę o dni robocze bez wpisów, aby całkowicie pominięty dzień nie znikał z widoku. Użytkownik może go uzupełnić w istniejącym formularzu.

## Starting Point

Obecna tabela pokazuje tylko dni z wpisami oraz kompletność ich sumy.

## Desired End State

Pusty zaległy dzień otrzyma zwykłe podsumowanie i wiersz „No entries”; wcześniejsze oznaczenia oraz granica śledzenia przetrwają restart.

## Key Decisions Made

| Decyzja | Wybór | Powód |
| --- | --- | --- |
| Miejsce | Istniejąca tabela | Jedno miejsce do przeglądania dni. |
| Pusty dzień | Podsumowanie i „No entries” | Zachowanie obecnego układu. |
| Historia | Od wcześniejszej z dat: najstarszy wpis lub początek poprzedniego tygodnia | Starsze zaległości nie znikają z upływem czasu. |
| Zakres śledzenia | Trwała granica cofa się, gdy pojawi się starszy wpis | Puste dni pozostają widoczne bez ręcznego oznaczania. |
| Dane istniejące | Bez migracji; rozpoczęcie od pustej bazy | Aplikacja nie jest jeszcze produkcyjna. |
| Przeniesienie do systemów | Osobno w S-04 | S-03 dotyczy widoczności i wyboru dni. |
| Organizacja | Jedna faza z weryfikacją na końcu | Odpowiada oczekiwanemu zakresowi pracy. |

## Scope

**In scope:** Trwały stan zaległości, puste dni w tabeli i dodanie wpisu dla wybranej daty.

**Out of scope:** Statusy Jiry/MyWork, ich cofanie i migracja danych.

## Architecture / Approach

Logika dni należy do Core, stan do lokalnego SQLite, a widok rozszerza istniejącą tabelę. Brak pliku bazy powoduje automatyczne utworzenie schematu v2 w pliku tymczasowym i bezpieczne opublikowanie go jako `timesheet.db`. Istniejąca baza v1 nie jest modyfikowana: aplikacja pokazuje instrukcję ręcznego przeniesienia lub usunięcia pliku przed ponownym uruchomieniem.

## Phases at a Glance

| Faza | Rezultat | Główne ryzyko |
| --- | --- | --- |
| 1. Implementacja i weryfikacja | Kompletne S-03 z testami i lokalnym odbiorem | Utrata widoczności starszych dni lub niespójny stan po zmianie wpisu. |

**Prerequisites:** Windows, .NET 10 i lokalna ścieżka testów desktopowych.

**Estimated effort:** Jedna faza; czas zależy od lokalnej publikacji i odbioru.

## Open Risks & Assumptions

- Starej bazy nie migrujemy ani nie usuwamy automatycznie; rozpoczęcie od zera wymaga pustego katalogu danych.
- Starsze dni pozostają dostępne po upływie czasu; S-04 dostarczy osobne potwierdzenia systemów.

## Success Criteria (Summary)

- Puste dni robocze są widoczne w tabeli i można rozpocząć ich uzupełnianie.
- Stan i starsze zaległości pozostają poprawne po restarcie i przesunięciu tygodnia.
- Testy jednostkowe i rzeczywistej aplikacji przechodzą, a autor potwierdza interfejs.

## References

- `context/foundation/roadmap.md` — S-03 i S-04.
- `context/foundation/prd.md` — FR-001 i FR-002.
