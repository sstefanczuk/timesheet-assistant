# AI code review w CI/CD — Implementation Plan

## Overview
Doradcza recenzja PR do main przez istniejący pakiet code-reviewer. Ustalenia z rozmowy zastępują master i nieograniczony zakres PR z requirements.md:3.

## Current State Analysis
Windows preview klasyfikuje dokumentację i chroni build. Agent analizuje diff, ale nie wystawia ocen ani nie publikuje wyników. W badanym origin/main (7b1e470) brak pakietu.

## Desired End State
Otwarcie kwalifikującego PR lub dodanie ai-cr:review daje komentarz z SHA i po poprawnej analizie jeden werdykt. Push unieważnia wynik bez ponownego kosztu.

### Key Discoveries:
- .github/workflows/windows.yml:10 — odrębne uprawnienia i grupa współbieżności są potrzebne, aby nie anulować build.
- packages/code-reviewer/src/providers/codex.ts:7 — lokalny profil wymusza ChatGPT i zeruje klucze.
- packages/code-reviewer/src/index.ts:9 i src/schemas/review.ts:9 w tym pakiecie — zachować kontrakt diff → findings.

## What We're NOT Doing
Bez oceny architektury i zgodności biznesowej, blokowania merge, automatycznych poprawek, zmian aplikacji, F-01 i recenzji samych narzędzi lub dokumentacji.

## Implementation Approach
Osobny workflow steruje zdarzeniami i uprawnieniami. Composite uruchamia zaufany kod agenta; osobny wydawca obsługuje GitHub. Każda faza dodaje testy przed podłączeniem kolejnego etapu.

## Critical Implementation Details
Nie wykonywać kodu z PR ani nie udostępniać modelowi tokenu zapisu. Brak oceny nie jest oceną negatywną. Stan etykiet jest bieżący, komentarze historyczne.

## Phase 1: Ocena przez istniejącego agenta

### Overview
Rozszerzyć istniejący mechanizm bez zmiany lokalnego reviewDiff.

### Changes Required:
#### 1. Ocena przez istniejącego agenta
**File**: packages/code-reviewer/src/{agent,index,model,prompts/review,schemas/review,providers/codex}.ts

**Intent**: Rozszerzyć istniejący mechanizm bez zmiany lokalnego reviewDiff.

**Contract**: Dodać tryb PR w fabryce createReviewer, współdzieląc ToolLoopAgent i wstrzykiwanie modelu. Osobny profil CI wymaga niepustego sekretu OPENAI_API_KEY, przekazuje go przez env dostawcy zamiast pustych nadpisań i nie wymusza ChatGPT. Pozostawić lokalny profil bez zmian. Udokumentować CODEX_MODEL, sprawdzić dostępność modelu i sposób przekazania klucza do zainstalowanego CLI na runnerze; bez fallbacku na sesję osobistą.

Przekazać jako niezaufane dane JSON tytuł, pierwsze 2000 znaków Unicode opisu (null → pusty, oznaczyć skrót) i patch. Stałe instrukcje poza danymi. Schemat Zod: summary, dotychczasowe findings i ścisły obiekt scores z kluczami correctness, security, readability, testAdequacy; każdy zawiera całkowite score 1–10 i krótkie uzasadnienie. Oceniać błędy zachowania, ekspozycję danych/uprawnień, zrozumiałość oraz pokrycie zmienionego zachowania proporcjonalnie do ryzyka. Brak zmian testów nie dowodzi braku pokrycia. 1 = krytyczny problem, 6 = potrzebna poprawka, 7 = wystarczająco, 10 = wzorcowo. Weryfikować ścieżki i linie względem patcha. Kod, nie model, wylicza passed, jeśli minimum ≥ 7. Niepoprawny wynik to błąd techniczny.

### Success Criteria:
#### Automated Verification:
- Testy pakietu potwierdzają 7/7/7/7 → passed, 9/9/9/6 → failed, odrzucenie braków, ułamków i wartości poza skalą oraz izolację profili.

#### Manual Verification:
- Sprawdzić przykładowy raport i separację instrukcji od złośliwego opisu.

**Implementation Note**: Po zielonych testach zatrzymać się na potwierdzenie weryfikacji ręcznej przed przejściem dalej.

## Phase 2: Wybór zmian i composite action

### Overview
Uruchamiać model dla zmian produktu i testów bez wykonywania kodu PR.

### Changes Required:
#### 1. Wybór zmian i composite action
**File**: .github/actions/ai-review/action.yml, packages/code-reviewer/src/ci/{diff,run}.ts

**Intent**: Uruchamiać model dla zmian produktu i testów bez wykonywania kodu PR.

**Contract**: Zaufany etap przygotowania sprawdza SHA i numer PR, pobiera obiekty historii dla base i refs/pull/N/head bez checkoutu head, porównuje SHA z eventem. Jak w scripts/classify-docs-only.cjs:17 użyć tablic argumentów, merge-base i listy NUL bez rename detection. Uwzględnić dodania, usunięcia i obie strony przeniesień. Zakres: src/TimesheetAssistant, .Core, .UnitTests i .UiTests (pełne nazwy z prefiksem TimesheetAssistant), bez Markdown, docs/ i AGENTS.md. Uwzględnić Razor, CSS, zasoby i projekty. Dla mieszanych PR wysyłać tylko kwalifikujące ścieżki, literalne pathspec, bez textconv i external diff. Brak trafień → skipped bez modelu i werdyktu. Brak historii, binaria w zakresie, pusty lub niepełny patch albo ponad 64 KiB UTF-8 → incomplete bez oceny; limit początkowy przetestować z CLI, nie obcinać po cichu.

Composite z zaufanej rewizji instaluje pakiet przez npm ci z lockfile, buduje adapter i przyjmuje ścieżkę do danych zamiast wieloliniowego argumentu powłoki. Sekret wyłącznie w kroku inferencji. Uruchomić w pustym katalogu bez narzędzi wykonawczych (wyłączyć shell i MCP, sprawdzić efektywną konfigurację CLI; sam read-only nie wystarcza). Zwracać ograniczony, walidowany plik wyniku, nie polecenia workflow.

### Success Criteria:
#### Automated Verification:
- Testy pakietu obejmują PR dokumentacyjny, narzędziowy, mieszany, testowy, rename, nietypowe nazwy, binaria, błędne SHA i limit ±1 bajt.

#### Manual Verification:
- Sprawdzić na fikcyjnym diffie, że adapter nie uruchamia instrukcji z PR i nie loguje treści ani sekretu.

**Implementation Note**: Po zielonych testach zatrzymać się na potwierdzenie weryfikacji ręcznej przed przejściem dalej.

## Phase 3: Publikacja i ponowienia

### Overview
Zachować historię prób i widoczny werdykt dla aktualnej rewizji.

### Changes Required:
#### 1. Publikacja i ponowienia
**File**: packages/code-reviewer/src/ci/publish.ts

**Intent**: Zachować historię prób i widoczny werdykt dla aktualnej rewizji.

**Contract**: Przez GitHub REST usuwać ai-cr:review na początku obsługi żądania, także przy pominięciu. Przed zapisem odczytać bieżący stan PR, bazę i head; nie publikować starego werdyktu. Dla każdej próby dodać nowy komentarz z SHA, linkiem do run, podsumowaniem, ocenami z uzasadnieniem i uwagami albo bezpieczną przyczyną braku oceny. Marker run_id + run_attempt i autor bota chronią przed duplikatem po ponowieniu wywołania HTTP. Neutralizować wzmianki, HTML i zewnętrzne obrazy. Nie wypisywać surowych błędów.

Usuwać wyłącznie własne etykiety wyniku, dodać ai-cr:passed lub ai-cr:failed po udanej publikacji. Przy awarii, incomplete lub synchronize usunąć nieaktualny wynik, bez czerwonej oceny za awarię. Synchronize nie tworzy próby. Sprawdzić SHA ponownie po zapisie; przy wyścigu usunąć przestarzały wynik. Awarię API raportować w Actions, nie obiecywać atomowości. Negatywna ocena nie oznacza awarii joba.

### Success Criteria:
#### Automated Verification:
- Testy z atrapą REST pokrywają zmianę werdyktu, historię, powtórzenie HTTP, obce etykiety, zmianę SHA i częściowy błąd zapisu.

#### Manual Verification:
- Porównać komentarze dla failed i błędu technicznego oraz widoczność SHA.

**Implementation Note**: Po zielonych testach zatrzymać się na potwierdzenie weryfikacji ręcznej przed przejściem dalej.

## Phase 4: Workflow i weryfikacja na GitHubie

### Overview
Połączyć etapy bez ingerencji w Windows preview.

### Changes Required:
#### 1. Workflow i weryfikacja na GitHubie
**File**: .github/workflows/ai-review.yml, packages/code-reviewer/README.md, scripts/ai-review.test.cjs

**Intent**: Połączyć etapy bez ingerencji w Windows preview.

**Contract**: pull_request_target na main: opened, labeled wyłącznie dla dodanej ai-cr:review, synchronize do czyszczenia. Warunek przed wejściem w kolejkę. Serializować obsługę per PR w osobnej grupie bez anulowania aktywnej próby; przy scalaniu oczekujących zdarzeń sprawdzić pozostawioną etykietę i obsłużyć oczekujące żądanie dla aktualnego SHA. Nie pomijać forków ani botów na podstawie autora. Nie polegać na filtrze paths do wykrywania dużych PR. Używać przypiętych SHA akcji, zaufanego base SHA na main, persist-credentials: false. Oddzielić przygotowanie danych (contents: read), inferencję bez uprawnień zapisu i publikację (pull-requests: write oraz contents: read do zaufanego kodu). Przenosić dane jako krótkotrwałe artefakty danego run, bez sekretów; wydawcę uruchomić także przy błędzie analizy, walidować dane i wyprowadzać numer PR z eventu. Ograniczyć czas inferencji do 10 minut.

Udokumentować utworzenie etykiet ai-cr:passed (2DA44E), ai-cr:failed (CF222E), ai-cr:review (0969DA), sekretu i limitów kosztów. Najpierw dostarczyć pakiet i akcję na main przez PR z zielonym build. Potem sprawdzić na kontrolowanych PR; zapisać URL, SHA i rezultaty w verification.md. Nie uznać testów lokalnych za dowód dostępu do modelu.

### Success Criteria:
#### Automated Verification:
- node --test scripts/ai-review.test.cjs potwierdza triggery, izolację uprawnień, brak checkoutu head i niezależność od windows.yml.

#### Manual Verification:
- Na GitHubie sprawdzić PR aplikacji, testów, dokumentacji i forka, ponowienie, push bez inferencji i kontrolowany błąd; potwierdzić brak zmiany wymaganego build.

**Implementation Note**: Po zielonych testach zatrzymać się na potwierdzenie weryfikacji ręcznej przed przejściem dalej.

## Testing Strategy
### Unit Tests:
W packages/code-reviewer uruchomić npm ci, npm run typecheck i npm test. Użyć wstrzykiwanego modelu i atrap GitHub bez płatnych wywołań.
### Integration Tests:
Testować lokalne repozytorium tymczasowe i adapter z atrapą modelu. Nie dodawać projektu .NET. Uruchomić node --test scripts/classify-docs-only.test.cjs oraz test workflow z fazy 4.
### Manual Testing Steps:
Otworzyć PR, porównać SHA i wynik, dodać etykietę dwa razy po jej usunięciu, sprawdzić historię, wypchnąć commit i sprawdzić usunięcie wyniku. Awarię symulować w izolowanym środowisku bez naruszania działającego sekretu.

## Performance Considerations
Limit patcha i opisu nie gwarantuje limitu wydatków. Monitorować użycie dla forków i botów; nie ponawiać automatycznie płatnej analizy.

## Migration Notes
Pracować na gałęzi z main zawierającej zależność od pakietu. Brak migracji danych. Wycofanie: wyłączyć workflow, usunąć nieaktualne etykiety wyników i odłączyć dedykowany sekret, pozostawić komentarze.

## References
[Wymagania](./requirements.md) · [Badanie](./research.md) · [Agent](../../../packages/code-reviewer/src/agent.ts) · [GitHub Events](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#pull_request_target)

## Progress
### Phase 1: Ocena przez istniejącego agenta
#### Automated
- [x] 1.1 Testy pakietu potwierdzają 7/7/7/7 → passed, 9/9/9/6 → failed, odrzucenie braków, ułamków i wartości poza skalą oraz izolację profili. — f04819f
#### Manual
- [x] 1.2 Sprawdzić przykładowy raport i separację instrukcji od złośliwego opisu. — f04819f

### Phase 2: Wybór zmian i composite action
#### Automated
- [x] 2.1 Testy pakietu obejmują PR dokumentacyjny, narzędziowy, mieszany, testowy, rename, nietypowe nazwy, binaria, błędne SHA i limit ±1 bajt. — 3328497
#### Manual
- [x] 2.2 Sprawdzić na fikcyjnym diffie, że adapter nie uruchamia instrukcji z PR i nie loguje treści ani sekretu. — 3328497

### Phase 3: Publikacja i ponowienia
#### Automated
- [x] 3.1 Testy z atrapą REST pokrywają zmianę werdyktu, historię, powtórzenie HTTP, obce etykiety, zmianę SHA i częściowy błąd zapisu. — 27d1604
#### Manual
- [x] 3.2 Porównać komentarze dla failed i błędu technicznego oraz widoczność SHA. — 27d1604

### Phase 4: Workflow i weryfikacja na GitHubie
#### Automated
- [x] 4.1 node --test scripts/ai-review.test.cjs potwierdza triggery, izolację uprawnień, brak checkoutu head i niezależność od windows.yml.
#### Manual
- [ ] 4.2 Na GitHubie sprawdzić PR aplikacji, testów, dokumentacji i forka, ponowienie, push bez inferencji i kontrolowany błąd; potwierdzić brak zmiany wymaganego build.
