# AI code review w CI/CD — Plan Brief

## What & Why
Autor PR dostanie ocenę zmian bez czekania na ręczne uruchomienie agenta. Ocena nie zastępuje wymaganego build.

## Starting Point
Istniejący agent zwraca uwagi do diffu i korzysta z lokalnej sesji ChatGPT. Windows preview nie publikuje recenzji.

## Desired End State
Każda próba zostawia osobny komentarz z SHA. Poprawna analiza daje zieloną ai-cr:passed lub czerwoną ai-cr:failed. Awaria nie jest negatywną oceną.

## Key Decisions Made
| Decyzja | Wybór | Powód | Źródło |
|---|---|---|---|
| Cel | main, aplikacja, Core i testy, także forki i boty | Pominąć PR-y bez zmian produktu lub testów | Rozmowa |
| Agent | packages/code-reviewer, klucz API w CI | Zachować lokalne logowanie | Badanie + rozmowa |
| Dane | Tytuł, do 2000 znaków opisu, diff w zakresie | Ograniczyć koszt | Rozmowa |
| Ocena | Poprawność, bezpieczeństwo, czytelność, adekwatność testów; każda ≥ 7/10 | Nie maskować słabego wyniku średnią | Rozmowa |
| Retry | Usunąć ai-cr:review i dopisać komentarz | Zachować historię i umożliwić ponowienie | Wymagania + rozmowa |
| Push | Usunąć werdykt bez analizy | Nie pokazywać starego wyniku jako aktualnego | Rozmowa |

## Scope
**In scope:** Otwarcie PR, ręczne ponowienie, czyszczenie stanu, testy i wdrożenie workflow.

**Out of scope:** Same dokumenty lub narzędzia, architektura, zgodność biznesowa, blokada merge, zmiany Windows build.

## Architecture / Approach
Osobny workflow z main → filtr zmian → composite action z agentem → wydawca komentarza i etykiet. Kod PR pozostaje danymi. Model nie otrzymuje tokenu zapisu.

## Phases at a Glance
| Faza | Rezultat | Ryzyko |
|---|---|---|
| 1. Ocena przez istniejącego agenta | Rozszerzyć istniejący mechanizm bez zmiany lokalnego reviewDiff. | Dostęp do modelu |
| 2. Wybór zmian i composite action | Uruchamiać model dla zmian produktu i testów bez wykonywania kodu PR. | Niepełny diff |
| 3. Publikacja i ponowienia | Zachować historię prób i widoczny werdykt dla aktualnej rewizji. | Nieaktualne SHA |
| 4. Workflow i weryfikacja na GitHubie | Połączyć etapy bez ingerencji w Windows preview. | Uprawnienia runnera |

**Prerequisites:** Do próby na GitHubie potrzebne są zaufany pakiet i akcja na main, sekret API oraz skonfigurowane etykiety.

**Estimated effort:** Orientacyjnie 3–4 sesje, bez oczekiwania na merge i dostęp do modelu.

## Open Risks & Assumptions
- Dostęp CLI do modelu i obsługę forków trzeba potwierdzić na runnerze. Zewnętrzne PR-y generują koszty.
- Patch powyżej 64 KiB lub binarny pozostaje bez werdyktu. Awaria GitHub API może wymagać ponowienia publikacji.

## Success Criteria (Summary)
- PR aplikacji lub testów otrzymuje ocenę, dokumentacyjny nie zużywa API.
- Ponowienie zachowuje historię. Push i awaria usuwają nieaktualny werdykt.
- Wymagany build pozostaje niezależny. [Szczegóły i weryfikacja](./plan.md).
