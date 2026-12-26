---
date: 2026-12-13T06:25:20+01:00
researcher: Codex
git_commit: ad7efdc2b7c817389070e7907cc3fc8fa1fce423
branch: docs/add-pending-changes
repository: 10xDevs-project
topic: "F-01: alternatywne podejścia do desktopowych testów UI w CI"
tags: [research, ci, windows, webview2, ui-testing]
status: complete
last_updated: 2026-12-13
last_updated_by: Codex
---

# F-01: analiza podejść do testów desktopowych w CI

## Pytanie i zakres

Jak zapewnić automatyczny test rzeczywistej aplikacji Windows w pipeline, rozważając rozwiązania od podstaw, a nie zakładając powrotu do poprzedniego workflow? Badanie porównuje środowiska, narzędzia i sposoby organizacji bramki. To propozycje do decyzji, nie plan wdrożenia ani potwierdzenie wykonalności.

## Wniosek do dyskusji

Najbardziej obiecujący nowy kierunek to **odizolowana maszyna Windows z interaktywną sesją i agentem CI**, przy pierwszej próbie z istniejącym scenariuszem zapis–restart–odczyt. Warto zbadać zarówno usługę z gotowym interaktywnym desktopem, jak i własną odtwarzaną maszynę wirtualną; dostępność i koszt konkretnej usługi pozostają do sprawdzenia. Jest to hipoteza do ograniczonego eksperymentu, nie stwierdzenie, że przyczyną wcześniejszej awarii był brak sesji interaktywnej. Alternatywa o najmniejszym koszcie utrzymania to ponowna próba hostowanego Windows na możliwie prostym, niezależnym przykładzie; jej szansa powodzenia w tym projekcie jest nieznana.

Nie rekomenduję na tym etapie przepisywania całego zestawu na Appium ani zastępowania desktopu przeglądarką. Zmiana narzędzia i zmiana środowiska rozwiązują różne problemy; browser harness i testy komponentów są wartościowym uzupełnieniem, lecz nie realizują obecnego wyniku F-01.

## Co musi wykazać rozwiązanie

- Roadmapa definiuje F-01 jako uruchomienie rzeczywistej aplikacji i interakcję z UI na odizolowanych danych w CI; przewiduje również udany test oraz kontrolowaną awarię blokującą wydanie ([roadmap](../../foundation/roadmap.md#f-01-sprawdzalna-ścieżka-uruchomienia-aplikacji), [zasady weryfikacji](../../foundation/roadmap.md#verification-during-product-development)).
- Aktualny smoke zapisuje wpis, zamyka aplikację, uruchamia ją ponownie i sprawdza wpis ([WorkdaySmokeTests.cs](../../../src/TimesheetAssistant.UiTests/Features/Workdays/WorkdaySmokeTests.cs)). To użyteczny kandydat na pierwszy test bramki; dobór szerszych scenariuszy jest osobną decyzją.
- Obecny pipeline buduje na `windows-2025`, uruchamia testy jednostkowe, pakuje i przekazuje artefakt do joba wydania; wymagany `build` uwzględnia też ścieżkę zmian dokumentacyjnych ([windows.yml](../../../.github/workflows/windows.yml)). Projekt bramki musi jawnie obsłużyć tę ścieżkę i zależności wydania.
- Dla sukcesu trzeba powiązać test z dokładnym commitem i paczką przeznaczoną do wydania, wymagać niezerowej liczby wykonanych testów, poprawnego wyniku procesu i raportu oraz zachować diagnostykę przy błędzie. Dowód negatywny musi dotrzeć do celowo zepsutego **asercyjnego** sprawdzenia i pokazać brak wydania, nie tylko błąd startu.

## Niezależne wymiary wyboru

### Środowisko CI

| Opcja | Zalety | Koszt, ryzyko i niewiadome | Ocena wobec F-01 |
| --- | --- | --- | --- |
| GitHub-hosted Windows, prosty osobny test | Brak stałej maszyny; istniejący ekosystem GitHub; czyste środowisko zadania | Uruchomienie WebView2 i dostępność sesji dla tego EXE nie są potwierdzone. Wcześniejsza próba tego projektu nie dotarła do strony. Obraz runnera może się zmieniać | Możliwa, ale wymaga nowego małego dowodu; nie zakładać sukcesu |
| Dedykowana VM lub fizyczny Windows z agentem w zalogowanej sesji | Kontrola sesji, runtime i konfiguracji; działa z istniejącym EXE i testami | Utrzymanie, dostępność, aktualizacje, koszt, sesja po restarcie i RDP; ryzyko uruchamiania obcego kodu | Obiecująca, jeśli izolacja i dostępność zostaną zaakceptowane |
| Usługa zarządzanych desktopów / VM z agentem | Potencjalnie mniej obsługi sprzętu, powtarzalny obraz | Trzeba zweryfikować faktyczne wsparcie dla interaktywnej sesji Windows, MAUI/WebView2, model uruchamiania, koszty, limity i integrację z GitHub; nie każda usługa testowania urządzeń obsługuje Windows desktop | Obiecująca tylko po potwierdzeniu konkretnego dostawcy i próbie |
| Azure Pipelines jako platforma CI | Udokumentowana konfiguracja interaktywnego agenta; można przekazać wynik do GitHuba | Dodatkowy system i integracja bramki; sam Azure nie usuwa potrzeby odpowiedniego środowiska | Możliwa przy własnym interaktywnym agencie; osobna decyzja o platformie |
| Wyłącznie lokalne UI + CI jednostkowe/przeglądarkowe | Najprostsze w utrzymaniu CI | Brak automatycznej weryfikacji realnego desktopu w CI; zależność od człowieka | Nie spełnia obecnego F-01; wymagałoby zmiany kryteriów |

Microsoft dla Azure Pipelines rozróżnia testy w widocznym UI i headless: w tym produkcie dokumentuje interaktywny proces z autologowaniem dla własnych agentów desktopowych, a także ryzyko zablokowania sesji po rozłączeniu RDP. Dokument deklaruje brak wsparcia widocznego UI na agentach hostowanych Azure; **nie jest to dowód**, że GitHub-hosted Windows działa identycznie albo że Playwright/CDP zawsze potrzebuje aktywnego pulpitu. [Microsoft: UI testing considerations](https://learn.microsoft.com/en-us/azure/devops/pipelines/test/ui-testing-considerations?view=azure-devops).

GitHub ostrzega, że trwały self-hosted runner może zostać przejęty przez niezaufany kod i odradza jego użycie dla publicznych repozytoriów. Przy takim wariancie potrzebne są izolacja od prywatnych danych i sieci, minimalne uprawnienia, kontrola źródła uruchamianego kodu oraz najlepiej jednorazowa albo odtwarzana maszyna. Samo odtworzenie nie usuwa potrzeby ochrony sekretów podczas zadania. [GitHub: secure use](https://docs.github.com/en/actions/reference/security/secure-use).

### Narzędzie interakcji

| Narzędzie | Co daje | Granica i praca do potwierdzenia |
| --- | --- | --- |
| Playwright + CDP do WebView2 | Sterowanie rzeczywistym DOM w aplikacji; istniejący zestaw i scenariusz restartu można wykorzystać | Wymaga działającego WebView2 i połączenia CDP; nie pokrywa całej natywnej powłoki. [Oficjalny przykład WebView2](https://playwright.dev/dotnet/docs/webview2) opisuje ten model, nie gwarantuje działania na danym runnerze. |
| Appium Windows Driver / WinAppDriver | Sterowanie przez Windows UI Automation; przydatne dla natywnych elementów okna | Dodatkowy serwer i zależności; trzeba sprawdzić dostępność pól HTML w drzewie dostępności oraz interakcję z nimi w tym EXE. Microsoft opisuje Appium dla MAUI, a Windows driver używa WinAppDriver; według dokumentacji WinAppDriver nie jest aktywnie rozwijany. [MAUI Appium](https://github.com/dotnet/docs-maui/blob/main/docs/deployment/ui-testing.md), [Windows testing](https://learn.microsoft.com/en-us/windows/apps/develop/testing/). |
| FlaUI / UI Automation | Sterowanie natywnymi elementami bez serwera Appium, biblioteka .NET | Wymaga osobnego sprawdzenia dostępu do zawartości WebView2; migracja selektorów i scenariuszy kosztuje. [FlaUI](https://github.com/FlaUI/FlaUI). |
| Playwright na osobnym hoście Blazor | Szybkie testy wielu interakcji w zwykłej przeglądarce | Nowy host i ewentualne zamienniki usług; nie dowodzi działania EXE, WebView2 ani realnej integracji Windows. Dodatek, nie zamiennik F-01. |
| bUnit i testy jednostkowe | Szybka kontrola komponentów i logiki | Bez uruchomienia aplikacji, prawdziwego WebView2 i procesu desktopowego; dodatek, nie bramka F-01. [bUnit](https://bunit.dev/). |

Istniejący fixture ustawia profil i argumenty WebView2 dla procesu oraz łączy Playwright przez CDP ([DesktopAppFixture.cs](../../../src/TimesheetAssistant.UiTests/DesktopAppFixture.cs#L150)). Appium albo FlaUI może ominąć potrzebę sterowania DOM przez CDP, ale nadal potrzebuje uruchomionego WebView2; nie ma dowodu, że sama zmiana sterownika usuwa obserwowaną awarię.

## Jak robią to inni — sprawdzone punkty odniesienia

- [Playwright .NET: WebView2](https://playwright.dev/dotnet/docs/webview2) przedstawia uruchomienie aplikacji, odrębny katalog danych i połączenie z WebView2 przez CDP. To przykład automatyzacji, nie gotowy dowód działania w GitHub Actions.
- Repozytorium [.NET MAUI: UI Testing Guide](https://github.com/dotnet/maui/blob/main/docs/UITesting-Guide.md) dokumentuje zestaw oparty na Appium i Windows App Driver. To przykład testowania MAUI, nie dowód, że konkretny BlazorWebView w tej aplikacji jest dostępny przez UI Automation ani że działa na hostowanym runnerze.
- [Azure Pipelines: UI testing considerations](https://learn.microsoft.com/en-us/azure/devops/pipelines/test/ui-testing-considerations?view=azure-devops) opisuje desktopowe testy na własnym interaktywnym agencie i ograniczenia sesji. Zasada dotyczy opisanego tam rozwiązania; konfigurację GitHub runnera trzeba zweryfikować osobno.

Nie znaleziono w przejrzanych źródłach potwierdzonego, kompletnego przykładu produkcyjnego GitHub-hosted CI dla identycznego stosu MAUI Blazor Hybrid + WebView2 + rzeczywisty niepakowany EXE. Nie należy traktować ogólnych przykładów Playwright w CI jako takiego dowodu.

## Historia jako dane, nie założenie

Wcześniejszy hostowany przebieg zakończył się przed połączeniem ze stroną; raport wskazuje zakończenie procesów WebView2 i brak ustalonej przyczyny. To ogranicza pewność wariantu hostowanego, ale nie rozstrzyga, czy zawiodła sesja, runtime, konfiguracja procesu czy inna zależność ([README testów](../../../src/TimesheetAssistant.UiTests/README.md#deferred-ci-release-gate), [diagnoza](../diagnose-webview2-native-crash/diagnosis.md)). Nie przeprowadzono nowych uruchomień w ramach tej analizy.

## Proponowany sposób rozstrzygnięcia

1. Wybrać preferencję: brak stałej infrastruktury i ryzyko eksperymentu na runnerze hostowanym **albo** koszt/utrzymanie odizolowanej maszyny z kontrolowaną sesją. Równolegle zdecydować, czy bramka ma obowiązywać na PR, przed wydaniem, czy w obu miejscach; obecne wymaganie blokowania wydania pozostaje wiążące.
2. Zaprojektować mały, ograniczony czasowo eksperyment w wybranym środowisku: dokładny Release EXE, runtime i zwykłe konto; uruchomienie, rzeczywisty zapis przez UI, zamknięcie, ponowny start i odczyt na izolowanych danych. Najpierw wykorzystać istniejący smoke, a w razie potrzeby mały niezależny probe do rozdzielenia startu aplikacji od sterowania UI. Nie zakładać, że próba jest bezpłatna ani że należy uruchamiać ją bez uzgodnienia.
3. W tym samym modelu wykazać celową awarię asercji, niezerowy wynik i brak wydania, a także artefakty diagnostyczne oraz poprawne sprzątanie. Przy przekazywaniu paczki między jobami powiązać ją z commitem i sprawdzić sumę; brak testu lub raportu ma zamknąć bramkę, nie dać zielony wynik.
4. Jeśli środowisko uruchamia aplikację, lecz CDP nie działa, dopiero wtedy porównać minimalny scenariusz UI Automation z Playwright. Jeśli nie uruchamia się WebView2, zmiana frameworka sterującego nie stanowi jeszcze dowodu rozwiązania.
5. Po wyborze zaktualizować istniejący plan F-01 i zaplanować kontrolę kosztu, czasu, dostępności, ochrony przed niezaufanym kodem, ścieżki docs-only oraz scenariuszy produktu. Testy komponentów lub browser harness można rozważyć osobno pod kątem szybkości.

## Otwarte decyzje i ograniczenia

- Czy dopuszczalny jest koszt oraz obsługa dedykowanej maszyny, czy priorytetem jest wyłącznie infrastruktura hostowana?
- Jaki zakres testów ma blokować PR i wydanie? Smoke zapis–restart–odczyt jest propozycją minimum, nie dowodem pokrycia wszystkich przepływów.
- Jak zabezpieczyć uruchamianie kodu z PR i czy wymagana jest maszyna jednorazowa? Czy konto i sieć są całkowicie odseparowane od danych autora?
- Który dostawca faktycznie oferuje potrzebny desktop, ile kosztuje przy przewidywanej liczbie uruchomień i czy dostępne są wymagane obrazy/licencje? Nie porównywano ofert ani cen.
- Czy w konkretnym środowisku CDP działa niezawodnie; czy UI Automation widzi kontrolki WebView2; czy rozłączenie pulpitu wpływa na test? Wymaga to eksperymentu po wyborze kierunku.

Badanie nie zmienia statusu F-01, nie uruchamia CI, nie wybiera dostawcy ani nie dowodzi, że którakolwiek opcja działa. Przed zamknięciem M-1 nadal wymagane są uzgodnione dowody.
