# WuMgr · zgodność i procedury weryfikacji

## Stage 11 · dystrybucja z 17 grudnia 2026

W obu przypadkach źródła to `0a391e331865c39b1df3718443ab0359707fb953`. Środowisko docelowe to główny LTSC 2024 x64 z systemowym ReFS na zwykłym koncie. Skrypt właściciela zapisze zmierzony build, rolę i systemy plików. Minimalny build API i próg CA1416 pozostają na 26100.0.

| ID | Warunek | Oczekiwany wynik | Rzeczywisty wynik startu | Dowód właściciela do zebrania |
|---|---|---|---|---|
| 11-launch-self-contained | Dołączony runtime .NET 11 | Zgodne sumy, bieżący token, czytelne Overview, F10 i exit 0 | PENDING_MANUAL_VALIDATION | `self-contained.result.json` |
| 11-launch-framework-dependent | Dostępny .NET Runtime 11 x64 | Zgodne sumy, bieżący token, czytelne Overview, F10 i exit 0 | PENDING_MANUAL_VALIDATION | `framework-dependent.result.json` |

[Raport statyczny oraz SHA-256](validation/stage-11/README.md) · [Próba właściciela](build/stage-11/OWNER.md)

## Stage 10 · odbiór końcowy 17 grudnia 2026

Właściciel zatwierdził przejście do Stage 11. Macierz bazowa po retestach obejmuje 41 PASS i 1 OWNER_CLOSED (FIX-10, zachowany wynik formalny sieci). Osobno potwierdzono A/B/A2 dla polityki PFN na Enterprise N 26300.9974 i siedem faz retestu f0c4dc9 na LTSC 26300.10253 z ReFS. Przywrócono AutoDownload=2, CSP obu rodzin do 0 i App Installer Full 1.30.320.0 w odpowiednich środowiskach.

Do późniejszej walidacji przechodzą tylko dwa dodatkowe przypadki, ze statusem `PENDING_MANUAL_VALIDATION`. Są to rzeczywista oferta `exact_fe3` oraz odmowa `stale_metadata` na wygasłym korzeniu Pending. Wznawiać przy odpowiedniej ofercie. Wcześniejsze wpisy opisują stan poszczególnych pomiarów. [Rozliczenie Stage 10](validation/stage-10/FINAL.md) · [Macierz](validation/stage-10/final-matrix.csv) · [Retest LTSC](validation/stage-10/remediation/owner-f0c4dc9-ltsc.md) · [Polityki](validation/stage-10/remediation/owner-10-effect-r4.md)

## LTSC 26300.10248 · pomiary 981c27d

Systemowy ReFS, StandardUser, PS 7.7.1. Właściciel potwierdził FIX-19 dla zwykłego przygotowania i instalacji, FIX-22 dla rejestracji zwykłej i odroczonej, wybór unikalnego Main i Full oraz wybór Stub w FIX-21. Instalacja Stub została zablokowana przed WUA. Formalny FAIL referencji WinRT w PS7, PASS conhost, otwarty exact_fe3 i dokładne akcje korzenia w TUI zachowują własny zakres. [Macierz pomiarów](validation/stage-10/remediation/owner-981c27d-ltsc-r2.md)

## Enterprise N 26300.9974 · stan polityki przed A2/After

Na systemowym NTFS, przy AutoDownload=4, właściciel potwierdził funkcjonalny wynik B dla Phone Link i kontroli Cross Device. Po rollbacku CSP zaczął okno A2. Pełne A/B/A2 ma status `PENDING_MANUAL_VALIDATION`. [Checkpoint r3](validation/stage-10/remediation/owner-10-effect-20261210-r3.md)

## Historyczny plan po 07D

Kontrola nowej generacji Stub w osobnych workspace, dokładna instalacja tej odmiany, dowód po każdej próbie, żywa oferta exact_fe3 i akcje korzenia w TUI mają status `PENDING_MANUAL_VALIDATION`. Poprawiony kolektor działa z PS7 i deleguje niezależny odczyt WinRT do systemowego Windows PowerShell 5.1 x64 na tym samym koncie. [Procedura i dowody](build/stage-10/RETEST.md)

## Zakres historycznego odbioru źródła 981c27d

W nowych binariach właściciel sprawdza wybór wariantu i źródło metadanych, stan po odroczeniu rejestracji oraz cztery zmiany interfejsu. Próby mają status `PENDING_MANUAL_VALIDATION`. Odczyt pending wykorzystuje wykrywany przy wywołaniu eksport z systemowego AppXDeploymentClient. W razie braku eksportu, innego HRESULT lub rozbieżności explicit/implicit SID wynik pozostaje nieznany. Produkt nie polega na określonym UBR. Własność pakietu i sesję procesu odczytuje oddzielnie. Użytkownik sam zapisuje pracę i zamyka aplikację, a późniejszy odczyt może wykazać systemowe ukończenie rejestracji. [Macierz](build/stage-10/MATRIX.md)

## Pomiary e64263f · Enterprise N / NTFS

Xbox TCUI zakończył natywną instalację i odczyt Main. CbsAfter potwierdziło rzeczywiste usunięcie LCU przez WuMgr po restarcie. Snipping Tool ukończył odroczoną rejestrację po wcześniejszym niepowodzeniu operacji WUA. Build po restarcie 26300.9974. Odbiór starszych funkcji na LTSC/ReFS zachowuje dotychczasowy zakres. [Dowody i statusy](validation/stage-10/remediation/owner-e64263f-20261208.md)

## Zakres odbioru FIX-19 i FIX-20

| Środowisko lub dowód | Potwierdzenie | Otwarta próba |
|---|---|---|
| LTSC 2024 x64, 26300.10075, systemowy ReFS, XboxTest bez elewacji | Rzeczywiste odpowiedzi A/B dla Terminal i Runtime2, pięć dokładnych rewizji po rozszerzeniu zapytania | Bieżąca stosowalna oferta, ponowny odczyt cache i plany CLI/TUI na poprawionym kliencie |
| Enterprise N x64, systemowy NTFS, administrator | Natywny DISM zwrócił 3010, po restarcie 26300.9974. Wcześniejsze usunięcie .NET przez WuMgr zakończone bez restartu | WuMgr, kwalifikacja LCU z MumX, receipt sprzed restartu oraz niezależny stan po restarcie |
| LTSC, conhost | Działające sortowanie i zakresy myszy w poprzednim pomiarze | Widoczność Menu, kontekst wiersza, szczegóły oraz formalny FIX-07 dla poprawionego zestawu |
| Windows Terminal Canary | Osobny odczyt konsolowy zaobserwował F3 | Poprzednie PENDING/FAIL i decyzja OWNER DEFERRED zachowane |

Nowe obserwacje mają status `PENDING_MANUAL_VALIDATION`. Walidator zapisuje rzeczywisty system, rolę i wolumin. Dostępność odpowiedniej oferty wyznacza środowisko danego pomiaru. [Macierz z identyfikatorami](build/stage-10/MATRIX.md) · [Dowody wcześniejszego pomiaru](validation/stage-10/remediation/owner-a04e166-r5.md)

Nowy pakiet ma źródło `e64263fde433b2af97cc141832c04b0fac54e802`. CI potwierdziło Release win-x64 oraz odtwarzalne testy przenośne obu formatów CBS i odpowiedzi XML FE3 A/B. [Dowód statyczny i jednostkowy](validation/stage-10/remediation/ci-20261207-r5.json)

## Pomiary a04e166 · 7 grudnia

Na Enterprise N/NTFS właściciel odebrał FIX-10 i 10-uninstall dla pakietu .NET. Dla LCU natywny rollback przeszedł po restarcie na 26300.9974. W tej próbie WuMgr zwrócił servicing_ineligible przed mutacją. Na LTSC/ReFS 26300.10075 porównanie FE3 potwierdziło brak plików przy pustych listach protokołu. F3 i oba zakresy myszy działały w conhost. Canary i pełny Interaction są odroczone. [Źródła i granice pomiarów](validation/stage-10/remediation/owner-a04e166-r5.md)

## Źródła poprzedniego pakietu Stage 10

Właściciel otrzymuje win-x64 z `a04e166d676aa5a506af7b72c5323b369613ebb8`. CI na Windows sprawdziło kompilację, publikację, testy przenośne oraz integralność pakietu. Bilans jednostkowy wynosi 120/120. Rzeczywiste wyniki Windows dla tej wersji czekają na pomiary właściciela w LTSC/ReFS bez Store i Enterprise N/NTFS ze Store. Każda próba zapisuje build, rolę, wolumin, host i źródła w raporcie. [Dowód CI](validation/stage-10/remediation/ci-r6.json) · [Odbiór właściciela](build/stage-10/RETEST.md)

## Odbiór zmian po r6

FIX-10, FIX-07/17, interakcje myszy, CBS/DISM i apps updates wymagają odbioru właściciela na nowych binariach. Dla Xbox Identity Provider dodatkowa próba referencyjna potwierdza zwykły download bez force i dwie metadane zasobów po transferze. Częściowy brak mapowania frameworków oraz wcześniejsze błędne argumenty pozostają w dowodach. [Pomiary Xbox](validation/stage-10/remediation/owner-xboxidentity-20261206.md) · [Nowe próby](build/stage-10/RETEST.md)

## Delta r6 · Enterprise N/NTFS i LTSC/ReFS

Na 26300.10075 właściciel odebrał FIX-01, FIX-13 i FIX-18. Niezależne odczyty i pomiary CBS/DISM oraz DisplayCatalog/FE3 na Enterprise N mają status REFERENCE PASS. Próby nowych ścieżek WuMgr wymagają oddzielnej walidacji. Stage 10 OPEN. 10-effect OWNER HOLD. [Dowody i granice odbioru](validation/stage-10/remediation/owner-20261206-r6.md)

## Delta właściciela · 6 grudnia 2026

Stage 10 OPEN. Enterprise N 26H2 x64 na NTFS z Microsoft Store stanowi drugie środowisko pełnej walidacji obok LTSC/ReFS bez Store. Pomiary rozróżniają 26300.9974 i 26300.10075. Historyczna macierz 42 ma 38 PASS, 2 FAIL i 2 PENDING. Na źródle `765b126` instalacja WUA Defender i polling mają funkcjonalny PASS, predykat historii FAIL. W Canary F3 dotarł do osobnego odczytu Win32, a w próbie TUI na poziomie driver-key odczytano tylko F2. Timeout transferu Enterprise N ma FAIL, a błąd dostawcy po 54 min 18 s dokumentuje ETL. FIX-18 ma zidentyfikowany mechanizm awarii gettera; wynik na wadliwej rewizji po poprawce jest otwarty.

**10-effect jest wstrzymany decyzją właściciela.** Poprzedni eksperyment LTSC został przerwany, rollback zakończył się PASS. FIX-09 Reserved Storage 7/7 i DCAT CatalogCompare 8/8 są zamknięte. Osobne pomiary WPN potwierdziły rejestrację handlera przy pierwszym Show. [Handoff obu platform](validation/stage-10/remediation/owner-enterprise-n-20261206.md) · [Wyniki WPN](validation/stage-10/remediation/owner-wpn-20261204.md)

## Pakiet do pomiaru po r5

Build win-x64 z `765b12627f32befde48b86c52ee84c16b08a28c8` przeszedł 114/114 testów zarządzanych i obie grupy asercji PowerShell. Kompilacja Release zakończyła się bez ostrzeżeń i błędów. F3 w Canary oraz rzeczywiste odczyty kolektora po instalacji mają status `PENDING_MANUAL_VALIDATION` dla tych binariów. [Macierz prób](build/stage-10/MATRIX.md) · [Raport CI](validation/stage-10/remediation/ci-r5.json)

## Historyczny stan Stage 10 OPEN · obserwacje właściciela r5

Na LTSC 26300.10075 z systemowym ReFS potwierdzono instalację WUA KB2267602 rev 200. Odczyt Event 2000 potwierdził obie sygnatury. Automatyczny kolektor FAIL. W Canary właściciel potwierdził brak reakcji F3/Ctrl+F3 oraz przejęcie gestów z Shift przez host. W conhost oba skróty i gesty działały. Odczyt ToastNotifier.Setting zakończył się 0x80070490 przed utworzeniem i wysłaniem powiadomienia. Historyczna macierz 42 przypadków pozostaje na poziomie 38 PASS, 2 FAIL i 2 PENDING_MANUAL_VALIDATION. [Pomiary r5](validation/stage-10/remediation/owner-r5.md) · [Raport WPN](validation/stage-10/remediation/owner-fix13-wpn.md)

## Wcześniejsza walidacja właściciela r4

Na `b37a16c67f882719b69b432cbc102c7e460649d8` właściciel potwierdził grupy, dane History, tytuł w Resolving, role Power Users, kopiowanie, zakresy z klawiatury, zadanie bez okna i 9/9 kryteriów natywnej konfiguracji. Odczyt i plan DISM były zgodne na systemowym ReFS. W TUI zawiodły F3 oraz zakresy myszy. Trzy skany z pending=1 zakończyły się powodzeniem, a powiadomienia błędem 0x80070490. Etap pozostaje otwarty z **38 PASS, 2 FAIL i 2 PENDING na 42**. `10-effect` jest jedyną aktywną próbą. Właściciel odłożył zakończenie A. Oddzielne wyniki napraw oraz `10-native-settings` nie zwiększają mianownika. [Raport r4](validation/stage-10/remediation/owner-r4.md) · [Macierz z przypisaniem źródeł](validation/stage-10/remediation/owner-r4.csv)


## Pakiet poprawek po r4

Źródła `0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1`, CI `47098306511` SUCCESS. 113/113 testów zarządzanych i osobny test predykatów Defender PASS, 0 ostrzeżeń i błędów. CI sprawdziło 254 wpisy ZIP i 7 obrazów PE/AMD64. SHA-256 wewnętrznego pakietu `9979a01faf3f93609f5b2548bf608304eae130f63491fb87b6d9a45f318b336b`. Natywny odbiór nowych zmian ma status `PENDING_MANUAL_VALIDATION`. [Pakiet](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15713897668) · [Mały raport CI](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15715550282) · [Raport FIX](validation/stage-10/remediation/README.md) · [Instrukcja właściciela](build/stage-10/RETEST.md)

## Wcześniejszy odbiór Stage 10 · r3

38 PASS, 2 FAIL, 2 PENDING na 42 scenariusze. Próby Windows wykonał właściciel na `3027874593c854f9be77bb4fbd4a885cc4ac7089`, LTSC/ReFS 26300.10075. Osobny build `8a7fcd4efd6c586c9e5e1f8adaf004ea8a0669e7` ma identyczny kod aplikacji i własną certyfikację CI (107/107). Zaliczono R1 portable, deploy z zależnością, rozpoznanie brakującego frameworka po BlockMap i natywne anulowanie drugiej pozycji. 10-disk zachowuje PASS. Wykonane próby FIX-02–05/11/14/15 są odebrane w zmierzonym zakresie.

Otwarte FAIL: 10-network i 10-notice. PENDING_MANUAL_VALIDATION: 10-uninstall (WU 0/12, MU 0/17 kwalifikujących się) oraz 10-effect (okno A/B/A2 na poprzednim buildzie). Retest bez sieci dopiero po A/B/A2. Eksperyment Reserved Storage po walidacji Stage 10 i oknach CSP. [Raport właściciela](validation/stage-10/remediation/owner-r3.md) · [Stan 42 scenariuszy](validation/stage-10/remediation/owner-r3.csv)


**Stan na koniec Stage 01, 29 listopada 2026.** Istnieje udokumentowany udany eksport oryginalnego Gaming Services z DCAT na zmodyfikowanym LTSC z systemowym ReFS i bez aplikacji Store. Osiągnięto go przez WUA COM w sesji użytkownika. Klasycznego WuMgr ani przyszłego EXE nie uruchomiono w ramach tego audytu.

**Pomiar Stage 02.** Oryginalny WuMgr `1.1.2` zbudowano i uruchomiono na runnerze Windows Server 2022 Datacenter x64, build `20348.5870`. Wyniki dotyczą klasycznej aplikacji .NET Framework 4.6.1. Odbiór zmodernizowanej aplikacji opisuje pomiar Stage 03 na głównym kliencie. [Wyniki i artefakty B0–B6](baseline/stage-02/README.md)

**Stage 03 zakończony — PASS.** Build potwierdził .NET 11, ref pack 28000.87, analizę od 26100.0 i publikację self-contained. Właściciel odebrał środowisko kompilacji oraz sprawdzone przypadki uruchomieniowe na głównej konfiguracji projektu. [Wyniki](validation/stage-03/results.json) · [Log aplikacji](validation/stage-03/owner-26300.10075/application.txt)

## Zakres wsparcia

| Przedmiot | Decyzja lub wynik | Zakres potwierdzenia |
|---|---|---|
| System i architektura WuMgr | Windows 11 od 24H2, w tym LTSC 2024, x64. Minimum `10.0.26100.0`, jedyny RID `win-x64`. | Docelowy próg API i analizatora. Odbiór Stage 03 na wspólnej bazie serwisowej ma wynik PASS na 26300.10075. |
| Kompilacja minimalnego projektu | Na .NET SDK `11.0.100` domyślna konfiguracja `net11.0-windows10.0.28000.0` zgłaszała `NETSDK1140`. Po ustawieniu **obu** właściwości `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true` projekt skompilował się bez błędów. | Wynik eksperymentu właściciela projektu. Rzeczywiste zależności WuMgr i COM objęto późniejszą walidacją Stage 03. |
| Wyłączone platformy | Windows 10 (w tym LTSC), wcześniejsze systemy, Windows 11 sprzed 24H2, x86 i ARM64. Windows Server pozostaje poza zakresem docelowego klienta. | Wydania i testy zgodności obejmują wyłącznie wskazaną platformę. Warstwy zgodności dla wyłączonych platform są poza zakresem projektu. |

TFM wskazuje API dostępne podczas kompilacji. `SupportedOSPlatformVersion=10.0.26100.0` określa dolną granicę analizatora, a `CA1416` ma rangę błędu. Microsoft potwierdza wspólną gałąź serwisową 24H2, 25H2 i 26H2 oraz udostępnienie 26H2 przez eKB. Właściciel uznał pomiar 26300.10075 za wystarczający do odbioru Stage 03. [Konfiguracja MSBuild](ARCHITECTURE.md#konfiguracja-stage-03) · [Microsoft, Windows Insider Blog](https://blogs.windows.com/windows-insider/2026/08/27/releasing-windows-11-version-26h2-to-the-release-preview-channel/)

## Materiał dowodowy projektu Windows

Nazwy i sekcje wskazują oryginalne raporty dostarczone przez właściciela projektu. Oznaczenie **pomiar** opisuje wcześniejszą próbę udokumentowaną w takim raporcie. Źródłem tego audytu są raporty MD. Prywatne logi, identyfikatory hosta i binaria pozostają w materiałach źródłowych projektu Windows.

| Raport | Zaobserwowane zachowanie | Granica wniosku dla WuMgr |
|---|---|---|
| R1 · `GamingServices-DCAT-WUA-APPXBUNDLE-recovery-2026-11-28.md`, rozdz. 3, 6–10 | Standardowe konto z zarejestrowanym Gaming Services odzyskało znany WUA pakiet. Zmienił się termin podpisanego adresu, eksport i porównanie bloków powiodły się. | Przypadek referencyjny dla wyszukiwania, pobrania i eksportu. Scalonej wersji skryptu zamieszczonej w raporcie nie uruchamiano jako odrębnego testu. |
| R2 · `GamingServices-2026-11-28-raport.md`, „Aktualizacja, rejestracja i usługi” | Natywna poranna instalacja przez orkiestrator zrobiła staging i rejestrację dla jednego konta. Po aktualizacji zmieniły się katalog pakietu i konfiguracja usług. Dwie gry odzyskały możliwość startu po przywróceniu wcześniejszych uprawnień. | Fazy wdrożenia mają własne wyniki. Start aplikacji po instalacji i problemy FF1 na innym woluminie to oddzielne obserwacje. |
| R3 · `Xbox-Game-Pass-LTSC-2024-XboxTest-isolation.md`, rozdz. 1, 4, 9 i 13–14 | Rejestracje i widoczność tej samej rodziny różniły się między kontami. Aplikacja/usługa mogła ponownie zarejestrować pakiet. Test AppLocker wycofano. | Inwentarz wymaga jawnego podmiotu i czasu. Stan main, bundle, resource i provisioning trzeba odczytywać oddzielnie. |
| R4 · `Xbox-Game-Pass-LTSC-2024-GamingServices-fix.md`, rozdz. 1–3 i 5 | Zmodyfikowany Windows 11 IoT Enterprise LTSC, system i pakiet na ReFS. Brak `Microsoft.WindowsStore` oraz `Microsoft.StorePurchaseApp`. Zestaw dwóch wpisów uprawnień przywrócił start gier. | Obejście jest zależne od pakietu, wersji i konta. Późniejsza identyfikacja hosta podaje build 26300.10075. Numer 26100.10068 był wersją narzędzia DISM. |
| R5 · `GamingServices-ReFS-gameflt-checkpoint-2026-11-26.md`, rozdz. 4–5 | W VM z NTFS próba A/B/A wykazała wpływ instancji `gameflt` na tworzenie procesu bootstrappera. Na badanym hoście filtr odrzucał podłączenie do ReFS. | Dotyczy ścieżki uruchamiania Gaming Services i badanej wersji sterownika. Eksport WUA na ReFS mierzy inne zachowanie. Przy rozbieżności danych hosta stosować późniejsze R2–R4. |
| R6 · `AppX-MSIX-repair-notes.md`, rozdz. 1–4 | Brakujący komponent, niespójny stan rejestracji jednego użytkownika i stan AppXSvc mogły powodować osobne błędy wdrożenia. | Zachować zewnętrzny i wewnętrzny HRESULT, ActivityId i fazę błędu. Naprawy StateRepository lub uprawnień systemowych wykraczają poza operację zarządzania pakietem. |
| R7 · `gameflt-GamingServices-ETW-raport.md`, rozdz. 1–3 | Ślad rozróżnia utworzenie procesu, powiadomienie woluminu i start usług. Część przypisań procesów wynika z korelacji czasowej. | Sama aktywność usługi nie stanowi potwierdzenia instalacji ani zmiany wersji. |

## Przypadek referencyjny DCAT

| Parametr | Wartość z R1 |
|---|---|
| System i konto | `IoTEnterpriseS`, 26H2, x64, `10.0.26300.10075`, standardowe konto testowe z rejestracją pakietu. `C:` system i pakiet na ReFS, `X:` gry na NTFS. Infrastruktura WUA i AppX dostępna mimo braku obu aplikacji Store. |
| Usługa i aplikacja | DCAT `855E8A7C-ECB4-4CA3-B045-1DFA50104289`, Product ID `9MWPM2CQNLHN`, PFN `Microsoft.GamingServices_8wekyb3d8bbwe`, AppCategoryID `f2ea4abe-4e1e-48ff-9022-a8a758303181`. |
| Graf, wszystkie rewizje WUA = 1 | Install `2d428cd9-07b5-427c-9d5b-1afc7f932fa5` → Bundle `8a3c3a46-6e3f-43a3-b383-9e1aee056faf` → Content `cff62ecb-d462-49e8-b855-731da2cd6b0b`. Bundle odwołuje się też do .NET Native Framework/Runtime 2.2 i VCLibs 140. |
| Odczyt | `ssOthers=3`, ten `ServiceID`, `SearchScope=2`, `Online=false`, `IncludePotentiallySupersededUpdates=true` i `CategoryIDs contains '<AppCategoryID>'`. Brak oczekiwanych wyników bez właściwego zakresu. |
| Transfer | Już zainstalowany Content, `IUpdateDownloader.IsForced=true`, `GetUpdateResult(0)` dał `ResultCode=2` i `HRESULT=0x00000000`. Po ponownym odczycie tego samego liścia podpis CDN miał późniejszy termin `P1`. Sam skan online nie odnowił podpisu w tej próbie. |
| Eksport | `IUpdate.CopyFromCache(katalog, false)` na Content wyeksportował `b2b26bce-e375-489a-81dd-76bfd58c0357.appxbundle`, **205 431 552 B**. Operacja odzyskania przebiegła bez instalatora. |
| Tożsamość i integralność | Manifest `Microsoft.GamingServices`, wersja `39.119.20001.0`, dwa pakiety aplikacji (x64 i arm64), 100 zasobowych. SHA-256 `ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab`. SHA-1/FileId `8d05d6a2c37ac36f05acdf940b0f15bab281c37c`. CRC archiwum i 6270/6270 bloków SHA-256 zgodnych. |
| Metadane | Drugi URL dostarczył archiwum 250 109 B z `BlockMap.xml`, format `AppxWUBlockTable`. Rozmiar bloku 32 768 B, ostatniego 8960 B. Wewnętrzny `AppxBlockMap.xml` i skrót DO pieceshash mają inne znaczenie. |

**Do sprawdzenia.** R1 stwierdza obecność `AppxSignature.p7x`. Pełna weryfikacja zaufania podpisu Windows pozostaje otwarta. `PackageContentId` powtórzył się dla innej wersji. Nie ustalono ogólnej dostępności wersji nieznanych danemu klientowi. **Hipotezy** dotyczą wpływu poprzedniego pakietu GDK i ustawień rollout na kwalifikację do oferty. Nie są warunkami implementacji. Oryginalną instalację orkiestratora i późniejsze pobranie przez użytkownika udokumentowano osobno. R1 nie testował nowego backendu ani pełnego cyklu instalacji przez WuMgr.

**API.** Microsoft dokumentuje wymuszenie pobrania również dla zainstalowanej aktualizacji i eksport poszczególnych elementów bundle. WUA może otrzymać tylko zawartość potrzebną na danym komputerze. Archiwum konkretnego APPXBUNDLE w R1 było kompletne. Kompletność kolejnego payloadu trzeba sprawdzić. [IsForced][forced] · [CopyFromCache][copy] · [BundledUpdates][bundles]

## Wynik Stage 03 na kliencie 26300.10075

Głównym środowiskiem projektu jest zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, build `26300.10075`, systemowy wolumin `C:` na ReFS, bez `Microsoft.WindowsStore` i `Microsoft.StorePurchaseApp`. Edycja, build, architektura, runtime i token pochodzą z logów. Bazową edycję LTSC, zastosowanie eKB, system plików i brak obu pakietów dla tej sesji potwierdził właściciel. Wynik **PASS na systemowym ReFS** dotyczy każdego wykonanego przypadku w poniższej tabeli.

| Przypadek | Wynik i zakres dowodu |
|---|---|
| Identyfikacja | Windows 11 IoT Enterprise LTSC (`IoTEnterpriseS`), x64, build 26300.10075, .NET 11.0.0. Diagnostyka działała w MTA z podniesionym tokenem. Cztery hashe w raporcie zgadzają się z manifestem i binariami `85d1511` z checkpointu `852c1d2`. |
| Pomoc i terminal | **PASS**. Pomoc aplikacji i diagnostyka zwróciły 0. Wszystkie 20 kroków ukończono, w tym otwarcie i zamknięcie Terminal.Gui 2.6.0 oraz render Spectre.Console. |
| WUA i Harmonogram | **PASS**. Odczyt `searchScopeDefault`, ustawienie `Online=false` (pole `true` jest wynikiem sprawdzenia negacji), callback na wątku 3, `EndSearch` z `orcSucceeded`, 3 oferty z lokalnych metadanych, BSTR `WuMgr.Stage03` oraz `CleanUp`. Połączenie z Harmonogramem i odczyt folderu głównego powiodły się. |
| Aplikacja i listy | **PASS**. Właściciel potwierdził start formularza i działanie list. Aplikacja zgłosiła WUA 8.0 (1512.2611.3032.0), cztery usługi, w tym GUID DCAT Prod. Dwa skany wypisały po 20 tytułów oraz po 0 pozycji oczekujących. Log nie podaje stanu każdego tytułu ani wybranego dostawcy tych skanów. |
| CAB | **PASS** dla zgłoszonego pobrania, konfiguracji usługi i rozpoczęcia wyszukiwania. HTTP OK i nagłówek Content-Length 690399498. Wynik końcowy skanu CAB ma status `PENDING_MANUAL_VALIDATION`. |
| Dalszy zakres | Obserwacja menu Alt+Spacja i zasobnika, zakończenie skanu CAB, skan aplikacji DCAT per-user, pobieranie i instalowanie ofert mają odrębne przypadki funkcjonalne. |

[Pomiar właściciela](validation/stage-03/owner-26300.10075/manual.json) · [20 kroków](validation/stage-03/owner-26300.10075/probe.json) · [Log aplikacji](validation/stage-03/owner-26300.10075/application.txt) · [Weryfikacja i sumy](validation/stage-03/results.json)

## Stage 09 · polityki na głównym LTSC/ReFS

| Funkcja | Zakres odbioru właściciela | Stan |
|---|---|---|
| AutoDownload | LocalGPO i HKLM Absent → DWORD 2 → Absent | **PASS** na 26300.10075. Pozostałe warianty GPO wg dowodu. |
| Device CSP DoNotUpdate | SYSTEM, Gaming Services 0 → 1 → 0, GamingApp zachowany | **PASS** dla odczytu, zapisu i rollbacku. |
| Automatyczne aktualizacje bez Store | WUA Event 41 i AppX Stage/Register po rollbacku, 39.119.20001.0 → 39.119.25001.0 | Potwierdzony cykl po rollbacku. Pełne behawioralne A/B/A′ **PENDING_MANUAL_VALIDATION**. |
| SCM, WUA, WSUS | WUA przywrócił pierwotny Hidden, SCM odzyskał konfigurację po częściowym wykonaniu, WSUS wykrył konflikt i odzyskał stan po 0x80070020 | **PASS** w wymienionych granicach. Runtime WaaSMedicSvc różnił się od stanu wyjściowego. |
| Focus08 i TUI | Pole wejściowe WT/conhost oraz read-plan-cancel-history; odmowy dla dwóch liści w CopyFromCache | TUI i diagnostyka **PASS**, oba eksporty **FAIL**. |

Windows CI dla `a090cae` wykonało Release x64, 82/82 testów jednostkowych, kontrolę czterech PE oraz CRC i SHA-256 238 wpisów. [Raport kompilacji](validation/stage-09/results.json) · [Ręczna walidacja Stage 09](build/stage-09/MANUAL.md)

## Stage 08 · pobieranie, eksport i instalacja

| Zakres | Dowód i status |
|---|---|
| Kompilacja i testy domenowe `506a049` | **PASS w CI**. Release x64, 0 ostrzeżeń i błędów, 73/73 testów jednostkowych. Kontrola statyczna czterech obrazów PE oraz CRC i SHA-256 239 wpisów ZIP. [Pomiar CI](validation/stage-08/results.json) |
| R1 z wcześniejszego raportu właściciela | Pomiar zewnętrzny. Wymuszony download zainstalowanego liścia, nowe P1, CopyFromCache, 205431552 B, SHA-256 i 6270 zgodnych bloków. Raport odnotował obecność podpisu. |
| WuMgr na głównym ReFS | PASS: wymuszony transfer zainstalowanego liścia 39.118, lokalna weryfikacja oryginału R1 z zaufaniem Windows i odmowa przy złym SHA. Eksport liścia 39.118 zwrócił 0x80070005 także w bezpośrednim COM. |
| TUI i odporność | PASS dla zaznaczenia, dwóch transferów, anulowania pierwszej pozycji, ponowienia, wyniku częściowego oraz busy. Późniejszy Focus08 potwierdził naprawę pola PFN w obu hostach. |
| Focus07 | 4 PASS, 1 FAIL referencji DISM administratora; 2 PASS czytelności obu hostów. Zgodne wszystkie pary staged i diagnostyka zakresu SYSTEM. |

[Częściowy odbiór Stage 08](validation/stage-08/owner-26300.10075/README.md)

[Zbiorcza procedura i oczekiwane pomiary](build/stage-08/MANUAL.md)

## Stage 07 · konteksty na głównym LTSC/ReFS

| Nowa funkcja | Kryterium na rzeczywistym kliencie | Status |
|---|---|---|
| Pierwszy pakiet win-x64 (`4f4f001`) | Release 0 ostrzeżeń i błędów, 59/59 jednostkowych, cztery nagłówki PE, 237 pozycji manifestu, 238 wpisów ZIP z kontrolą CRC oraz SHA-256 | **PASS w CI**. [Raport](validation/stage-07/results.json) |
| Uruchomienie poleceń z `4f4f001` | Dwa różne SID, sesje 2 i 3, w sesji 3 również z aktywną grupą administratorów. We wszystkich 20 odpowiedziach exit 1, `Access is denied.`, HRESULT `0x8013150A`. | **0 PASS, 20 FAIL, 4 `PENDING_MANUAL_VALIDATION`** w trzech raportach skryptu. Trzy obserwacje TUI/UAC mają osobne, niewypełnione CSV. [Raporty](validation/stage-07/owner-26300.10075/summary.json) |
| Poprawiony token e592922, LTSC 26300.10075 systemowy ReFS | Cztery tokeny zgodne z pomiarem referencyjnym | PASS |
| Zakresy WUA/DCAT | Trzy tokeny użytkowników, poprawne osobne wyniki obu zakresów. SYSTEM zachował MachineOnly, CurrentUserOnly zwrócił 0x80240045, exit 5 dla obu zapytań łączonych. | PASS dla tokenów użytkowników. Dwa historyczne FAIL dotyczyły oczekiwania pełnego sukcesu SYSTEM. Obie diagnostyki Focus07 dla tego samego HRESULT, liczności null i zachowanego MachineOnly mają PASS. |
| Registered, staged, provisioned | 107 rejestracji innego SID zgodnych, po 374 stanów i pięć Staged w dwóch tokenach. 11 rodzin zgodnych z DISM pod SYSTEM. | PASS dla rejestracji, enumeracji i porównania provisioned pod SYSTEM. Historyczne dwa FAIL referencji staged. Po poprawieniu odczytu SID pełne pięć par ma PASS na obu tokenach. FAIL referencji DISM administratora pozostaje w historii. |
| TUI i UAC | Zakresy, tożsamość, ochrona innego SID | 3/3 funkcjonalne PASS. Historyczne białe tło. Po poprawce właściciel potwierdził 2/2 PASS w Windows Terminal i conhost. |

[Odbiór Stage 07](validation/stage-07/token-fix/owner-26300.10075/README.md)

[Zbiorcza procedura właściciela](build/stage-07/MANUAL.md)

## Stage 06 · natywne aplikacje na głównym LTSC/ReFS

| Funkcja | Dowód i status |
|---|---|
| Kompilacja i testy domenowe binariów Stage 06 | **PASS**. Windows Release x64, 0 ostrzeżeń i błędów, 41/41 testów jednostkowych lokalnie i w CI. Zweryfikowano zawartość ZIP, 14/14 sum i metadane PE wydanego zestawu. [Logi i wyniki](validation/stage-06/results.json) |
| Referencyjny APPXBUNDLE Gaming Services 39.119.20001.0, konto XboxTest | Historyczny pomiar R1 potwierdza trzy konkretne rewizje, frameworki oraz tożsamość archiwum i mapy. [Dokładne identyfikatory](#przypadek-referencyjny-dcat) |
| Inwentarz Stage 06 z `2f342db` | **PASS** na 26300.10075, zwykły token, C: ReFS, oba pakiety Store niezarejestrowane. 107 rejestracji PackageManager, 107 z Get-AppxPackage, zero różnic. |
| WUA lokalnie i online, dokładna rewizja i terminale z `2f342db` | **13/15 PASS** w procedurze i **4/4 PASS** w wypełnionym TUI CSV. Lokalnie 12 węzłów, 1 korzeń, 9 Unknown. Online 55 węzłów, 14 korzeni, 52 Unknown. Próba 15 potwierdziła obecność żądanej rewizji wśród 52 wierszy z 13 produktów. |
| 12-r1-frameworks | **FAIL** dla poprzednich binariów. Trzy frameworki były dziećmi Bundle, z pustym packageKind i relacją Bundled. Poprawka wiąże je z deklaracjami zależności Main x64. **PASS** dla `86e2e2c` na 26300.10075, bez elewacji. Trzy krawędzie Dependency zgadzają się z pełnymi tożsamościami, wersjami i architekturami zależności zarejestrowanego Main x64. |
| 13-r1-resource-metadata | `PENDING_MANUAL_VALIDATION`, przeniesiona do Stage 08. W obu zaobserwowanych grafach R1 Content miał pustą kolekcję zasobów. Wpływ wymuszonego pobrania na nowe metadane pozostaje do zmierzenia. |
| Skorygowane selektory i role | Regresja na zanonimizowanych danych właściciela obejmuje korzenie, rewizje, relacje i surowe metadane. **PASS** na LTSC/ReFS. PFN i Product ID wskazały 3 dopasowania i 12 węzłów z 55. Dokładna rewizja dała 1 dopasowanie i 4 węzły z 52. Zachowano pełne grafy. [Raport poprawki](validation/stage-06/correction/results.json) |
| Inne konta, staged/provisioned i transfer | Osobne przypadki Stage 07 i 08. Minimum platformy i próg CA1416 to 10.0.26100.0. |

[Wyniki właściciela](validation/stage-06/owner-26300.10075/summary.json) · [Oryginalny arkusz TUI](validation/stage-06/owner-26300.10075/tui.csv) · [Ukierunkowana procedura](build/stage-06/correction/MANUAL.md)

## Stage 05 · terminal

| Przypadek | Główne środowisko i zakres |
|---|---|
| SDK i publikacja nowego produktu | **PASS** w Windows CI z [7d28c96](https://github.com/iGom/wumgr/commit/7d28c966d9b5e8a95e2b6444146ea31afebfa18a). Release ma 0 błędów i 0 ostrzeżeń. Opublikowane trzy assembly produktu i konsolowy host są AMD64. Minimum API/CA1416 to 26100.0. |
| Kontrakty wspólnego backendu i parsera CLI | **PASS 29/29** lokalnie i w CI na danych jednostkowych. [Wyniki Stage 05](validation/stage-05/results.json) · [Logi](validation/stage-05/build-logs.zip) |
| Procesy CLI, plan, potwierdzenie, JSON i potoki | **PASS 15/15** na głównym 26300.10075, C: ReFS, zwykły token. Wykonano odczyty źródeł, lokalny skan, cache, polityki i stan usługi. [Manifest i kody](validation/stage-05/owner-26300.10075/manual.json) |
| Rzeczywista sesja TUI | **PASS 6/6**. Dziewięć sekcji, rozmiar, filtr, sortowanie, grupowanie, zaznaczenia, szczegóły, schowek, anulowanie zmiany ustawienia, ukończony skan/postęp/log i powrót przez F10. [Arkusz właściciela](validation/stage-05/owner-26300.10075/tui.csv) |
| Rozszerzona korelacja wersji sterowników z PnP, przerwanie aktywnego transferu i inne działania poza arkuszem | `PENDING_MANUAL_VALIDATION` w odpowiednich etapach i końcowej regresji. |
| Działania zmieniające system, zadania i hooki, przyszłe mechanizmy | Oddzielne próby w przypisanych etapach i Stage 10. Odbiór przejściowego formularza został zamknięty. |

[Procedura CLI/TUI](build/stage-05/MANUAL.md) · [Mapa F01–F15](ROADMAP.md#dalsza-walidacja-f01f15)

## Stage 04 · backend

| Przedmiot | Wynik | Dowód |
|---|---|---|
| Modele, import INI, wersjonowany cache, konkurencyjny zapis, wyniki rewizji, niepełne transfery | **PASS 13/13** lokalnie i w CI. Zarządzane dane, pliki tymczasowe i odpowiedzi HTTP z pamięci | [Wyniki](validation/stage-04/results.json) · [Zestaw jednostkowy](WuMgr.UnitTests/Program.cs) |
| Rzeczywisty backend Stage 04 na głównym LTSC/ReFS 26300.10075 | **PASS 11/11**. Standardowy token, .NET 11.0.0. Skan lokalny zwrócił 17 zainstalowanych i 3 ukryte, historia 177 zdarzeń. Ponowne otwarcie cache odtworzyło 20 tożsamości i wymagało świeżego skanu do mutacji. | [Log kroków](validation/stage-04/owner-26300.10075/backend.json) · [Manifest uruchomienia](validation/stage-04/owner-26300.10075/manual.json) |
| Docelowe API x64 od 26100.0 | CA1416 jako błąd podczas kompilacji | Porównanie zachowania konkretnej funkcji bez eKB jest opcjonalne. |
| Offline CAB do końca, instalacja/odinstalowanie, ukrycie, usługi, polityki i konteksty kont na głównym ReFS | `PENDING_MANUAL_VALIDATION` dla nowego backendu | Osobne obserwacje w F01–F15. Rozwinięcia DCAT, AppX i CSP pozostają w Stage 06–10. |

Osobno przesłany cache schematu v1 ma 15 unikatowych ofert Windows Update (12 zainstalowanych, 3 ukryte) oraz 177 zdarzeń historii. Lokalny skan diagnostyczny odczytał 20 ofert. Są to dwa odrębne zbiory, bez wspólnego identyfikatora skanu. Spośród zdarzeń historycznych 108 miało wynik powodzenia i 69 wynik błędu. To historia WUA urządzenia. W logu startowym formularza widać próbę `runas`. Właściciel potwierdził start i brak zauważonych regresji w sprawdzanym zakresie. Szczegółowe obserwacje F01–F15 przechodzą na docelowe interfejsy. [Zestawienie cache](validation/stage-04/owner-26300.10075/inventory-summary.json) · [Obserwacje źródłowe](validation/stage-04/owner-26300.10075/observations.csv)

## Macierz środowisk i ograniczeń

| Środowisko / funkcja | Co wynika z dostępnych źródeł | Próba pozostała do wykonania |
|---|---|---|
| Windows 11 24H2 / LTSC 2024 x64, baza 26100 | Minimum platformy i CA1416 to `10.0.26100.0`. Odbiór platformy Stage 03 na wspólnej gałęzi serwisowej zakończony. | Dodatkowy pomiar na 26100.x bez eKB można powiązać z konkretną różnicą zachowania. |
| **Główny klient** · IoT Enterprise LTSC 2024 x64 z eKB 26H2, `26300.10075`, `C:` ReFS, bez Store i Store Purchase App | **Stage 03 PASS na systemowym ReFS** · start aplikacji i listy, pomoc, Terminal.Gui, Spectre.Console, źródła i lokalny skan WUA z callbackiem, Harmonogram zadań, pobranie CAB i początek skanu offline. Backend Stage 04 przeszedł 11/11 prób. W Stage 05 właściciel potwierdził 15/15 prób CLI i 6/6 obserwacji TUI. Stage 06 potwierdził 107/107 rejestracji i odczyty katalogu na obu ścieżkach. | Cztery konteksty, staging i porównanie provisioningu pod SYSTEM odebrane. Otwarty wynik końca skanu CAB, zasoby R1 i operacje instalacji, eksportu oraz polityk zgodnie z tabelami etapów. |
| Czysty LTSC bez Store, NTFS | Pomiar R5 dla opisanego procesu i filtra Gaming Services. | Opcjonalne porównanie przy hipotezie zależnej od woluminu lub środowiska. |
| Windows 11 24H2 lub nowszy, x64, NTFS, ze Store | Środowisko porównawcze. | Opcjonalny wynik przypisać do konkretnej różnicy funkcjonalnej. |
| Konto standardowe, admin z tokenem zwykłym/podniesionym, UAC z innymi danymi, SYSTEM | **Pomiar R1** dla jednego konta standardowego, log wewnętrznego skanu SYSTEM. **API** wiąże `CurrentUserOnly` z właścicielem procesu. | Powiązać wynik z SID/tokenem i identyfikatorem sesji. Sprawdzić izolację, odmowę i osobne pomiary dla administratora/SYSTEM. [SearchScope][scope] |
| Maszyna bez usługi DCAT, niesprawny AppXSvc lub WU odcięty przez zasady | **Pomiar R6** wskazuje rozdzielne awarie wdrożenia. Sam brak Store UI nie mówi, które API działają. | Zwracać błąd właściwej funkcji i utrzymać dostęp do działających funkcji. |
| WUA `IsHidden`, GPO Store, CSP `DoNotUpdate`, pin wersji | **Kod/API** opisują odpowiednio ukrycie oferty, globalną politykę i węzeł PFN. Brak pomiaru skuteczności `DoNotUpdate` na badanym LTSC. Brak potwierdzonego mechanizmu pinu wersji. | Porównać A/B/A z drugą rodziną kontrolną i rzeczywistą ofertą. |

## Procedury do wykonania na Windows

B0–B6 opisują historyczny baseline. Poniżej zapisano odbiór Stage 03 oraz procedury N1–N6 dla kolejnych funkcji. Na kontrolowanej maszynie testowej zapisać SHA programu, wersję i edycję Windows, architekturę procesu, tożsamość/typ tokenu, woluminy, obecność usług, czas UTC, źródło i wynik. W materiale publikowanym użyć stałych aliasów kont. Do prób zmieniających ustawienia lub instalację użyć odtwarzalnego środowiska i zapisać stan początkowy.

### B0 · oryginalny build

W PowerShell, w klonie forka na Windows, poniższa procedura tworzy osobny checkout przypiętego źródła. Wymaga pełnego MSBuild z Visual Studio/Build Tools, reference assemblies .NET Framework 4.6.1, narzędzi .NET Framework SDK z `tlbimp` i zarejestrowanych bibliotek typów Windows Update Agent oraz Task Scheduler. Zestaw VS 2017/MSBuild 15 odpowiada formatowi projektu. Do próby z nowszym pełnym MSBuild odnotować dokładną wersję i faktycznie dostępne ścieżki. [MSBuild i COM][msbuild] · [.NET Framework targeting packs][packs]

```powershell
$base = '2f02767cc1b7882cb2f913cc2a5ab5cfed733203'
git worktree add --detach ..\wumgr-baseline $base
if ($LASTEXITCODE -ne 0) { throw 'Nie utworzono checkoutu baseline.' }
Set-Location ..\wumgr-baseline
git rev-parse HEAD
$out = Join-Path $env:TEMP ('WuMgr-Baseline-' + (Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $out | Out-Null
$pf86 = [Environment]::GetFolderPath('ProgramFilesX86')
$vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
    Select-Object -First 1
if (-not $msbuild) { throw 'Wskaż MSBuild.exe z Visual Studio/Build Tools.' }
& $msbuild -version
$ref = Join-Path $pf86 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.6.1\mscorlib.dll'
Write-Output "Reference assemblies w standardowej lokalizacji: $(Test-Path $ref)"
foreach ($cfg in 'Debug','Release') {
    $log = Join-Path $out "$cfg.log"
    & $msbuild .\wumgr.sln /t:Build "/p:Configuration=$cfg" '/p:Platform=Any CPU' /v:normal /fl "/flp:logfile=$log;verbosity=diagnostic"
    if ($LASTEXITCODE -ne 0) { throw "Build $cfg nieudany. Zobacz $log" }
    $exe = Get-Item ".\wumgr\bin\$cfg\wumgr.exe"
    $exe.VersionInfo | Select-Object FileVersion, ProductVersion
    Get-FileHash $exe.FullName -Algorithm SHA256
}
```

Przy niestandardowym `TargetFrameworkRootPath` ustalić faktyczne reference assemblies z logu. Przy błędzie zachować nazwę zadania MSBuild, GUID/wersję biblioteki, bitowość i pierwszy błąd. Zachować zadeklarowany TFM dla buildu referencyjnego. Jeżeli worktree już istnieje, wejść do niego i sprawdzić SHA przed kontynuacją. Wynik B0 obejmuje oryginalne EXE, hash i log obu konfiguracji.

### B1–B6 · zachowanie oryginału

| Próba | Kroki | Co zapisać |
|---|---|---|
| B1 · start i konfiguracja (F12–F15) | W konsoli uruchomić `.\wumgr\bin\Release\wumgr.exe -console -help`, następnie bez flag. Zamknąć okno i sprawdzić stan procesu/tray. Osobno uruchomić `-tray`, wywołać drugą instancję i wrócić do widoku. W katalogu testowym dodać nieszkodliwe narzędzie użytkownika, tłumaczenie i reguły KB. | Argumenty, wynik GUI/wyjście, użyty katalog, efekt drugiej instancji, rodzaj tokenu, odczyt starych INI. Tryb zwykłego użytkownika sprawdzić także po odrzuceniu elewacji. |
| B2 · źródła i listy (F01–F04, F09) | Odczytać zarejestrowane usługi WUA. W formularzu wykonać skan WU, a przy dostępności MU i zarządzanego WSUS. Osobno wykonać lokalny skan ze znaną wersją `wsusscn2.cab` w `Updates`. Otworzyć History, Installed i Hidden. Użyć filtra, sortowania dat/rozmiarów, grupowania i wybrać kilka pozycji. | ID i faktyczne źródło, hash/datę CAB, status, zanonimizowane rekordy, widoczny wynik i błędy. Listy z różnych usług mogą się różnić. |
| B3 · transfer i instalacja (F05–F07) | Na VM wybrać nadającą się aktualizację. Najpierw samo pobranie WUA, potem instalacja z widoku, sprawdzenie historii i potrzeby restartu. Osobno sprawdzić tryb ręczny i WUSA dla obsługiwanego, odinstalowywalnego KB. Przerwać operację będącą w toku. | Stan przed/po, pochodzenie pliku, efekt download-only, HRESULT/exit code instalatora, restart i zachowanie po anulowaniu. Brak odpowiedniej oferty oznaczyć jako brak warunków. |
| B4 · ukrywanie i prezentacja (F08–F09) | Dla nieobowiązkowej oferty wykonać hide, ponowny skan, unhide i odczyt. Odrębnie sprawdzić `BlackList/Select/Remove/Color` w roboczym INI, kopiowanie linku i wyświetlenie odnośnika wsparcia. | Faktyczne `IsHidden`, ID/rewizję, stan zaznaczenia po filtrze i po ponownym uruchomieniu. |
| B5 · zasady i usługi (F10–F11) | W migawce VM odczytać początkowe wartości AU, Store, WSUS, widoczność strony, tryby usług i uprawnienia. Przez UI przetestować pojedyncze zmiany i odczyt po cofnięciu. Użyć oddzielnej kopii do starych opcji ingerujących w usługi. | Wartość, typ i istnienie przed/po, konflikty z konfiguracją zewnętrzną oraz wynik odtworzenia migawki. |
| B6 · praca w tle i rozszerzenia (F12–F15) | Sprawdzić start przy logowaniu, warunek bezczynności/przypomnienie, pracę po zamknięciu widoku, konfigurację harmonogramu i wywołanie nieszkodliwego hooka zapisującego znacznik do katalogu testowego. Porównać dodatki w publicznym ZIP z czystym buildem. | Rejestrowany użytkownik, powiadomienie, znacznik wykonania, język i obecność dodatków. Rozróżnić pliki paczki upstream i własnego buildu. |

### Weryfikacja Stage 03

**Odbiór zakończony.** SDK 11.0.100, restore i kompilację właściwych projektów, kontrolę CA1416 oraz publikację dokumentuje przebieg Windows CI. Właściciel przeprowadził 20/20 kroków diagnostycznych i sprawdził właściwą aplikację na głównym kliencie 26300.10075. Cztery SHA-256 identyfikują binaria z 85d1511. Oryginalne pole `client26100=false` opisuje faktyczny numer buildu. [Wyniki i trwałe logi](validation/stage-03/results.json) · [Archiwalna instrukcja właściciela](build/stage-03/MANUAL.md)

Osobne próby w kolejnych etapach obejmują nowy kod, dotąd nieobserwowane operacje i konkretne regresje. Środowiskiem pierwszego wyboru jest zmodyfikowany LTSC z systemowym ReFS i bez obu aplikacji Store. Porównania z NTFS lub poziomem sprzed eKB są dobrowolne i zależą od pytania technicznego. [Zasady wykonawców](AGENTS.md)

### N1–N6 · kryteria dla modernizacji

1. **N1 · kontekst i inwentarz.** Na zwykłym koncie A i innym koncie B zestawić `whoami /user`, `Get-AppxPackage -PackageTypeFilter Main,Framework,Bundle,Resource` i odpowiednie wyszukanie DCAT. Osobno, z administracyjnym tokenem, odczytać `Get-AppxPackage -AllUsers` z tym samym filtrem oraz `Get-AppxProvisionedPackage -Online`. Sprawdzić w nowym kliencie machine-only i current-user-only, następnie UAC z innymi poświadczeniami i osobną sesję SYSTEM. Porównać rekordy wg PFN, pełnej nazwy, SID i roli. Odróżnić odmowę dostępu od pustej listy. [Inwentarz][get-appx] · [Provisioning][dism]
2. **N2 · DCAT i eksport.** Użyć zapisanego R1 jako wzorca offline dla modelu, grafu i parsera wyników. Na Windows wybrać aktualnie znaną ofertę, odczytać ją online i z lokalnych metadanych. Zapisać rolę, ID, rewizję i rodzica każdego węzła, w tym zależności. Przeprowadzić pobranie bez instalacji, wymuszone pobranie zainstalowanego liścia, ponowny odczyt URL i eksport do pustego katalogu. Do zapisu wyniku wystarczy tożsamość zasobu i termin wygaśnięcia URL. Sprawdzić manifest, rozmiar, `Get-FileHash -Algorithm SHA256` oraz `signtool verify /pa /v "<plik>"` na Windows, zachować wynik i ustawienia zaufania. Przy dostępnej zewnętrznej mapie porównać każdy blok i koniec pliku. Odczytać wersję/rejestrację po operacji. Historyczny hash R1 ma zastosowanie tylko do dokładnie tego archiwum. [SignTool][signtool]
3. **N3 · pobieranie i wdrożenia.** Przetestować przerwany transfer, brak miejsca, przeterminowany URL, samą mapę bloków, częściowy sukces dwóch pozycji, brak usługi i konflikt równoległego install. Sprawdzić, że niekompletny plik nie staje się gotowym archiwum. W środowisku wybranym przez właściciela przeprowadzić osobną instalację z zależnościami, spróbować przypadku brakującej zależności, odczytać stan pakietu i `Get-AppxLog -ActivityId <id>` dla błędu. Na głównym ReFS zapisać osobno wolumin systemu, pakietu i eksportu. NTFS może służyć do izolacji różnic zależnych od woluminu. Dla WU i Drivers porównać tożsamość oferty, wersję zainstalowaną i dopasowanie do urządzenia w Windows.
4. **N4 · blokada rodziny.** Na głównym LTSC/ReFS wybrać znaną ofertę nowszej wersji dla rodziny A i rodzinę B z dostępną aktualizacją jako kontrolę, włączone globalne auto-update i kopię początkowego stanu. W próbie A bez reguły odnotować faktyczną automatyczną aktualizację. W porównywalnym stanie początkowym w próbie B ustawić device-scoped CSP `AppStore/{PFN}/DoNotUpdate=1` dostępnym kanałem zarządzania, odczytać wartość i obserwować ten sam cykl automatyczny. Porównać z rodziną kontrolną. Instalacja ręczna stanowi odrębny przypadek. Przywrócić poprzednią wartość lub brak wpisu i przeprowadzić próbę A′ z porównywalnym stanem początkowym oraz ofertą. Osobno zbadać globalny `AutoDownload` oraz `IsHidden` dla jednej oferty. Brak nowszej wersji lub działającej kontroli daje wynik nierozstrzygający. Zachować edycję, build, stan zarządzania, kontekst i kanał zapisu. [CSP][csp] · [Zakres działania według Microsoft][manage-apps]
5. **N5 · CLI i TUI.** Na tym samym zapisanym zbiorze porównać listy, szczegóły, wybór operacji i wyniki. Uruchomić EXE bez argumentów w terminalu, przejść klawiaturą przez dziewięć sekcji, zmienić rozmiar okna, sortowanie i filtr, zaznaczyć kilka elementów, otworzyć szczegóły, anulować potwierdzenie oraz zadanie w toku. Z CLI oddzielnie przechwycić stdout, stderr i exit code dla sukcesu, błędnych argumentów, odmowy, częściowego powodzenia i anulowania. Dla `--json --verbose --non-interactive` sprawdzić `ConvertFrom-Json` i brak dialogów. Dla `--dry-run` porównać stan przed/po, transfer, rejestrację i uprawnienia.
6. **N6 · degradacja i wznowienie.** W testowym środowisku bez Store oraz z niedostępnym pojedynczym dostawcą otworzyć oba interfejsy, odczytać historię i stan pozostałych funkcji. Przerwać proces między zapisaniem planu i potwierdzeniem operacji. Wznowić go i sprawdzić dziennik, zgodność ze stanem OS oraz wynik powtórzenia. Zweryfikować zachowanie po zmianie cudzej wartości WSUS między apply i restore. Zewnętrzny konflikt musi pozostać widoczny.

Każdy wynik otrzymuje status wykonania, np. `pass`, `fail`, `inconclusive` albo `not run`, wraz z ID próby i artefaktem. R1–R7 pozostają materiałem wejściowym. Test nowej implementacji ma osobny zapis i może korzystać z innej dostępnej oferty bez ponawiania zakończonego dochodzenia.

[forced]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatedownloader-put_isforced
[copy]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-copyfromcache
[bundles]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-get_bundledupdates
[scope]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/ne-wuapi-searchscope
[tfm]: https://learn.microsoft.com/en-us/dotnet/standard/frameworks#os-version-in-tfms
[ca1416]: https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca1416
[msbuild]: https://learn.microsoft.com/en-us/visualstudio/msbuild/resolvecomreference-task
[packs]: https://learn.microsoft.com/en-us/dotnet/framework/install/guide-for-developers
[get-appx]: https://learn.microsoft.com/en-us/powershell/module/appx/get-appxpackage
[dism]: https://learn.microsoft.com/en-us/powershell/module/dism/get-appxprovisionedpackage
[signtool]: https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-verify-a-file-signature
[csp]: https://learn.microsoft.com/en-us/windows/client-management/mdm/enterprisemodernappmanagement-csp
[manage-apps]: https://learn.microsoft.com/en-us/windows/client-management/enterprise-app-management#prevent-app-from-automatic-updates

## Pomiary właściciela Stage 09

Na 26300.10075 z systemowym ReFS właściciel potwierdził 12/12 prób skryptowych polityk (11 przypadków), read-back DoNotUpdate, odtworzenie dokładnej rewizji, globalne GPO, odzyskanie SCM, konflikt WSUS i końcowy rollback po 0x80070020 oraz dialogi i historię TUI. Po przywróceniu CSP zarejestrowano aktualizację Gaming Services pod SYSTEM. Pełny efekt A/B/A′ pozostaje `PENDING_MANUAL_VALIDATION`. Eksport obu dostępnych liści ma FAIL, diagnostyka fazy PASS. [Pomiary i granice odbioru](validation/stage-09/owner-26300.10075/README.md)

## Stage 10 · pomiary zgodności

Punktem wejścia jest [macierz F01–F15/N1–N6](build/stage-10/MATRIX.md). Każdy zdefiniowany przypadek łączy się z commitem binariów, pomiarem buildu, SID i roli, systemowym woluminem, oczekiwaniem, faktycznym wynikiem i dowodem. Nowe integracje czekają na pomiar właściciela. Obserwacje 26300.10075 dotyczą głównego LTSC/ReFS. SDK 28000.87 i CA1416 z minimum 26100.0 pozostają przypięte. Dodatkowy wolumin ma zastosowanie wyłącznie jako kontrola celowana dla tego samego liścia i tokenu. [Procedura właściciela](build/stage-10/MANUAL.md)

Binariów `aee06dd40579a7327262364909faaf4167614559` dotyczą [100 wyników jednostkowych CI](validation/stage-10/ci-unit-tests.txt) i [raport statyczny](validation/stage-10/results.json). [Rejestr odbioru właściciela](validation/stage-10/owner-matrix.csv) wskazuje docelowy build 26300.10075, a pole zmierzonego buildu jest uzupełniane po zwrocie logów.
