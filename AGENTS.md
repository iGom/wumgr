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
