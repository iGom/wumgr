# Macierz regresji Stage 10

**Dokument historyczny.** Rozliczenie z 17 grudnia obejmuje retesty na LTSC i Enterprise N. Pozostały dwa przypadki zależne od dostępności oferty. [Końcowy wynik Stage 10](../../validation/stage-10/FINAL.md)

## Zakres po 07D · LTSC 26300.10248, ReFS

| ID | Oczekiwana obserwacja dla aktualnych binariów | Wynik / dowód |
|---|---|---|
| fix22-binding-control | Ten sam root i liść w dwóch świeżych katalogach. Przewidziany Stub w obu. Dwie wcześniejsze próby Full zachowane w kopii, zgodny SHA oryginału | PENDING_MANUAL_VALIDATION · raw/binding-control.json |
| fix21-catalog-variant | Niezależna referencja WinRT w x64 PS5.1 dla App Installer. Osobna rzeczywista oferta z dokładnym FE3 przy braku zgodnej publikacji | PENDING_MANUAL_VALIDATION · raw/stub-reference-host.json dla preferencji, variant-projection.json osobno dla każdej oferty |
| ui-exact-root-actions | Dokładna rewizja instalacyjna, pojedynczy odczyt statusu i właściwe akcje względem cache | PENDING_MANUAL_VALIDATION · jedna obserwacja Interaction |
| fix19-install-root / fix22-attempt-history | Jedna zatwierdzona instalacja Stub, dokładny Main w rejestracji, trwały wynik WUA i niezależny odczyt przypisany do tej próby | PENDING_MANUAL_VALIDATION · raw/native-root.stdout.json i attempt-postconditions.json |
| fix22-force-root | Opcjonalne wymuszone przygotowanie wybranego korzenia, potwierdzenie zakończenia, rozliczone bajty, zachowana rejestracja | PENDING_MANUAL_VALIDATION · raw/forced-preparation.json |
| fix21-main-readback | Przewidziany Stub z receipt odczytany w niezależnej rejestracji konta lub jako Staged z podaniem zakresu obserwacji | PENDING_MANUAL_VALIDATION · raw/current-main.json albo staged-readback.json |

Każdy wpis manual.json wskazuje faktyczny build, SID, rolę, wolumin, źródło binariów, oczekiwanie, obserwację i pliki dowodowe. W raporcie z 07D są już PASS dla conhost 4/4, HostInput, instalacji Dolby i odroczonej rejestracji Terminal. [Odbiór 981c27d](../../validation/stage-10/remediation/owner-981c27d-ltsc-r2.md) · [Procedura](RETEST.md)

## Historyczny plan dla pakietu 981c27d

| ID | Kryterium do sprawdzenia w nowych binariach | Stan |
|---|---|---|
| fix21-catalog-variant | Dokładna rewizja, SHA i rozmiar, niezależny Main, wybór Full/Stub albo fallback FE3, plany Leaf/Prepare/Install | PENDING_MANUAL_VALIDATION |
| fix21-main-readback | Poprzedni receipt przewiduje dokładny Main zaobserwowany później jako staged albo registered | PENDING_MANUAL_VALIDATION |
| fix22-status | Ten sam SID, rewizja, graf, stare i nowe pending, procesy i porównanie z niezależnym Main | PENDING_MANUAL_VALIDATION |
| fix22-deferred | Zachowany natywny FAIL, później potwierdzony installed_deferred bez kolejnej instalacji | PENDING_MANUAL_VALIDATION |
| fix07-host-input | Kontrolki konsoli, obsługa F2, co najmniej jedna para odwróceń i wybór kolumny | PENDING_MANUAL_VALIDATION |
| ui-command-bar / ui-app-row | Klikalny pasek akcji sekcji po resize i odrębne menu rekordu | PENDING_MANUAL_VALIDATION |
| ui-elevation / ui-conhost-glyphs | Czytelny DISM 740 i kontrolki dialogów w obu hostach | PENDING_MANUAL_VALIDATION |

Dla każdego wykonanego pomiaru skrypt wiąże wpis z commitem, środowiskiem i plikami dowodowymi. Formalne wyniki starszych kitów pozostają przypisane do ich binariów. [Instrukcja](RETEST.md)

## Retest po pomiarach a04e166

| Scenariusz | Wcześniejszy wynik na a04e166 | Kryterium dla nowego źródła |
|---|---|---|
| FIX-19 / CatalogUpdates | LTSC/ReFS, kontrola A 0/5 i B 5/5. Brak aktualnie oferowanego celu w CU-01 | Niepobrany liść, niezależne MatchedPackages, zgodne SHA/rozmiar/Main, odczyt offline i plany zamknięte w TUI |
| fix19-prepare-root / fix19-install-root | Niezależne wcześniejsze obserwacje natywnego WUA | Osobne wywołania WuMgr. Najpierw przejście cache, następnie instalacja z potwierdzeniem rejestracji |
| FIX-20 / 10-uninstall / CbsAfter | Pakiet .NET przez WuMgr PASS. Natywny rollback LCU i restart REFERENCE PASS. Dry-run WuMgr na LCU FAIL | Zweryfikowana tożsamość i źródła KB, receipt WuMgr z 3010, zgodny stan po restarcie |
| QA-01 / FIX-07 | conhost funkcjonalny PASS, formalny PENDING. Canary odroczone | Rodzaj hosta i warstwy wejścia zapisane odrębnie |
| UI-01–08 / Interaction | Brak widocznego paska i planów w kontekście wiersza, błędny odczyt trybu AU | Zapis pozycji interaction.csv dla rzeczywistego terminala |
| FIX-10 | Stall PASS. Network formalny PENDING, OWNER CLOSED | Odbiór właściciela zapisany na dotychczasowych binariach |
| 10-effect | OWNER HOLD | Wymaga odrębnej decyzji właściciela |

Walidator wiąże każdy wynik z pełnym źródłem binariów w build.json, buildem Windows, kontekstem, systemem plików i dowodami w manual.json. Wszystkie nowe przypadki natywne mają status `PENDING_MANUAL_VALIDATION`. [Instrukcja retestu](RETEST.md)


## Delta po r6

Macierz bazowa ma 42 historyczne przypadki. Nowe przypadki mają osobne ID w supplemental.json, a rzeczywiste source, build, konto, wolumin i dowód zapisuje manual.json. [Macierz akcji TUI w obu hostach](interaction.csv) · [Kryteria CBS, FE3, timeoutu i hostów](RETEST.md)

W r5 właściciel potwierdził instalację WUA KB2267602 rev 200. Regresja kolektora i osobny pomiar F3 w Canary mają osobne wpisy. FIX-17 i WPN zachowują zmierzone wyniki. Dowody, źródło binariów oraz środowisko opisuje [raport właściciela r5](../../validation/stage-10/remediation/owner-r5.md).

| ID | Źródło, kontekst, wolumin | Oczekiwane i rzeczywiste | Dowód |
|---|---|---|---|
| fix07-host-input | build.json#source, standardowy użytkownik, Canary, LTSC 26300.10075, C: ReFS | Dwie zmiany kierunku i selektor Ctrl+F3. PENDING_MANUAL_VALIDATION. | manual.json, raw/host-input.jsonl, raw/host-input-summary.json |
| 10-classic-install / 10-classic-manual · r5 | build.json#source, właściciel nowej oferty, LTSC 26300.10075, C: ReFS | Dokładna instalacja, oba Event 2000, AV/AS, udany reskan i zniknięcie z Pending. PENDING_MANUAL_VALIDATION. | manual.json, raw/defender-*.json, raw/classic-reference.json, stdout i stderr CLI |

Stan właściciela r4 wynosi 38 PASS / 2 FAIL / 2 PENDING przy 42 historycznych ID. `10-legacy` zachowuje pierwotny PASS. Osobną próbę następczą `10-native-settings` właściciel odebrał 9/9 na b37a16c. Regresja R1 jest przenośna. Obserwacje FIX oraz diagnostyka DCAT mają osobne identyfikatory w `supplemental.json`. [Aktualne retesty](RETEST.md) · [Macierz źródeł i dowodów](../../validation/stage-10/remediation/owner-r4.csv)

Pełny rejestr przypadków zawiera [scenarios.json](scenarios.json). `Plan` tworzy arkusz z identyfikatorem, konkretnym źródłem, buildem, rolą i SID, woluminem, oczekiwaniem, wynikiem oraz dowodem. Każda faza ma własny katalog wyników. Przy scalaniu użyj klucza źródło + ID + build + SID + czas próby. Poniżej wyniki historyczne pochodzą z binariów wskazanego etapu. Wszystkie integracje bieżącego pakietu mają status `PENDING_MANUAL_VALIDATION`.

| Zakres | Wcześniejszy pomiar | Próby Stage 10 i kryterium |
|---|---|---|
| F01 źródła | Enumeracja WUA i DCAT na LTSC | `10-source`. Dodanie początkowo nieobecnego źródła i odtworzenie listy oraz domyślnego AU. |
| F02 listy i sterowniki | Stage 03 listy z realnymi sterownikami; Stage 05 filtr i nawigacja | `10-source`, `10-cab`, `10-driver`. Dopasuj HardwareId, producenta i wersje do `Get-CimInstance Win32_PnPSignedDriver`. |
| F03 skan offline | Stage 03 pobranie CAB i rozpoczęcie skanu | `10-cab`. Pełne zakończenie, hash, obserwacja tymczasowej usługi i zmiana źródła. |
| F04 historia | Wspólny backend i widok | `10-history`. Dokładne ID i rewizja, źródło, typ operacji, klient, wynik, HRESULT, wielokrotne zdarzenia. |
| F05 wybór, WUA download i install | Stage 08 wymuszony transfer i wyniki mieszane | `10-ordinary`, `10-wua-install`, `10-classic-install`, `10-cancel-completed`. Porównaj post-state po instalacji. |
| F06 ręczny instalator i archiwum | R1 historyczny eksport; weryfikacja oryginału Stage 08 PASS. Eksport dwóch innych liści FAIL. | `10-classic-manual`, `10-cache-probe`, `10-export`, `10-reuse`, `10-content-conflict`. Zapisuj kod instalatora i dowód plikowy niezależnie. |
| F07 odinstalowanie | Istniejąca ścieżka WUSA | `10-uninstall`. Wyłącznie kwalifikujący się KB, kod procesu i świeży odczyt Installed. |
| F08 ukrywanie i reguły KB | Stage 09 dokładna rewizja Apple USB i odtworzenie Hidden PASS | `10-native-settings`. Reguły BlackList/Select/Remove i kolor na kopii cache. |
| F09 CLI/TUI | Stage 05 klawiatura, Stage 07 hosty, Stage 09 pola wejścia PASS | `10-pair`, `10-history`, `10-hooks`. To samo zdarzenie/oferta, workspace, wynik i plan. |
| F10 GPO i CSP | Stage 09 12/12 wykonanych prób, 11 przypadków, rzeczywisty konflikt i ponowienie | `10-sharing`, `10-kill-*`, `10-busy`, `10-effect`. Oddziel odczyt skonfigurowanej wartości od wpływu na automatyczny update. |
| F11 SCM | Częściowe wykonanie 0x80004005 i odzyskanie konfiguracji PASS | `10-scm`, `10-service`. Przy kolejnym rzeczywistym błędzie porównaj kod SCM, zewnętrzny HRESULT, konfigurację i runtime. |
| F12 zadanie i powiadomienie | Odczyt i plan; trigger po zamknięciu pozostawał otwarty | `10-schedule`, `10-notice`. Rzeczywisty trigger LUA, plik Jobs, odczyt po zamknięciu TUI i obserwacja powiadomienia. |
| F13 konto i elewacja | Stage 07 cztery role, w tym ochrona różnych SID PASS | `10-account`, `10-schedule`, `10-tools`. Zachowaj faktyczny SID dla nowych prób. |
| F14 konfiguracja JSON, tłumaczenie, cache | Stage 02 fixture i Stage 04 model importu | `10-native-settings`, `10-hooks`. Oryginały wejściowe zachowują hash, reguły i tłumaczenie są widoczne. |
| F15 Tools i hooki | Stage 05 interfejs dotarcia do akcji | `10-tools`, `10-hooks`. Katalog roboczy, rzeczywiste granice sesji i znaczniki. |
| N1 konteksty | Stage 06 PackageManager 107/107; Stage 07 pięć par staged i 11 rodzin provisioned pod SYSTEM. FAIL porównania DISM administratora zachowany. | `10-account`, `10-pair`. Istniejące dowody obejmują pełny matrix scope/SID. |
| N2 DCAT i eksport | Stage 06 graf i dokładne dopasowanie PASS; historyczny R1 oraz dwa E_ACCESSDENIED | `13-r1-resource-metadata`, `10-export`, `10-cache-probe`, `10-reuse`, `10-content-conflict`, `10-renew`. |
| N3 transfery i instalacja | Stage 08 force, redakcja URL, integralność i anulowanie pierwszej pozycji PASS | `10-expired`, `10-ordinary`, `10-cancel-completed`, `10-deploy`, `10-dep-file`, `10-dep-resolution`, `10-wua-install`, `10-disk/network/service`, `10-driver`. |
| N4 skuteczność per-PFN | Stage 09 kontrolny PFN bez zmian; udany cykl automatyczny po rollbacku | `10-effect`. Porównywalne okna A/B/A′ i źródło automatycznej instalacji. |
| N5 spójność i automatyzacja | Stage 05 15 CLI i 6 TUI PASS, późniejsze naprawy hostów i pól PASS | `10-cli`, `10-pair`, `10-history`. Zweryfikuj czysty JSON, stderr, exit, non-interactive i dry-run. |
| N6 degradacja i odzyskiwanie | Stage 09 konflikt WSUS, pierwszy restore częściowy 0x80070020, następnie restored; częściowe SCM | `10-sharing`, sześć `10-kill-*`, `10-busy`, opcjonalne `10-recover-marker`, awarie transferu i dostępność niezależnych widoków. |

## Dodatkowe obserwacje właściciela

- Dla `10-classic-manual` uruchom `./Invoke-Validation.ps1 -Phase ManualClassic -OfferId $update -Apply` na zatwierdzonym, oczekującym KB obsługiwanym przez ręczny instalator. Przypadek wymaga rzeczywistych URL i odpowiedniego formatu pakietu. Dla instalacji WUA i WUSA zachowaj kod procesu, flagę restartu i wynik ponownego skanu.
- Dla `10-driver` wybierz dokładną pozycję w Drivers i otwórz szczegóły. Porównaj HardwareId i wersję bieżącą z CIM, a wersję oferowaną z WUA dla tej samej rewizji. Dla `10-pair` sprawdź tę pozycję albo powtarzające się zdarzenie z History w obu interfejsach. W GUI po Enter i F8 zachowaj zdjęcie, tytuł, ID i źródło.
- Dla `10-scm` przy rzeczywistej, zatwierdzonej przez właściciela zmianie zachowaj `policies get disable-au-services --json`, przed/po CIM Win32_Service, JSON apply i oba wyniki restore. Jeżeli dostawca zwraca Win32, wpis `failures` zawiera jego kod, HRESULT zmapowany i oryginalny HRESULT wyjątku. Wcześniejsze odmowy mają historyczne wartości. Pomiary `StartMode` i `State` mają odrębne kryteria.
- Nieobecna rewizja to brak okazji do pomiaru. Niedostępny dostawca, niepełne wyszukanie, odmowa natywna i błędny plik zachowują swoje kody i dowody. Dla awarii dysk/sieć ograniczenia dobiera właściciel. NTFS i inny build są opcjonalnymi porównaniami dla konkretnego pytania technicznego.

[Stage 09 na 26300.10075](https://github.com/iGom/wumgr/tree/bbf1fd738a1c837a0c57616189b9f2d4b9a6d736/validation/stage-09/owner-26300.10075) · [Próby właściciela](MANUAL.md)
