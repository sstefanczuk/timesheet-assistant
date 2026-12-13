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
