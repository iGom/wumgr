# Stałe zasady pracy nad WuMgr

Te ograniczenia obowiązują w całym repozytorium, we wszystkich kolejnych etapach, również po wznowieniu pracy z checkpointu.

- Agent może modyfikować kod, przywracać i przypinać zależności, kompilować, publikować binaria, analizować kod i artefakty statycznie oraz wykonywać testy jednostkowe niewymagające rzeczywistego Windows.
- Wyłącznie właściciel projektu uruchamia WuMgr oraz jego komponenty wykonawcze, także z opcją pomocy, w trybie diagnostycznym lub w celu sprawdzenia startu.
- Wyłącznie właściciel wykonuje próby uruchomieniowe i integracyjne na Windows, w tym WUA, DCAT, AppX/MSIX, COM, usług, rejestru, polityk oraz sesji terminala. Agent nie uruchamia VM, KVM ani obrazów Windows do testowania aplikacji.
- GitHub Actions może wykonać restore, build, publish, analizę statyczną i jednostkowe testy niezależne od Windows. Workflow nie uruchamia WuMgr, diagnostyki Windows ani testów integracyjnych. Projekty z ręcznymi próbami wolno kompilować. Automatyzacja wskazuje dozwolone zestawy jednostkowe jawnie.
- Dla prób właściciela przygotować binaria, sumy SHA-256, skrypty, polecenia, wymagany kontekst, oczekiwane obserwacje i listę logów do zwrotu. Każdy niewykonany test uruchomieniowy lub integracyjny oznaczyć dokładnie jako `PENDING_MANUAL_VALIDATION`.
- Odbiór próby wymaga logu właściciela dla identyfikowalnego artefaktu i środowiska. Przeanalizować nadesłane logi, zapisać rzeczywisty wynik i kontynuować implementację. Wyniki kompilacji, analizy i testów z atrapami należy opisywać zgodnie z faktycznie wykonaną czynnością.
- Zachowywać historyczne wyniki i checkpointy. Zmiana tych zasad wymaga wyraźnej decyzji właściciela projektu.
- Priorytetem jest wykorzystanie kredytów obliczeniowych na implementację. Agent nie przygotowuje środowisk testowych Windows, nie konfiguruje wirtualizacji ani nie instaluje systemów operacyjnych. Grupować próby ręczne w jeden pakiet na koniec etapu. Prace niezależne od konkretnego wyniku manualnego kontynuować bez czekania na logi. Zapisywać, której decyzji dotyczy ewentualna zależność od pomiaru.

Głównym klientem projektu jest zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, systemowym C: na ReFS, bez Microsoft Store i Store Purchase App. Właściciel odebrał Stage 03 na rzeczywistym buildzie 26300.10075. Minimum API i próg CA1416 wynoszą 10.0.26100.0. W kolejnych etapach przypisuj nowe próby do funkcji i rewizji binariów. Porównanie z NTFS lub innym poziomem eKB jest opcjonalne, gdy pomaga rozstrzygnąć konkretną różnicę.

## Dystrybucja i dowody CI

Podstawowym kanałem binariów i zestawów walidacyjnych jest GitHub Actions. Job publikujący zestaw tworzy manifest SHA-256 plików, sprawdza nagłówki i metadane binariów, weryfikuje CRC wpisów gotowego ZIP i publikuje SHA-256 tego ZIP razem z małym raportem. Podaj właścicielowi bezpośredni link Actions do artefaktu, pełny commit źródeł i SHA-256 wewnętrznego pakietu. GitHub raportuje osobny digest zewnętrznego artefaktu.

Podczas odbioru korzystaj z raportu CI, metadanych artefaktu i małych plików diagnostycznych. Pełny artefakt pobierz wyłącznie przy konkretnym problemie technicznym wymagającym jego zawartości. Nie kopiuj pakietów binarnych na czat ani do Library. Nie powtarzaj ukończonych buildów, testów ani kontroli integralności bez technicznego uzasadnienia. Lokalna kompilacja i testy jednostkowe niezależne od Windows pozostają dostępne podczas implementacji.

## Przyrostowe commity i trwałość na GitHubie

Dziel implementację na możliwie niezależne poprawki. Po ukończeniu poprawki lub powiązanej grupy zapisz opisowy commit z identyfikatorami FIX i od razu wypchnij go na bieżącą gałąź. W tym samym checkpoincie aktualizuj RESUME.md o zakres zmian, wykonane testy, pozostałą pracę i blokady. Odczytaj z GitHuba SHA zdalnej gałęzi i potwierdź opublikowany commit. Stosuj wyłącznie aktualizacje fast-forward. Zachowuj opublikowaną historię i zgłaszaj jawnie błędy synchronizacji. Grupuj kosztowne kompilacje i próby Windows zgodnie z zasadami etapu.
