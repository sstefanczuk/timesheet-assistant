---
title: "Potwierdzenie dotyczy aktualnej wersji dnia — plan refaktoru agregatu Workday"
created: 2026-12-20
type: refactor-plan
---

## 0. Odkrycie — stan 00f5eb7

Użytkownik zapisuje pracę raz, przygotowuje dwa różne zestawienia i sam potwierdza ich przeniesienie. Aplikacja nie wie, co rzeczywiście trafiło do systemów zewnętrznych. Może natomiast zagwarantować, **której wersji danych dotyczy deklaracja użytkownika** (README.md:5; PRD:20,32,144,145).

Windows, .NET 10 MAUI Blazor Hybrid, Razor → lokalne usługi C# i modele Core → porty → SQLite. Nie ma serwera HTTP. Razor korzysta również bezpośrednio z portu statusów. Testy: xUnit i Playwright .NET na WebView2 (context/foundation/tech-stack.md:32,36; src/TimesheetAssistant/MauiProgram.cs:31,40,47; P:11).

Klucz cytowań (numery po dwukropku to linie, przecinki oddzielają kolejne linie tego samego pliku):

- PRD = context/foundation/prd.md.
- W src/TimesheetAssistant.Core/Features/Workdays/: D = WorkdayService.cs, T = TransferStatus.cs, S = WorkdaySummary.cs, V = WorkEntryValidator.cs, O = OutstandingDays.cs, H = WorkEntryHistoryService.cs.
- W src/TimesheetAssistant/Features/Workdays/: P = WorkdayPage.razor, B = SqliteWorkEntryStore.cs, E = EntryDraft.cs.

## 1–2. Identyfikacja i klasyfikacja

Rdzeniowość: 3 = bezpośrednio decyduje o poprawnym rozliczeniu (PRD:32,33), 2 = chroni dane lub kompletność procesu (PRD:41,42), 1 = ułatwia ponowne użycie. Rozproszenie to minimum potwierdzone poniższymi odwołaniami do plików produkcyjnych; U = UI, A = usługa aplikacyjna, D = model/polityka Core, B = baza. Liczę również miejsca konsumujące regułę, nie tylko strażników.

| Reguła i źródło | Rdzeń | Pliki / warstwy | Egzekucja dzisiaj |
|---|---:|---|---|
| Wpis nie jest przyszły, potrzebuje ID Jiry, tytułu i parsowalnego czasu; powtórzenie ticketu nie scala wpisów (PRD:93; ograniczenie daty z kodu) | 2 | 3 / D A B | Walidacja w V:16,21,26,31 i D:167,171; osobny insert B:804,830. Nie jest to kontrakt samego portu zapisu. |
| Niedomiar i nadmiar można zapisać; finał tylko dla jednej daty i 432 min (PRD:97,134) | 3 | 4 / U A D B | Egzekwowane dla tworzenia podsumowania S:23,30,37; P:83,463; zapis D:179,181; kontrola potwierdzenia B:512. |
| Zwykły dzień: Jira bez zmian, MyWork 480, +48 raz dla najdłuższego wpisu, remis według kolejności utworzenia (PRD:130,132) | 3 | 2 / D B | Egzekwowane przez fabrykę S:15,42,44,47,55,59; trwały porządek B:145,670. |
| Nieobecność zastępuje pracę po ostrzeżeniu i zgodzie; jeden specjalny wpis 432, bez MyWork i zwykłego CRUD (PRD:84,136) | 3 | 4 / U A D B | Częściowo: zgoda tylko P:166,169,722; D:229,237 nie wymaga dowodu zgody. Kontrola stanu i wyboru B:561,569,581,684; zapis B:597,611,623,624; blokady D:174,210; S:71,81. |
| **Potwierdzenie dotyczy bieżącej treści dnia; każda mutacja unieważnia oba wymagane potwierdzenia, N/A pozostaje N/A** (PRD:41,108,109) | **3** | **5 / U A D B** | Reset atomowy B:240,830,865,892,623,653, lecz stare polecenie może go odwrócić: P:536 → T:21 → B:510,521. D:38 i S:7 nie przenoszą wersji. |
| Systemy potwierdza się i cofa osobno; rozliczenie wymaga wszystkich właściwych potwierdzeń (PRD:106) | 3 | 3 / U D B | T:13, B:273,500,520 i P:549,906 działają dla poprawnych flag. B:521 zapisuje także cofnięcie bez wcześniejszego potwierdzenia. |
| Zaległość obejmuje wcześniejsze nierozliczone dni robocze, także starsze, nie dzisiaj (PRD:42,78,80) | 2 | 4 / U D B | Podział odpowiedzialności O:15,17,24; B:213,231; T:13; P:546,906. Zależy od wiarygodności statusów. |
| Szablon daje kopię wartości, nie żywe powiązanie (PRD:91) | 1 | 3 / U B | Egzekwowane przez kopiowanie P:379, E:16,17,18,19 i osobne pola B:12. |
| Historia nie wygasa, starsze dane są dobierane według dni z wpisami (PRD:95,110,121) | 2 | 2 / A B | Odczyt stronicowany H:39,49, B:686,709; brak retencji to polityka, nie gwarancja samego odczytu. |

**Wybór #1.** Bez aktualności można ukryć zwykły dzień jako rozliczony mimo przeniesienia innych danych. Dotyczy obu systemów i całego tygodniowego kryterium sukcesu, nie tylko wyjątkowej konwersji na urlop. W przeciwieństwie do przeliczenia minut oraz kontroli oczekiwanego stanu przy konwersji, tutaj żaden poziom nie porównuje wersji. PRD wymaga resetu; odrzucenie spóźnionego potwierdzenia jest wyprowadzoną gwarancją tego resetu, nie literalnym wymaganiem użycia licznika. Nie utożsamiamy kompletności z rozliczeniem (context/domain/glossary.md:28).

## 3. Diagnoza i mapa przed → po

Kontrprzykład na poziomie portu, nie raport z reprodukcji w oknie: otwórz A = 60 + 372, zmień opis drugiego wpisu na B bez zmiany czasu. Reset usuwa status. Wyślij oba potwierdzenia z A. Dla B suma nadal wynosi 432, więc oba zapisy mogą przejść, a dzień zniknąć z zaległości. Nie potrzeba równoległych procesów: wystarczy sekwencja wywołań. Modal i blokada zajętości ograniczają ryzyko w obecnym UI.

| Miejsce | Przed | Po |
|---|---|---|
| D:38,146,153; B:550,551,659,670; S:7,62 | Migawka ma wpisy i typ, zestawienie nie identyfikuje rewizji. | Jeden odczyt dnia, statusu i rewizji; niemutowalny widok z tokenem. |
| P:82,245,250,256,433,463,473,481,524,536 | Tylko UI wiąże kliknięcie z otwartym dialogiem i wybiera kierunek na podstawie flagi. Dwa odczyty; wysyła datę, system i bool. | Jedno otwarcie przez usługę; jawne Confirm/Undo z tokenem dokładnie wyświetlonego widoku. |
| T:9,13,16,21; src/TimesheetAssistant/MauiProgram.cs:40 | Publiczny zapis bez treści lub rewizji; IsSettled ufa flagom. | Usunąć mutator z portu i DI; pozostawić projekcję odczytu, status tworzony z legalnego stanu roota. |
| B:155,267,273,284,487,500,506,510,521,525 | CHECK ogranicza bity; N/A wyprowadzane z typu. Suma tylko przy potwierdzaniu, brak sprawdzenia poprzedniej flagi; upsert przyjmuje nawet Undo dla pustego dnia. | Adapter koduje N/A jak dotąd, zapisuje wynik roota, nie rozstrzyga legalności. |
| D:164,180,181,196,202,215,223; B:808,830,831,840,865,868,876,892,895 | CRUD osobnymi ścieżkami, migawka składana ręcznie; każda ścieżka pamięta o resecie. | Trzy metody roota, jedna zmiana treści, zapis delty i zwrot widoku po commit. |
| D:229,240,278,280; B:560,623,624,632,653,654,684 | Zmiana typu ma własną kontrolę migawki, reset i ponowny odczyt. | Zachować zgodę i kontrolę wybranego zadania, wspólny mechanizm zmiany treści i wersji. |
| B:231,238,240; P:87,88,508,549,554,904,906 | Reset zaszyty w EntryChanged; brak rekordu oznacza Pending; UI aktualizuje zaległości. | Zachować aktualizację początku historii; reset wyłącznie w root. Lista i odznaki konsumują tę samą projekcję, uwzględniając typ. |

**Błędy.** Nie znaleziono catch, który ignoruje błąd zapisu i kontynuuje go: B:918,921 opakowuje wyjątek, P:562,565 przerywa, podobnie P:465,468 przy błędzie fabryki. Gubiona jest **przyczyna**: B:502,514 zwracają to samo false, P:538 zawsze obwinia sumę. Nieaktualna treść i bezprzedmiotowe cofnięcie przechodzą bez błędu. Ponadto po B:525 odczyt P:542 może zawieść i P:564 zgłosi porażkę już zatwierdzonej operacji. Nie ponawiać wtedy zapisu automatycznie.

## 4. Projekt — jedna granica spójności

Root **Workday**, tożsamość DateOnly w lokalnym profilu. Posiada typ, prywatne uporządkowane wpisy, statusy i Revision. Nie obejmuje katalogu, szablonów ani listy dni. Wersjonujemy cały stan, również zmianę flagi: po pierwszym potwierdzeniu dialog przyjmuje z odpowiedzi nowy token, nie zmieniając treści. Konflikt wymaga ponownego odczytu, nigdy podmiany tokenu pod starym widokiem. Poniżej pseudokod, nie implementacja.

~~~text
Workday.Restore(date, type, entries, status, revision) -> Workday
  require jedna data, unikalne ID, poprawny typ i zgodność N/A z typem
  require dla OOO jeden wpis 432; dla potwierdzonych poprawne zestawienie
  inaczej throw InvalidWorkdayState

Workday.OpenSummary() -> SummaryView
  return (SummaryPolicy.Create(date, type, entries), status, revision)
  // wspólna czysta kalkulacja z S; brak gotowości -> SummaryUnavailable

Workday.Confirm(system: TransferSystem, expected: Revision) -> void
Workday.Undo(system: TransferSystem, expected: Revision) -> void
  require expected == revision else throw StaleWorkday
  require system in {Jira, MyWork} else throw UnknownTransferSystem
  require status[system] != N/A else throw TransferNotApplicable
  require status[system] == (Confirm ? Pending : Confirmed)
      else throw InvalidTransferTransition
  if Confirm: OpenSummary()  // dokładnie te same warunki, bez drugiego SUM
  replace status[system] only; advance revision

Workday.Add(values, expected); Update(id, values, expected); Delete(id, expected)
Workday.MarkOutOfOffice(selectedItem, consent, expected); ReturnToOrdinary(expected)
  require current revision, legal source type, valid date
  require valid values for Add/Update; owned ID for Update/Delete
  require valid selected item and explicit consent for replacing work
  // odpowiednio InvalidWorkdayChange, EntryNotFound, ReplacementNotConfirmed
  next = prepare validated entries and type without mutating current state
  ApplyContentChange(next)  // prywatne, także przy edycji z identyczną sumą

private ApplyContentChange(next)
  replace entries and type
  status = (Pending, next.type == Ordinary ? Pending : N/A)
  advance revision
~~~

Każdy udany zapis edycji resetuje status, nawet przy identycznych wartościach jak dziś. Duplikat i szablon trafiają do Add. Walidatory i kalkulator pozostają czystymi funkcjami; tylko root autoryzuje przejście. Błąd przed mutacją, brak publicznych setterów i mutowalnych kolekcji. Odrzucenie powtórnego Confirm/Undo to proponowane zaostrzenie kontraktu, nie zmiana treści PRD.

### Repozytorium i atomowość

Dodać tabelę workday_revision(work_date PRIMARY KEY, revision INTEGER NOT NULL), nie wiązać życia licznika z usuwanym transfer_status. Migracja z wersji 5 (B:160) w transakcji; brak wiersza = 0 także dla zastanych dni, zachować legalne flagi. Nie usuwać rewizji po skasowaniu ostatniego wpisu ani przy zmianie typu (A→B→A). Niespójnych danych nie naprawiać po cichu; zatrzymać odczyt z diagnostyką daty. Nie da się historycznie dowieść, jaki widok potwierdzono przed migracją.

~~~text
IWorkdayRepository.Load(date, tx) -> Workday
IWorkdayRepository.Save(day, originalRevision, tx) -> WorkdayView

Execute(command):
  begin immediate transaction on one SQLite connection
  try:
    day = repo.Load(command.date, tx)  // wpisy, typ, flagi, rewizja
    original = day.Revision
    resolve selected item in tx if needed
    dispatch command to day with command.expected
    view = repo.Save(day, original, tx)
    commit
    return Success(view)
  on error: rollback if active; discard instance; rethrow
~~~

Save tworzy brakujący licznik z 0, aktualizuje go warunkowo WHERE revision = original dla tej daty (dokładnie jeden wiersz albo StaleWorkday), zapisuje deltę wpisów, typ, początek ewidencji i wynikowe flagi w tej samej transakcji. Zachować ID i creation_order przy edycji, przy dodaniu odebrać kolejność z SQLite przed zbudowaniem widoku. Nie wywoływać starych metod otwierających własne transakcje. Odczyt dialogu w jednej transakcji odczytowej; listy mogą pozostać zapytaniami projekcyjnymi bez prawa zapisu.

**Cienki adapter:** Razor parsuje datę, system, intencję i token → WorkdayService.Execute → powyższa transakcja → po wycofaniu mapowanie wyjątków na typowany wynik. StaleWorkday → zamknąć nieaktualny podgląd i wymagać przeglądu; SummaryUnavailable → pokazać sumę; TransferNotApplicable / InvalidTransferTransition / UnknownTransferSystem → odmowa z właściwą przyczyną; pozostałe błędy domenowe → walidacja lub blokada uszkodzonego dnia; awaria SQLite → Storage. Po sukcesie użyć zwróconego widoku; awarię odświeżenia listy pokazać osobno. Bez nowego HTTP, bez wnioskowania o sukcesie z kliknięcia.

## 5. Kolejność wdrożenia i dowody

1. **Charakteryzacja, test-first.** Utrwalić działające przeliczenia, N/A, reset i niezależność systemów. Dodać czerwony test kontraktu: po edycji opisu przy 432 stary Confirm ma rzucić StaleWorkday, obie flagi pozostają Pending. Nie utrwalać dzisiejszego błędu jako oczekiwanego sukcesu.
2. **Core, test-first, czysty xUnit.** Wprowadzić root i wspólną politykę zestawienia. Przetestować 0/431/433 (zapis dozwolony, finał i Confirm nie), 432 (obie kolejności potwierdzania, niezależne Undo, ponowne legalne Confirm), remis oraz 120+120+192 → 120+120+240. OOO: tylko Jira, MyWork Confirm i Undo odrzucone. Nieznany system, podwójne Confirm, Undo z Pending, obce ID, brak zgody, wadliwe odtworzenie → nazwany błąd, niezmieniony stan i wersja.
3. **Komendy i persystencja, test-first.** Fake repo: konflikt, brak Save po odmowie, brak publikacji po awarii. Każde Add/Update/Delete i obie zmiany typu po częściowym i pełnym potwierdzeniu; stary Undo, A→B→A, dwa polecenia z tym samym tokenem (tylko jedno wygrywa), inna data bez zmian. W izolowanych UiTests przygotować bazę v5, sprawdzić restart, zachowanie kolejności i flag, wymusić awarię zapisu statusu po zmianie wpisu i po restarcie sprawdzić rollback wpisów, typu, statusu, wersji i początku historii. Bez prawdziwej bazy w UnitTests.
4. **Przełączenie pionowe.** W jednym wdrożeniu przełączyć wszystkie mutacje, dialog, DI i odczyty; usunąć stare porty zapisu i reset SQL jako decyzję. Nie wypuszczać okresu z dwoma sposobami zapisu. Test-first dla mapowania błędów; w realnym UI potwierdzić zniknięcie i powrót zaległości, reset po edycji opisu, N/A, restart i osobny komunikat po awarii odświeżenia. Nie wymuszać wyścigu przez modal — sekwencję starej komendy sprawdzić w Core.
5. **Brama odbioru.** Build rozwiązania → UnitTests → publikacja Release → wskazać EXE przez TIMESHEET_ASSISTANT_TEST_APP → UiTests z filtrem Category=Smoke i TRX (co najmniej jeden wykonany), następnie celowane scenariusze powyżej. Pełny zestaw tylko na żądanie. Zapisać wyniki i blokady osobno. Audyt końcowy: brak bezpośrednich zapisów flag z Razor, brak alternatywnego CRUD omijającego rewizję.

### Nazwy kontraktowe

Nie znaleziono osobnego rejestru kontraktów. Istnieje słownik (context/domain/glossary.md:7,28). Po wdrożeniu dopisać tam **Workday** (root, nie migawka), **Revision** (wersja całego dnia), **SummaryView** (widok z wersją), **IWorkdayRepository** (jedyna ścieżka zapisu), **Confirm / Undo** oraz **StaleWorkday**, **InvalidTransferTransition**, **TransferNotApplicable**, **SummaryUnavailable**. Zachować rozróżnienie pełnego i rozliczonego dnia.
