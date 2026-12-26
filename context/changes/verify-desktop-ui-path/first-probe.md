# F-01 — krok 1: niezależna próba WebView2

Data: 2026-12-13. Kierunek wybrany przez autora: GitHub-hosted Windows.
Status: przygotowanie eksperymentu; brak wykonania i brak decyzji o bramce.

## Pytanie

Czy na `windows-2025` nowy, minimalny proces WinForms potrafi zainicjalizować WebView2 i wyrenderować lokalny HTML? To oddziela podstawowe działanie środowiska od MAUI, aplikacji Timesheet Assistant, jej launchera i Playwrighta. Wynik nie wyjaśni sam wcześniejszej awarii ani nie potwierdzi F-01.

## Przebieg pojedynczego eksperymentu

1. Zbudować mały program WinForms z kontrolką WebView2, bez MAUI i kodu produkcyjnego. Użyć osobnego katalogu danych pod `RUNNER_TEMP`; załadować statyczny HTML przez `NavigateToString`, bez sieci, CDP i profilu użytkownika aplikacji.
2. Program ma zapisać osobne etapy: start procesu, wynik `CoreWebView2InitializationCompleted`, wynik `NavigationCompleted` oraz wynik `ExecuteScriptAsync` odczytujący znany tekst z DOM. Na sukces wymagane są oba zdarzenia sukcesu i dokładna zgodność tekstu; sam żywy proces lub zainstalowany runtime nie wystarcza.
3. Błędy inicjalizacji, nawigacji, niezgodność tekstu, nieoczekiwane zakończenie i limit czasu mają dać niezerowy kod wyjścia. Czas uruchomienia ma być ograniczony, a kod i wynik zapisane w logu. Zamknięcie okna, procesów potomnych i profilu pozostaje obowiązkiem próby.
4. Izolowany workflow uruchamiany wyłącznie ręcznie na dokładnie wskazanym commicie uruchomi tę próbę na `windows-2025`; zapisze wersję obrazu, SDK i WebView2 oraz dołączy krótki log także przy niepowodzeniu. Nie ma połączenia z wydaniem ani uprawnień zapisu do repozytorium. Czas wykonania i liczba prób są ograniczone; nie zbieramy zrzutów pamięci ani nie podnosimy poprzednich limitów diagnozy.
5. Najpierw sprawdzić próbę lokalnie i przejrzeć pliki workflow. Dopiero potem wykonać jedno uruchomienie eksperymentalne i zapisać jego URL, dokładny commit, wynik, etapy i ograniczenia. Pojedynczy przebieg jest obserwacją, nie miarą niezawodności.

## Interpretacja i następny krok

- **Sukces:** prosty WinForms/WebView2 działa w tym obrazie i w warunkach tej próby. Następna zmienna to sposób sterowania albo host aplikacji; sam sukces nie oznacza, że MAUI lub Playwright zadziała.
- **Błąd inicjalizacji:** punkt awarii jest przed testem DOM. Zachować HRESULT i wersję środowiska; nie przypisywać wyniku sesji Windows bez dowodu.
- **Inicjalizacja poprawna, błąd nawigacji lub DOM:** zbadać konkretny etap; nie uznawać samego startu za sukces.
- **Błąd budowania, brak runtime, timeout lub brak logu:** wynik środowiskowy/nierozstrzygający; nie wyciągać wniosku o zgodności WebView2.

Wybór kolejnego kroku nastąpi na podstawie rzeczywistego wyniku. Nie używamy zachowanej gałęzi jako punktu wyjścia; poprzednie dowody pozostają kontekstem. Kryteria F-01, w tym test rzeczywistego EXE i kontrolowana awaria blokująca wydanie, pozostają niezmienione.

## Źródła

- [Playwright: WebView2](https://playwright.dev/dotnet/docs/webview2) opisuje zdarzenie inicjalizacji oraz odrębne katalogi danych; ta pierwsza próba celowo nie używa Playwrighta ani CDP.
- [GitHub-hosted runners](https://docs.github.com/en/actions/concepts/runners/github-hosted-runners) opisuje hostowane maszyny i zmienność obrazu; w dowodzie należy zapisać rzeczywistą wersję obrazu.
- [F-01 w roadmapie](../../foundation/roadmap.md#f-01-sprawdzalna-ścieżka-uruchomienia-aplikacji) określa docelowy wynik, którego ta próba jeszcze nie realizuje.

## Wynik pierwszej próby — 2026-12-13

- Lokalnie, poza sandboxem, minimalny program przeszedł inicjalizację WebView2, nawigację, odczyt `webview2-probe-ok` i usunięcie profilu; runtime `159.0.4402.55`, kod wyjścia 0. Lokalna próba w sandboxie zatrzymała się na nawigacji i przekroczyła limit; nie rozstrzyga to zachowania CI.
- GitHub Actions: [run 49073819209](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49073819209), commit `f5d7ac0dd66224edfb2fbb85bda3db868dd66af2`, obraz `win25-vs2026` wersja `20261207.335.1`, .NET SDK `10.0.403`.
- **Wynik nierozstrzygający:** kompilacja zakończyła się błędem MSB4242, ponieważ repozytoryjny `global.json` wymaga zestawu workloadów `10.0.402.1`, którego setup-dotnet nie zainstalował. Program nie został uruchomiony: brak wyniku inicjalizacji WebView2, nawigacji i DOM w CI. Log diagnostyczny został przesłany jako artefakt z trzydniową retencją.
- Wniosek: ten przebieg nie jest dowodem ani zgodności, ani niezgodności WebView2 z runnerem. Kolejny krok wymaga skorygowania konfiguracji SDK dla niezależnego projektu (np. lokalny `global.json` bez przypięcia workloadu, po sprawdzeniu wersji SDK) i ponownej próby. Nie ma zmiany bramki wydania i F-01 pozostaje otwarte.

## Wynik ponowionej próby — 2026-12-13

- [Run 49074357791](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49074357791), commit `72c41af867f9d1431e346e386f5b3f7ab686eed0`, `windows-2025`, obraz `win25-vs2026` wersja `20261207.335.1`, .NET SDK `10.0.403`, WebView2 `158.0.4370.61`.
- Kompilacja zakończyła się sukcesem z jednym ostrzeżeniem MSB3277 o wersjach WindowsBase. Proces potwierdził inicjalizację WebView2, udaną nawigację, odczyt `webview2-probe-ok`, usunięcie katalogu profilu oraz kod wyjścia 0. Job i wysyłka diagnostyki zakończyły się sukcesem.
- To pojedynczy pozytywny wynik minimalnego WinForms/WebView2 bez MAUI i CDP. Nie potwierdza jeszcze Playwrighta, produktu, stabilności kolejnych uruchomień ani bramki wydania F-01.

## Próba Playwright i CDP — 2026-12-13

- [Run 49075299824](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49075299824), commit `684f44459a22932eb8f817b96fbe119ded950d37`, obraz `win25-vs2026` wersja `20261207.335.1`, WebView2 `158.0.4370.61`, Playwright `1.64.1`. Właściwy krok testu i zapis diagnostyki zakończyły się sukcesem.
- Minimalny proces WinForms zainicjalizował WebView2 i włączył CDP przez `CoreWebView2EnvironmentOptions`. Osobny proces Playwrighta połączył się lokalnie, odczytał `webview2-probe-ok`, kliknął przycisk i sprawdził zmieniony tekst `clicked`. Host odebrał potwierdzenie, usunął profil i zakończył się kodem 0; sterownik również zgłosił sukces.
- Ten sam scenariusz przeszedł lokalnie poza sandboxem na WebView2 `159.0.4402.55`. Kompilacja hosta na CI zgłosiła jedno ostrzeżenie MSB3277; kompilacja sterownika przeszła bez ostrzeżeń.
- To pojedynczy wynik dla prostego WinForms i jawnych opcji środowiska; nie potwierdza jeszcze startu MAUI, obecnego launchera ani testu produktu. F-01 i bramka wydania pozostają otwarte.

## Minimalny MAUI Blazor Hybrid — 2026-12-13

- [Run 49076634508](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49076634508), commit `578728855b11d88159659526e786f113748264d7`, `windows-2025`. W tym samym jobie wcześniejsza próba WinForms + Playwright przeszła; następnie opublikowano niezależny Windows MAUI Blazor Hybrid w Release.
- Przykład MAUI zarejestrował utworzenie strony, wykonanie konfiguracji WebView2 z unikalnym profilem i portem oraz zdarzenie `BlazorWebViewInitialized`. Sterownik nie połączył się z CDP w ciągu 60 sekund; nie odczytał komponentu Razor i nie kliknął przycisku. Proces testowej aplikacji został zakończony, profil usunięty, a logi przesłano w artefakcie. Job nie przeszedł.
- Lokalnie poza sandboxem poprzednia wersja z tym samym sposobem uruchomienia również zgłosiła inicjalizację kontrolki i przekroczyła limit połączenia CDP; profil usunięto. Nie należy utożsamiać tego wyniku ze sprawdzoną przyczyną wcześniejszej awarii Timesheet Assistant ani zakładać, że renderowanie Razor lub JavaScript działało: nie otrzymano takiego potwierdzenia.
- Ograniczenia: konfiguracja portu jest przekazywana bezpośrednio przez `BlazorWebViewInitializing`, aplikacja jest uruchamiana przez prosty sterownik; różni się to od istniejącego launchera produktu. Sama inicjalizacja kontrolki nie dowodzi, że silnik strony i endpoint CDP działały poprawnie. Przyczyna niedostępności CDP pozostaje nieznana.
- Minimalny projekt odwołuje się do `Microsoft.Extensions.Validation` 10.0.16, ponieważ wcześniejsza wersja zgłosiła ostrzeżenie NU1903 ([advisory](https://github.com/advisories/GHSA-rqwp-67g9-2w53)); nie jest to ocena zależności produktu. Status F-01 i bramka wydania pozostają bez zmian.

## Porównanie lokalnych sposobów uruchomienia — 2026-12-13

- Istniejący `DesktopAppFixture` uruchomił lokalnie ten sam minimalny MAUI EXE w Release, połączył się z WebView2, odczytał `maui-blazor-probe-ok`, kliknął przycisk Razor i odczytał `clicked`. Jednorazowy test xUnit wykonał się i przeszedł (1/1); tymczasowy plik testu usunięto. Fixture podał profil i CDP zmiennymi środowiska procesu oraz użył swojego mechanizmu uruchamiania i wykrywania endpointu.
- Następnie nowy sterownik wykorzystał mechanizm uruchamiania `OwnedProcessJob` z fixture; aplikacja konfigurowała port i profil bezpośrednio przez `BlazorWebViewInitializing` (tak jak w nieudanej próbie CI). Kontrolka zgłosiła inicjalizację, lecz połączenie CDP lokalnie przekroczyło limit; proces i profil zostały usunięte.
- W kolejnym lokalnym przebiegu, na tym samym EXE i z tym samym zmodyfikowanym sterownikiem oraz uruchamianiem przez `OwnedProcessJob`, przekazano port i profil zamiast tego przez `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` i `WEBVIEW2_USER_DATA_FOLDER`; kod próbki nie ustawił bezpośrednich opcji. Playwright połączył się, odczytał tekst, kliknął przycisk Razor, sprawdził `clicked` i usunął profil. Wynik procesu 0.
- Te lokalne obserwacje wskazują różnicę w dwóch sposobach konfiguracji WebView2 w tym konkretnym przykładzie. Nie ustalają jeszcze, dlaczego opcje ustawione w evencie nie umożliwiły połączenia, ani nie dowodzą działania MAUI na GitHub-hosted CI. Błąd przykładu nie podważa wcześniejszych pozytywnych testów produktu. Nie wykonano nowego przebiegu CI.

## MAUI z konfiguracją fixture na GitHub-hosted Windows — 2026-12-13

- [Run 49078582955](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49078582955), commit `3f6f4ebe80f03e01160b0beeefb4fbfc1f5edcb1`. Ten sam wariant przeszedł lokalnie po poprawieniu adresu loopback na `127.0.0.1`: odczyt, kliknięcie komponentu Razor i sprzątanie zakończone sukcesem.
- Na runnerze ponownie przeszedł porównawczy WinForms; przykład MAUI opublikowano, sterownik zbudowano. Proces MAUI wystartował i zarejestrowano zdarzenie inicjowania kontrolki, lecz w zebranym logu nie pojawiło się zdarzenie `BlazorWebViewInitialized`. CDP nie połączył się w ciągu 60 sekund, więc nie doszło do odczytu ani kliknięcia. Proces i profil sprzątnięto; artefakt logów wysłano, job nie przeszedł.
- Wariant używał `OwnedProcessJob` oraz zmiennych środowiska profilu i argumentów WebView2; jego sterownik nadal różni się od pełnego fixture (m.in. nie sprawdza właściciela portu ani nie wykonuje osobnej diagnostyki HTTP bez proxy). Porównanie wskazuje różnicę między tym lokalnym i hostowanym przebiegiem; nie dowodzi przyczyny ani nie potwierdza, że jest identyczna z dawną awarią. Bramka F-01 i status wydania pozostają bez zmian.
- Kompilacja sterownika pokazała ostrzeżenia CA1416, ponieważ projekt deklaruje `net10.0`, chociaż wykorzystuje kod Windows; nie zatrzymały wykonania eksperymentu.

## Porównanie bez CDP i z CDP — 2026-12-13

- [Run 49080168822](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49080168822), commit `b17367ecc494867d73dbde99ada5444348d6e8dc`: ten sam opublikowany przykład MAUI uruchomiono kolejno bez CDP i z CDP, z osobnymi profilami. Warianty przeszły wcześniej lokalnie: bez CDP komponent zgłosił `OnAfterRender`, a z CDP Playwright potwierdził odczyt i kliknięcie. Oba lokalne profile usunięto.
- Na GitHub-hosted Windows wariant **bez CDP** utworzył stronę i rozpoczął inicjalizację WebView2, ale w ciągu 60 sekund nie zgłosił ani zakończenia inicjalizacji, ani markera `OnAfterRender`. Z obserwowanych własnych procesów WebView2 dwa zakończyły się kodem `0x00000000`, a jeden `0x80000003`, zanim test rozpoczął sprzątanie. Nie był skonfigurowany port CDP.
- Wariant **z CDP** również nie zgłosił zakończenia inicjalizacji ani markera `OnAfterRender` i nie połączył się w ciągu 60 sekund. Dwa zaobserwowane procesy WebView2 zakończyły się kodem `0x80000003` przed sprzątaniem. W obu wariantach sterownik zgłosił usunięcie procesu i profilu; zapisano logi jako artefakt, a zadanie zakończyło się błędem.
- Wniosek ograniczony do tych uruchomień: włączenie CDP nie jest konieczne do odtworzenia obserwowanego błędu procesu WebView2 oraz braku potwierdzenia renderowania. Wynik nie identyfikuje modułu ani przyczyny `0x80000003`, nie dowodzi braku możliwości uruchomienia MAUI na każdym GitHub-hosted runnerze i nie kończy F-01.

## Porównanie obrazu Windows 2022 — 2026-12-13

- [Run 49081607535](https://github.com/sstefanczuk/timesheet-assistant/actions/runs/49081607535), commit `5effe0173be3d32fd6bf4069e48e2cc624c0b713`: od poprzedniego commitu zmieniono jedynie `runs-on` z `windows-2025` na `windows-2022`. Obraz `win22`, wersja `20261207.389.1`; porównawczy program WinForms odczytał wersję WebView2 `131.0.2903.86` i przeszedł. Ten numer jest odczytem WinForms, nie niezależnym odczytem z nieuruchomionego WebView2 aplikacji MAUI.
- Minimalny MAUI w trybie **bez CDP** nie potwierdził renderowania w 60 sekund. Własne zaobserwowane procesy WebView2 zakończyły się przed sprzątaniem, w tym z kodem `0x80000003`; dwa zakończyły się kodem 0. W trybie **z CDP** połączenie nie powstało w 60 sekund, a zaobserwowane procesy WebView2 również kończyły się przed sprzątaniem, w tym z `0x80000003`.
- W obu trybach zarejestrowano rozpoczęcie inicjalizacji kontrolki, nie zarejestrowano jej zakończenia ani `OnAfterRender`; profile usunięto i artefakt logów wysłano. Job zakończył się błędem. To wynik pojedynczego uruchomienia obrazu i nie identyfikuje przyczyny natywnej awarii. Podobny objaw na `windows-2022` i `windows-2025` nie dowodzi, że wszystkie możliwe konfiguracje GitHub-hosted są nieobsługiwane.

## Podobne zgłoszenia i ograniczenie użytkownika — 2026-12-13

- Autor nie chce osobnej maszyny wirtualnej. Dalsze propozycje należy rozpatrywać w ramach tej preferencji.
- [actions/runner-images #9537](https://github.com/actions/runner-images/issues/9537): zgłoszenie z 2024 r. dotyczy WinUI 3 i problemu inicjalizacji WebView2 z dołączonym fixed runtime na hostowanym agencie Azure DevOps Windows 2022; autor napisał, że systemowy runtime działał. Utrzymujący zamknął zgłoszenie po odtworzeniu na czystej VM Azure. Autor i inny komentujący wskazali wbudowane konto Administratora jako czynnik, lecz nie jest to potwierdzenie przyczyny naszego przypadku. Nasze testy dotyczą MAUI i runtime systemowego; proces uruchamialiśmy z ograniczonym tokenem istniejącego konta, a nie stwierdziliśmy, czy inne konto daje inny wynik.
- [wry #1782](https://github.com/tauri-apps/wry/issues/1782) i [WebView2Feedback #5645](https://github.com/MicrosoftEdge/WebView2Feedback/issues/5645): osobny problem dotyczy ignorowania argumentów środowiskowych portu debugowania w podniesionym procesie. Komentarz Wry opisuje obejście przez uruchomienie z medium integrity. To nie wyjaśnia naszego objawu bez CDP; nasza próba używała własnego mechanizmu obniżenia tokenu.
- [dotnet/maui #15520](https://github.com/dotnet/maui/issues/15520): zgłoszono awarię WebView2 w Blazor Hybrid po pracy w tle; okoliczności inne od naszego startu w CI. Nie znaleziono w przejrzanych wynikach zgłoszenia potwierdzającego identyczny przypadek MAUI + GitHub-hosted + `0x80000003`.
