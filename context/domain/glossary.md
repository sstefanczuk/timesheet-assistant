# Słownik agentów

## Ewidencja

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Dzień pracy | Wpisy jednej daty i jej typ | WorkdaySnapshot | ticket
Wpis czasu | Osobne wykonanie pracy, nawet dla tego samego ID Jiry | WorkEntry | zadanie katalogowe
Czas wpisu | Liczba minut jednego wykonania | DurationMinutes | bilans dnia
Bilans | Suma, niedobór i nadwyżka względem 432 minut | WorkdayTotals | status transferu
Dzień zwykły | Pełny wymaga dwóch rozliczeń | Ordinary | dzień potwierdzony
Święto lub urlop | Jedna nieobecność rozliczana tylko w Jirze | OutOfOffice | dwa osobne typy

## Zestawienia

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Zestawienie Jiry | Wiersze z czasami zapisanymi przez autora | JiraSummaryRow | wysyłka
Zestawienie MyWork | Opis i czas do ręcznego przeniesienia | MyWorkSummaryRow | czas źródłowy
Doliczenie | 48 minut tylko dla jednego wiersza MyWork | MyWorkAdjustmentMinutes | zaokrąglenie
Kolejność zapisu | Rozstrzyga remis długości wpisów | CreationOrder | kolejność edycji

## Rozliczenie

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Potwierdzenie | Odwracalna deklaracja użytkownika dla systemu i daty | TransferStatus | odpowiedź API
Rozliczony | Potwierdzono wszystkie wymagane systemy | IsSettled | pełne 432 minuty
Nie dotyczy | MyWork niewymagany, nie oczekuje na potwierdzenie | MyWork = null | false
Zaległość | Śledzony wcześniejszy dzień roboczy bez kompletu potwierdzeń | OutstandingDays | niedobór minut

## Historia i wprowadzanie

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Dzisiaj | Lokalna data w toku, poza zaległościami | Today | zaległość
Historia | Zapisane dni dostępne do jawnego usunięcia wpisów | WorkEntryHistoryService | lista zaległości
Duplikowanie | Przygotowanie nowego wpisu z istniejącego | OpenDuplicateAsync | przeniesienie oryginału
Szablon | Nazwany zestaw wartości do ponownego użycia | EntryTemplate | żywe powiązanie

## Katalog i integracja

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Zadanie Jiry | Lokalna pozycja z ID Jiry i tytułem | JiraWorkItem | wpis czasu
Wybór dla nieobecności | Wskazanie specjalnego zadania do skopiowania | SelectOutOfOfficeWorkItemAsync | historyczny wpis
Sugestie z Jiry | Opcjonalne pobieranie z systemu klienta | BRAK w kodzie | lokalny katalog

## Infrastruktura

Termin | Znaczenie | Nazwa w kodzie | Nie nazywaj
---|---|---|---
Magazyn lokalny | Trwałe dane na urządzeniu autora | SqliteWorkEntryStore | chmura
