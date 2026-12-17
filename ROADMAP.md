# WuMgr · plan migracji

## Stage 11 · rozpoczęto CI/CD i przygotowanie wydania

Dwa przenośne archiwa win-x64 ze źródeł `0a391e331865c39b1df3718443ab0359707fb953` są dostępne w [Actions](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135806880). CI sprawdziło układy runtime, pięć komponentów w każdym wariancie, sumy i CRC. Przygotowano instrukcję budowania, CLI Reference, przewodnik użytkownika i osobną promocję do szkicu Release. Do odbioru pozostają start obu wariantów na głównym kliencie, decyzja o wersji i publikacja oznaczonego wydania. [Raport CI i zakres próby](validation/stage-11/README.md)

## Stage 10 · odbiór końcowy 17 grudnia 2026

Właściciel zatwierdził przejście do Stage 11. Macierz bazowa po retestach obejmuje 41 PASS i 1 OWNER_CLOSED (FIX-10, zachowany wynik formalny sieci). Osobno potwierdzono A/B/A2 dla polityki PFN na Enterprise N 26300.9974 i siedem faz retestu f0c4dc9 na LTSC 26300.10253 z ReFS. Przywrócono AutoDownload=2, CSP obu rodzin do 0 i App Installer Full 1.30.320.0 w odpowiednich środowiskach.

Do późniejszej walidacji przechodzą tylko dwa dodatkowe przypadki, ze statusem `PENDING_MANUAL_VALIDATION`. Są to rzeczywista oferta `exact_fe3` oraz odmowa `stale_metadata` na wygasłym korzeniu Pending. Wznawiać przy odpowiedniej ofercie. Wcześniejsze wpisy opisują stan poszczególnych pomiarów. [Rozliczenie Stage 10](validation/stage-10/FINAL.md) · [Macierz](validation/stage-10/final-matrix.csv) · [Retest LTSC](validation/stage-10/remediation/owner-f0c4dc9-ltsc.md) · [Polityki](validation/stage-10/remediation/owner-10-effect-r4.md)

## Odbiór 981c27d · Stage 10

Odebrane na LTSC/ReFS: normalny transfer i instalacja Dolby, odroczona rejestracja Terminal, tryb conhost i wybór pakietu Full/Stub. Zaimplementowano zmianę generacji dla tej samej rewizji DCAT, zapis natywnego wyniku i osobnego stanu po każdej próbie oraz izolowaną referencję PS5.1. Otwarte pomiary dotyczą poprawionego przejścia Full → Stub, bieżącej oferty exact_fe3 oraz akcji korzenia w TUI. [Wyniki](validation/stage-10/remediation/owner-981c27d-ltsc-r2.md)

### Stage 10 · poprawki po pomiarach r2 i r8

Kod realizuje wybór Full/Stub i dokładne FE3, odczyt odroczonej rejestracji, nowe kryteria planów i śladu klawiatury oraz poprawki UI-01/03/09/10. Walidacja zmienionego klienta pozostaje `PENDING_MANUAL_VALIDATION`. Właściciel zamknął FIX-20, potwierdził funkcjonalny zakres FIX-19 i natywny przebieg CU35–38. Historyczny formalny FAIL i PENDING pozostają w raporcie. [Wyniki na e64263f](validation/stage-10/remediation/owner-e64263f-20261208.md) · [Retest](build/stage-10/RETEST.md)

Pakiet po 07D pochodzi z `f0c4dc9d49f4e9d7ec82151f011e55f92aea3e6b`. CI zakończyło 128/128 testów jednostkowych. Nowe scenariusze Windows czekają na pomiary właściciela. [Wyniki kompilacji i integralności](validation/stage-10/remediation/ci-ltsc-r2.json) · [Zakres retestu](build/stage-10/RETEST.md)

## 10-effect · historyczny stan pomiaru przed r4

Po B/After właściciel przywrócił CSP w SYSTEM i rozpoczął A2. Wynik pełnego A/B/A2 i końcowy rollback polityki globalnej pozostają otwarte. Właściciel prowadzi ten pomiar na dotychczasowych binariach ad35ca0. [Checkpoint r3](validation/stage-10/remediation/owner-10-effect-20261210-r3.md)

## Stage 10 po odbiorze e64263f

Pozostały FIX-21A/B, FIX-22, UI-01/03/09/10 oraz QA-03/04. Właściciel wykonał wszystkie nieodroczone fazy poprzedniego kitu. Kolejny pakiet obejmuje zmienione ścieżki. CbsAfter i zakończone natywne doświadczenia pozostają w historii odbioru. [Dowody i statusy](validation/stage-10/remediation/owner-e64263f-20261208.md)

## Stage 10 · retest z 7 grudnia

FIX-19, FIX-20 oraz UI-01–08 i QA-01–02 mają implementację na feature/stage-10. Następny odbiór obejmuje bieżącą niepobraną ofertę aplikacji, osobne przygotowanie korzenia i instalację, kwalifikację dokładnego LCU, odczyt po restarcie oraz interakcję w zmienionych widokach. Scenariusze natywne poprawionego klienta mają status `PENDING_MANUAL_VALIDATION`. Właściciel odebrał 10-stall, 10-network i usunięcie .NET z poprzedniego pakietu. Canary pozostaje odroczone. 10-effect ma OWNER HOLD. [Macierz r5](validation/stage-10/remediation/owner-a04e166-r5.md) · [Nowy retest](build/stage-10/RETEST.md)

Bieżący kit powstał z `e64263fde433b2af97cc141832c04b0fac54e802`. CI zakończyło 123/123 testów i cztery zestawy asercji PowerShell. Odbiór Windows pozostaje otwarty. [Wyniki CI](validation/stage-10/remediation/ci-20261207-r5.json) · [Pobierz pakiet](https://github.com/iGom/wumgr/actions/runs/47814837150/artifacts/16057232435)

## Stage 10 · pakiet po odbiorze r6

Implementację opublikowano z `a04e166d676aa5a506af7b72c5323b369613ebb8`. CI przeszło 120/120 testów jednostkowych i zweryfikowało pakiet. Następny punkt odbioru obejmuje limity transferów WUA/DCAT, wejście w terminalach, interakcje myszą, typowane ustawienia, dokładną tożsamość pakietów CBS i wersje aktualizacji aplikacji. Nowe próby Windows mają status `PENDING_MANUAL_VALIDATION`. Transfer pozostaje natywny przez WUA. Bezpośredni eksport z CDN jest otwartą możliwością po odrębnej ocenie. 10-effect ma **OWNER HOLD**. [Próby](build/stage-10/RETEST.md) · [Certyfikacja](validation/stage-10/remediation/ci-r6.json)

## Aktualizacja zakresu Stage 10 · 6 grudnia

Odbiór FIX-01/13/18 zakończony. Dalsza implementacja obejmuje FIX-10, FIX-07/17, interakcję myszą we wszystkich widokach, typowane ustawienia, usuwanie aktualizacji systemowych przez DismApi i wersje aplikacji z dokładnego połączenia WUA, DisplayCatalog i FE3. Stage 10 OPEN. 10-effect OWNER HOLD. [Dowody i granice odbioru](validation/stage-10/remediation/owner-20261206-r6.md)

## Delta właściciela · 6 grudnia 2026

Stage 10 OPEN. Enterprise N 26H2 x64 na NTFS z Microsoft Store stanowi drugie środowisko pełnej walidacji obok LTSC/ReFS bez Store. Pomiary rozróżniają 26300.9974 i 26300.10075. Historyczna macierz 42 ma 38 PASS, 2 FAIL i 2 PENDING. Na źródle `765b126` instalacja WUA Defender i polling mają funkcjonalny PASS, predykat historii FAIL. W Canary F3 dotarł do osobnego odczytu Win32, a w próbie TUI na poziomie driver-key odczytano tylko F2. Timeout transferu Enterprise N ma FAIL, a błąd dostawcy po 54 min 18 s dokumentuje ETL. FIX-18 ma zidentyfikowany mechanizm awarii gettera; wynik na wadliwej rewizji po poprawce jest otwarty.

**10-effect jest wstrzymany decyzją właściciela.** Poprzedni eksperyment LTSC został przerwany, rollback zakończył się PASS. FIX-09 Reserved Storage 7/7 i DCAT CatalogCompare 8/8 są zamknięte. Osobne pomiary WPN potwierdziły rejestrację handlera przy pierwszym Show. [Handoff obu platform](validation/stage-10/remediation/owner-enterprise-n-20261206.md) · [Wyniki WPN](validation/stage-10/remediation/owner-wpn-20261204.md)

## Wcześniejszy checkpoint po r5

Pakiet po r5 jest gotowy do pomiaru właściciela. Najpierw HostInput w Canary. Classic i ManualClassic można wykonać przy pojawieniu się nowych ofert. Dalsze decyzje dla sortowania i kolektora zależą od tych wyników. [Instrukcja](build/stage-10/RETEST.md) · [Raport CI](validation/stage-10/remediation/ci-r5.json)

## Historyczny stan Stage 10 OPEN · obserwacje właściciela r5

Priorytety po r5 to kolektor instalacji Defender oraz pomiar F3 na granicy hosta i Terminal.Gui. FIX-17 zachowuje dotychczasowe gesty. Debug WPN prowadzi właściciel. Po zakończeniu A/B/A2 i rollbacku pozostają próba bez sieci i DCAT CatalogCompare. Historyczna macierz 42 przypadków pozostaje na poziomie 38 PASS, 2 FAIL i 2 PENDING_MANUAL_VALIDATION. [Pomiary r5](validation/stage-10/remediation/owner-r5.md) · [Raport WPN](validation/stage-10/remediation/owner-fix13-wpn.md)

## Wcześniejsza walidacja właściciela r4

Na `b37a16c67f882719b69b432cbc102c7e460649d8` właściciel potwierdził grupy, dane History, tytuł w Resolving, role Power Users, kopiowanie, zakresy z klawiatury, zadanie bez okna i 9/9 kryteriów natywnej konfiguracji. Odczyt i plan DISM były zgodne na systemowym ReFS. W TUI zawiodły F3 oraz zakresy myszy. Trzy skany z pending=1 zakończyły się powodzeniem, a powiadomienia błędem 0x80070490. Etap pozostaje otwarty z **38 PASS, 2 FAIL i 2 PENDING na 42**. `10-effect` jest jedyną aktywną próbą. Właściciel odłożył zakończenie A. Oddzielne wyniki napraw oraz `10-native-settings` nie zwiększają mianownika. [Raport r4](validation/stage-10/remediation/owner-r4.md) · [Macierz z przypisaniem źródeł](validation/stage-10/remediation/owner-r4.csv)


## Pakiet poprawek po r4

Źródła `0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1`, CI `47098306511` SUCCESS. 113/113 testów zarządzanych i osobny test predykatów Defender PASS, 0 ostrzeżeń i błędów. CI sprawdziło 254 wpisy ZIP i 7 obrazów PE/AMD64. SHA-256 wewnętrznego pakietu `9979a01faf3f93609f5b2548bf608304eae130f63491fb87b6d9a45f318b336b`. Natywny odbiór nowych zmian ma status `PENDING_MANUAL_VALIDATION`. [Pakiet](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15713897668) · [Mały raport CI](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15715550282) · [Raport FIX](validation/stage-10/remediation/README.md) · [Instrukcja właściciela](build/stage-10/RETEST.md)

## Wcześniejszy odbiór Stage 10 · r3

38 PASS, 2 FAIL, 2 PENDING na 42 scenariusze. Próby Windows wykonał właściciel na `3027874593c854f9be77bb4fbd4a885cc4ac7089`, LTSC/ReFS 26300.10075. Osobny build `8a7fcd4efd6c586c9e5e1f8adaf004ea8a0669e7` ma identyczny kod aplikacji i własną certyfikację CI (107/107). Zaliczono R1 portable, deploy z zależnością, rozpoznanie brakującego frameworka po BlockMap i natywne anulowanie drugiej pozycji. 10-disk zachowuje PASS. Wykonane próby FIX-02–05/11/14/15 są odebrane w zmierzonym zakresie.

Otwarte FAIL: 10-network i 10-notice. PENDING_MANUAL_VALIDATION: 10-uninstall (WU 0/12, MU 0/17 kwalifikujących się) oraz 10-effect (okno A/B/A2 na poprzednim buildzie). Retest bez sieci dopiero po A/B/A2. Eksperyment Reserved Storage po walidacji Stage 10 i oknach CSP. [Raport właściciela](validation/stage-10/remediation/owner-r3.md) · [Stan 42 scenariuszy](validation/stage-10/remediation/owner-r3.csv)


**Stage 01–03 zakończone. Stage 03 ma wynik PASS na głównym kliencie ReFS z eKB 26H2, build 26300.10075.** Stage 04 odebrano w zakresie backendu na głównym LTSC/ReFS. Stage 05 odebrano po 15 próbach CLI i 6 obserwacjach TUI. Stage 06 odebrano w potwierdzonym zakresie na gałęzi `feature/stage-06`. Właściciel przesłał 13/15 PASS i 4/4 PASS TUI. Checkpoint poprawki obejmuje zależności, role, izolację selektorów i pełny graf WUA. Klasyczna rewizja porównawcza to `2f02767`. [Baseline](baseline/stage-02/README.md) · [Audyt](AUDIT.md) · [Stan wznowienia](RESUME.md)

**Decyzja po audycie.** Modernizacja ma jeden cel wydawniczy, `win-x64` na Windows 11 od 24H2, w tym LTSC 2024 (build 26100). Do kompilacji przyjęto .NET 11 STS, C# 15 i Windows SDK `10.0.28000.0`. Właściciel potwierdził na SDK `11.0.100` udaną kompilację minimalnego projektu po łącznym ustawieniu `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true`. Stage 03 zastosował tę konfigurację w rzeczywistych projektach WuMgr. [Konfiguracja MSBuild i global.json](ARCHITECTURE.md#konfiguracja-stage-03)

## Korekty wynikające z audytu

| Ustalenie | Wpływ na kolejność |
|---|---|
| Tag wydania wskazuje rodzica badanego commitu. Pełny MSBuild generuje wrappery COM na podstawie bibliotek typów zarejestrowanych na maszynie. | Stage 02 przypina SHA, użyty toolchain, wejścia i wynik. Dopiero Stage 03 zmienia TFM i strategię interop. |
| `ssDefault` nie realizuje wyboru DCAT po GUID. Wynik `CurrentUserOnly` zależy od właściciela procesu. | W Stage 04 do modelu trafiają źródło i podmiot. Stage 06 od razu korzysta z prawidłowego zakresu użytkownika dla DCAT. Stage 07 rozszerza macierz kont, zakresów i elewacji. |
| Formularz zawiera reguły operacji. Część funkcji użytkowych zapewniają również dodatki INI, harmonogram i praca w tle. | F01–F15 otrzymują odpowiedniki i próby regresji. Stage 05 zastępuje formularz i udostępnia odpowiedniki operacji w terminalu. Stage 06–09 rozszerzają oba interfejsy równocześnie. |
| Po błędzie transferu stary kod potrafi użyć wcześniejszego pliku, a po pobraniu od razu rozpocząć instalację. | Już Stage 04 wprowadza wyniki per pozycja, odrębną operację instalacji i kontrolę skutków. Stage 08 dodaje publikację zweryfikowanego archiwum i odporne ponawianie. |
| R1 potwierdza eksport i odnowienie URL jednego znanego liścia. API CSP opisuje węzeł `DoNotUpdate`, a skuteczność na badanym LTSC pozostaje niezmierzona. | R1 jest wzorcem dla Stage 06–08. W Stage 09 zaplanowano próbę kontrolną A/B/A. Blokada aktualizacji automatycznych, instalacja ręczna i pin do numeru wersji wymagają rozdzielnych obserwacji. |
| Runner Windows kompiluje i publikuje. Właściciel sprawdza COM i zgodność na konkretnym LTSC bez Store z systemowym ReFS. | Podstawowa automatyzacja Windows wchodzi przy modernizacji. Stage 10 zbiera logi właściciela z deklarowanych środowisk. Stage 11 kończy CI/CD i przygotowuje stabilne wydanie. |

## Etapy, wyniki i kryteria odbioru

| Etap | Wynik prac | Jak rozpoznać ukończenie |
|---|---|---|
| **01 · Comprehensive Audit** | Analiza kodu i licencji, F01–F15, problemy z odniesieniami do źródeł, projekt Core/CLI/TUI, macierz wiedzy i instrukcja wznowienia. | Pięć dokumentów w jednym commicie na gałęzi `audit/stage-01`. |
| **02 · Baseline Build — zakończony** | Klasyczne Debug i Release z pełnego MSBuild na Windows x64, logi, SHA-256, wersje reference assemblies i typelibs, minimalne dane regresyjne i porównanie z paczką upstream. | B0 dał działający EXE. Zarejestrowano pomoc i skan Windows Update przez Release. Zakres wykonanych B1–B6, próby wymagające lokalnej VM i trwałe artefakty podano w [raporcie](baseline/stage-02/README.md). |
| **03 · Build Environment Modernization — zakończony** | SDK-style, SDK 11.0.100, C# 15, `win-x64`, ref pack 28000.87 i minimum 26100.0. Wersjonowane referencje WUA/Task Scheduler, lockfile i CI. | Czysty restore, Debug/Release, ujemna i dodatnia kontrola CA1416, publikacja self-contained oraz statyczne sprawdzenie pakietu zakończone. Właściciel potwierdził start aplikacji, listy i 20/20 kroków na 26300.10075. Odbiór obejmuje zależności terminalowe, COM i obserwowane funkcje na systemowym ReFS bez obu aplikacji Store. [Wyniki](validation/stage-03/results.json) · [Pakiet prób](build/stage-03/MANUAL.md) |
| **04 · Backend Refactoring — odebrany** | `WuMgr.Core` przejmuje WUA, dostawców, historię, ręczne instalatory, polityki legacy, konfigurację, logowanie i obsługę operacji. Adapter dla dotychczasowego UI umożliwia porównanie wyników podczas przenoszenia. | Formularz i diagnostyka odwołują się bezpośrednio do Core. Zestaw jednostkowy obejmuje wybór rewizji, częściowe wyniki, stare INI, anulowanie, konflikt zapisów oraz niepełny transfer. Build i publikacja self-contained zakończone, 13/13 testów jednostkowych lokalnie oraz w CI. [Wyniki Stage 04](validation/stage-04/results.json). Właściciel potwierdził 11/11 prób backendu. Dalsze przypadki F01–F15 dotyczą docelowych interfejsów. [Pakiet właściciela i mapa F01–F15](build/stage-04/MANUAL.md) |
| **05 · CLI and TUI — odebrany w zakresie prób** | Jeden konsolowy EXE, dziewięć sekcji Terminal.Gui, CLI z JSON, potokami i planem. Oba interfejsy wywołują Core. Szczegółowe odpowiedniki F01–F15 poniżej. | Źródła [7d28c96](https://github.com/iGom/wumgr/commit/7d28c966d9b5e8a95e2b6444146ea31afebfa18a), Release x64, 0 ostrzeżeń i błędów, 29/29 jednostkowych lokalnie i w CI. Sprawdzono pakiet self-contained, zależności PE i 12 sum manifestu. Właściciel potwierdził 15/15 prób CLI i 6/6 obserwacji TUI na głównym LTSC/ReFS 26300.10075. [Wyniki i SHA-256](validation/stage-05/results.json) · [Pakiet prób](build/stage-05/MANUAL.md) |
| **06 · Native DCAT and AppX/MSIX — odebrany w zakresie prób** | Searcher z `ssOthers` i GUID DCAT, metadane online i lokalne, AppCategoryID/CategoryIDs, dokładny Update ID i rewizja. Graf z rolami Install/Bundle/Content i zależnościami, inwentarz pakietów, typów, PFN i znanych Product ID. | Wzorzec R1 i testy domenowe obejmują dokładne rewizje, trzy frameworki, zasoby rodzica, wspólne dzieci i niepełne metadane. Windows Release i publikacja x64 zakończone, 41/41 jednostkowych lokalnie i w CI, 14/14 sum manifestu. [Wyniki](validation/stage-06/results.json). Wynik właściciela obejmuje 107/107 zgodnych rejestracji, 13/15 PASS i 4/4 TUI. Właściciel uzyskał 3/3 PASS w poprawce. Historyczny FAIL i odrębna obserwacja przeniesiona do Stage 08 są zapisane w [raporcie poprawki](validation/stage-06/correction/results.json). [Wyniki](validation/stage-06/owner-26300.10075/summary.json) · [Procedura poprawki](build/stage-06/correction/MANUAL.md) |
| **07 · User Context and Search Scopes — odebrany w zmierzonym zakresie** | Cztery tokeny, zakresy WUA/DCAT, rejestracje, staging, provisioning i UAC. | [Odbiór Stage 07](validation/stage-07/token-fix/owner-26300.10075/README.md) |
| **08 · Download, Export and Installation — częściowy odbiór właściciela** | Selektywny transfer, `IsForced`, ponowny odczyt dynamicznych URL, `CopyFromCache` liści, walidacja tożsamości, manifestu, hashy i zaufania podpisu. Osobna instalacja z zależnościami, zachowanie formatu APPX/MSIX i obu typów bundle. | N2–N3. Wykazać eksport bez instalatora, rozpoznanie mapy jako metadanych, zachowanie przerwanego transferu, brak nadpisania innej wersji i stan po instalacji odczytany z Windows. Wymienić formaty faktycznie przetestowane. Przejąć otwartą obserwację 13-r1-resource-metadata i sprawdzić metadane R1 przed wymuszeniem i po nim, jeśli liść jest dostępny. |
| **09 · Policies and Update Management — częściowy odbiór** | Zasady AU/sterowników/Store, operacje na usługach, ukrywanie WUA, odczyt i obsługiwany zapis CSP, dziennik i odtwarzanie. Dla PFN osobne pola konfiguracji i zaobserwowanego efektu automatycznego. | N4 i konflikt po cudzej zmianie z N6. Sprawdzić GPO globalne, konkretną ofertę WUA i politykę rodziny z aplikacją kontrolną. Status eksperymentalny pozostaje przy mechanizmie aż do pomiaru. Pin wersji wymaga oddzielnego potwierdzenia. |
| **10 · Testing and Compatibility — odbiór końcowy** | Testy jednostkowe, integracyjne i regresyjne. F01–F15 oraz N1–N6 na głównym ReFS. Inne woluminy i konfiguracje służą do porównań celowanych. Negatywne przypadki usług, sieci, COM, wygasłego URL i przerwania. | Potwierdzić działanie nowych funkcji kompletnego WuMgr na głównym zmodyfikowanym LTSC 2024 x64 ze wspólnej gałęzi serwisowej. Każdy deklarowany scenariusz ma wersję programu, build OS, konto, wolumin, wynik i odnośnik do dowodu. Oddzielić dane z kompilacji CI, testów jednostkowych i pomiarów właściciela. Uzupełnić [macierz](COMPATIBILITY.md). |
| **11 · CI/CD and Releases — w toku** | GitHub Actions dla kompilacji x64 i dozwolonych testów jednostkowych i osobny przepływ wydawniczy. Archiwa przenośne dla `win-x64` (self-contained i framework-dependent do porównania), listy plików, licencje, sumy SHA-256, instrukcje budowania, dokumentacja użytkownika i CLI Reference. | Z oznaczonego commitu opublikować przez Actions wydanie z manifestem SHA-256, kontrolą CRC wszystkich wpisów ZIP i statycznym raportem binariów. Właściciel potwierdza uruchomienie wydania na głównym kliencie. Wydać pierwszą stabilną wersję z jawnym zakresem zgodności i znanymi ograniczeniami. |

## Wykonawca i kryteria odbioru Stage 03–11

[AGENTS.md](AGENTS.md) obowiązuje we wszystkich etapach. Agent i CI mogą kompilować, publikować, sprawdzać kod statycznie oraz wykonywać jednostkowe testy niezależne od rzeczywistego Windows. Wszystkie próby uruchomieniowe i integracyjne wykonuje właściciel. GitHub Actions publikuje jeden pakiet binariów i prób właściciela oraz oddzielny mały raport. Agent podaje link do artefaktu, commit i SHA-256 pakietu z raportu CI. Pobranie kompletnego pakietu przez agenta wymaga konkretnego problemu technicznego. Stan niewykonanej próby to `PENDING_MANUAL_VALIDATION`. Prace nad kodem, które mogą postępować bez pomiaru, są kontynuowane. Odbiór zgodności w danym scenariuszu wymaga przeanalizowanego logu z identyfikacją binariów i środowiska.

| Etap | Zakres ręcznego potwierdzenia właściciela |
|---|---|
| 03 | **Odebrano** na 26300.10075 z systemowym ReFS i bez obu aplikacji Store. Pomiary na NTFS lub przed eKB mają charakter wyłącznie porównawczy. |
| 04 | **Odebrano backend** na 26300.10075, 11/11 prób diagnostycznych i obserwacja właściciela w sprawdzanym zakresie. [Wyniki](validation/stage-04/results.json) |
| 05 | **Odebrano w wykonanym zakresie.** 15/15 CLI i 6/6 TUI, 12 zgodnych hashy. [Dowody](validation/stage-05/owner-26300.10075/summary.json). [Jedna procedura odbioru](build/stage-05/MANUAL.md) |
| 06 | Odebrano 13 pierwotnych PASS, 4/4 TUI i 3/3 prób poprawki. Poprawione trzy obszary odbioru to powiązania frameworków z rejestracją rodzica, projekcja PFN/produktu i izolacja dokładnej rewizji z zachowaniem całej odpowiedzi WUA. [Pakiet poprawki](build/stage-06/correction/MANUAL.md) |
| 07 | Cztery raporty poprawki tokenu. 23 PASS, 5 FAIL, 4 oczekujące i 3/3 funkcjonalne PASS TUI. Focus07 zamyka staging, komunikaty SYSTEM i czytelność obu hostów. Pozostaje historyczny FAIL referencji provisioningu administratora. [Odbiór Stage 07](validation/stage-07/token-fix/owner-26300.10075/README.md) |
| 08 | N2–N3, 13-r1-resource-metadata, czytelność po UAC, projekcje staged, referencja provisioningu i diagnostyka odrzuconego zakresu SYSTEM. Skrypt 5 PASS, 1 FAIL, 5 oczekujących. TUI 4 PASS i 2 oczekujące. [Częściowy odbiór Stage 08](validation/stage-08/owner-26300.10075/README.md). [Wynik CI i pakiet](validation/stage-08/results.json) · [Jedna procedura](build/stage-08/MANUAL.md) |
| 09 | Gotowe wspólne polecenia CLI/TUI, GPO, device CSP, SCM, IsHidden, historia i odtwarzanie z kontrolą konfliktu. Skuteczność A/B/A′, N4, N6 i trzy poprawki Stage 08 mają status `PENDING_MANUAL_VALIDATION`. [Zbiorcza procedura](build/stage-09/MANUAL.md) · [CI 82/82, artefakty i sumy](validation/stage-09/results.json) |
| 10 | Odebrano w zakresie [macierzy końcowej](validation/stage-10/FINAL.md). Dwie dodatkowe obserwacje odłożono do pojawienia się odpowiednich ofert. |
| 11 | Uruchomienie opublikowanego pakietu, odbiór nowego wydania na głównym wspieranym kliencie. |

## Historyczny plan walidacji F01–F15

Właściciel odebrał backend Stage 04. Poniższe przypadki dotyczą CLI/TUI i dalszych mechanizmów. Każdy szczegół bez obserwacji ma stan `PENDING_MANUAL_VALIDATION`. Końcowa regresja przypada na Stage 10.

| ID | Odpowiednik wdrożony w terminalu | Dalsza szczegółowa walidacja |
|---|---|---|
| F01 | Wybór, lista i rejestracja źródeł WUA · F4, `sources`, `--source` | 05 prezentacja i wybór, 06 usługa DCAT, 10 rejestracja i odtworzenie stanu źródeł |
| F02 | Widoki Updates, Drivers, Installed, Hidden, skan lokalny/online i zastąpione rewizje | 05 listy i filtry, 07 zakresy, 10 końcowa zgodność zbiorów |
| F03 | Oddzielny skan CAB i odświeżenie przez `--cab` i `--refresh-cab`. Tożsamość offline zawiera skrót katalogu | 10 pełny skan i cykl rejestracji CAB z przełączeniem na inne źródło |
| F04 | History w obu interfejsach. Szczegóły zdarzeń, rewizja, klient oraz HRESULT | 05 prezentacja, 10 korelacja zdarzeń i powtarzających się rewizji |
| F05 | Wybór wielu ID, osobny download i jawna instalacja po pobraniu, zgoda EULA i anulowanie | 05 plan/wybór, 08 transfer, efekty instalacji i częściowe wyniki, 10 regresja |
| F06 | Ręczny transfer i instalatory, URL w szczegółach, kopiowanie przez F6 | 08 pliki, rodzaje ładunków, eksport, błąd i przerwanie, 10 regresja |
| F07 | Jawne odinstalowanie kwalifikującego się KB i wynik WUSA | 08 efekt i ponowny odczyt stanu pakietu, 10 regresja |
| F08 | WUA hide/unhide według pełnego ID oraz niezależne reguły KB | 05 prezentacja i wybór, 09 stan konkretnej oferty i polityki PFN, 10 regresja |
| F09 | Filtr, sortowanie według typu, grupowanie, wybór, kopiowanie, szczegóły i wyniki | 05 rzeczywista klawiatura, potok i rozmiar terminala, 10 spójność obu interfejsów |
| F10 | Odczyt, plan i zapis dotychczasowych ustawień AU, sterowników, Store i dostępu | 05 odczyt/plan, 09 GPO/CSP, odwracanie oraz zmierzony efekt, 10 regresja |
| F11 | Stan i tryb startu wuauserv, akcje SCM i dotychczasowe opcje usług AU | 05 odczyt SCM, 09 skutki zmiany usług i powrót do stanu wejściowego, 10 regresja |
| F12 | Zadanie okresowe/logowania, bezczynność, opcjonalne powiadomienie i historia zadań dostępna po zamknięciu TUI | 10 rzeczywiste wyzwolenie, powiadomienie i odczyt wyniku po powrocie do terminala |
| F13 | Proces asInvoker, jawna sesja administratora, kontrola SID i zadanie na zwykłym tokenie | 07 konta, inne poświadczenia i SYSTEM, 10 regresja uprawnień |
| F14 | Import wumgr.ini, odczyt cache legacy, reguł KB i kluczy Translation.ini | 05 ustawienia i cache, 10 zachowanie danych właściciela, tłumaczeń i reguł |
| F15 | Lista i uruchamianie narzędzi z Tools, jawne i opcjonalne hooki start/koniec na koncie użytkownika | 10 konfiguracja właściciela, katalog roboczy, moment i skutek wywołania |

## Kolejne checkpointy

Każdy etap ma osobną gałąź lub jednoznaczną serię commitów. `RESUME.md` odnotowuje rewizję wejściową, decyzje, wykonane próby i pozostałe warunki. Dowód z Windows powinien rozróżniać test z repozytorium, pomiar zewnętrzny i deklarację API. W repozytorium utrzymywać niewielkie, oczyszczone przykłady oraz skróty większych artefaktów z podaniem miejsca i okresu ich dostępności. Mechanizmy R1 są ustaloną podstawą implementacji. Powtórzenie zakończonej próby ma sens, gdy zmienił się program, badana teza albo środowisko. [Procedury B0–B6 i N1–N6](COMPATIBILITY.md)

## Wynik Stage 09

Na 26300.10075 z systemowym ReFS właściciel potwierdził 12/12 prób skryptowych polityk (11 przypadków), read-back DoNotUpdate, odtworzenie dokładnej rewizji, globalne GPO, odzyskanie SCM, konflikt WSUS i końcowy rollback po 0x80070020 oraz dialogi i historię TUI. Po przywróceniu CSP zarejestrowano aktualizację Gaming Services pod SYSTEM. Pełny efekt A/B/A′ pozostaje `PENDING_MANUAL_VALIDATION`. Eksport obu dostępnych liści ma FAIL, diagnostyka fazy PASS. [Pomiary i granice odbioru](validation/stage-09/owner-26300.10075/README.md)

## Pierwotne przekazanie Stage 10

Z gałęzi `feature/stage-09` i checkpointu odbioru `bbf1fd7` pochodzi `feature/stage-10`. Core odzyskuje przerwane zapisy i zachowuje historię błędów. Oddzielny host właściciela pozwala sprawdzić utratę rzeczywistego procesu. Eksport mierzy dostęp do stagingu, bieżący kontekst, stan cache i tożsamość rewizji. Macierz wiąże regresje F01–F15 i N1–N6 z dostarczonymi wcześniej dowodami i otwartymi przypadkami. Próby integracyjne binariów Stage 10 mają status `PENDING_MANUAL_VALIDATION`. Odbiór wymaga pomiarów przypisanych do konkretnych scenariuszy. [Macierz](build/stage-10/MATRIX.md) · [Procedura](build/stage-10/MANUAL.md)

Windows CI dla Stage 10 zakończone powodzeniem. 100/100 przenośnych testów jednostkowych i kontrola 248 wpisów ZIP oraz sześciu PE/AMD64. Etap przekazano do pomiarów właściciela. [Raport CI i artefakty](validation/stage-10/README.md) · [Rejestr odbioru](validation/stage-10/owner-matrix.csv)
