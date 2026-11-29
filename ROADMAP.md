# WuMgr · plan migracji

**Zakończono Stage 01, Stage 02 oraz implementację i build Stage 03. Walidacja ręczna Stage 03 ma status `PENDING_MANUAL_VALIDATION`. Kolejny etap implementacyjny to Stage 04.** Punktem porównawczym są zmierzone buildy Debug i Release z klasycznej rewizji `2f02767cc1b7882cb2f913cc2a5ab5cfed733203`. [Wyniki baseline](baseline/stage-02/README.md) · [Audyt i inwentarz funkcji](AUDIT.md) · [Stan wznowienia](RESUME.md)

**Decyzja po audycie.** Modernizacja ma jeden cel wydawniczy, `win-x64` na Windows 11 od 24H2, w tym LTSC 2024 (build 26100). Do kompilacji przyjęto .NET 11 STS, C# 15 i Windows SDK `10.0.28000.0`. Właściciel potwierdził na SDK `11.0.100` udaną kompilację minimalnego projektu po łącznym ustawieniu `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true`. Stage 03 zastosował tę konfigurację w rzeczywistych projektach WuMgr. [Konfiguracja MSBuild i global.json](ARCHITECTURE.md#konfiguracja-stage-03)

## Korekty wynikające z audytu

| Ustalenie | Wpływ na kolejność |
|---|---|
| Tag wydania wskazuje rodzica badanego commitu. Pełny MSBuild generuje wrappery COM na podstawie bibliotek typów zarejestrowanych na maszynie. | Stage 02 przypina SHA, użyty toolchain, wejścia i wynik. Dopiero Stage 03 zmienia TFM i strategię interop. |
| `ssDefault` nie realizuje wyboru DCAT po GUID. Wynik `CurrentUserOnly` zależy od właściciela procesu. | W Stage 04 do modelu trafiają źródło i podmiot. Stage 06 od razu korzysta z prawidłowego zakresu użytkownika dla DCAT. Stage 07 rozszerza macierz kont, zakresów i elewacji. |
| Formularz zawiera reguły operacji. Część funkcji użytkowych zapewniają również dodatki INI, harmonogram i praca w tle. | F01–F15 otrzymują odpowiedniki i próby regresji. Stage 05 kończy zastąpienie formularza po sprawdzeniu dotychczasowych zachowań. Stage 06–09 rozszerzają oba interfejsy równocześnie. |
| Po błędzie transferu stary kod potrafi użyć wcześniejszego pliku, a po pobraniu od razu rozpocząć instalację. | Już Stage 04 wprowadza wyniki per pozycja, odrębną operację instalacji i kontrolę skutków. Stage 08 dodaje publikację zweryfikowanego archiwum i odporne ponawianie. |
| R1 potwierdza eksport i odnowienie URL jednego znanego liścia. API CSP opisuje węzeł `DoNotUpdate`, a skuteczność na badanym LTSC pozostaje niezmierzona. | R1 jest wzorcem dla Stage 06–08. W Stage 09 zaplanowano próbę kontrolną A/B/A. Blokada aktualizacji automatycznych, instalacja ręczna i pin do numeru wersji wymagają rozdzielnych obserwacji. |
| Runner Windows kompiluje i publikuje. Właściciel sprawdza COM i zgodność na konkretnym LTSC bez Store z systemowym ReFS. | Podstawowa automatyzacja Windows wchodzi przy modernizacji. Stage 10 zbiera logi właściciela z deklarowanych środowisk. Stage 11 kończy CI/CD i przygotowuje stabilne wydanie. |

## Etapy, wyniki i kryteria odbioru

| Etap | Wynik prac | Jak rozpoznać ukończenie |
|---|---|---|
| **01 · Comprehensive Audit** | Analiza kodu i licencji, F01–F15, problemy z odniesieniami do źródeł, projekt Core/CLI/TUI, macierz wiedzy i instrukcja wznowienia. | Pięć dokumentów w jednym commicie na gałęzi `audit/stage-01`. |
| **02 · Baseline Build — zakończony** | Klasyczne Debug i Release z pełnego MSBuild na Windows x64, logi, SHA-256, wersje reference assemblies i typelibs, minimalne dane regresyjne i porównanie z paczką upstream. | B0 dał działający EXE. Zarejestrowano pomoc i skan Windows Update przez Release. Zakres wykonanych B1–B6, próby wymagające lokalnej VM i trwałe artefakty podano w [raporcie](baseline/stage-02/README.md). |
| **03 · Build Environment Modernization — build i publish gotowe** | SDK-style, SDK 11.0.100, C# 15, `win-x64`, ref pack 28000.87 i minimum 26100.0. Wersjonowane referencje WUA/Task Scheduler, lockfile i CI. | Czysty restore, Debug/Release, ujemna i dodatnia kontrola CA1416, publikacja self-contained oraz statyczne sprawdzenie pakietu zakończone. `PENDING_MANUAL_VALIDATION` dla startu aplikacji, Terminal.Gui/Spectre.Console i COM na kliencie 26100. [Wyniki](validation/stage-03/results.json) · [Pakiet prób](build/stage-03/MANUAL.md) |
| **04 · Backend Refactoring** | `WuMgr.Core` przejmuje WUA, dostawców, historię, ręczne instalatory, polityki legacy, konfigurację, logowanie i obsługę operacji. Adapter dla dotychczasowego UI umożliwia porównanie wyników podczas przenoszenia. | Core wykonuje operacje niezależnie od WinForms i Dispatchera prezentacji. Testy obejmują tożsamości bez KB, częściowe wyniki, stare INI, anulowanie i konflikt równoległych zapisów. F01–F15 mają przypisane przypadki porównawcze. |
| **05 · CLI and TUI** | Obowiązkowe `WuMgr.Cli` i `WuMgr.Tui`, jeden EXE, bezpośrednie wywołanie Core, dziewięć sekcji, tabele, wybór wielu pozycji, operacje i praca w tle. CLI daje JSON, verbose, dry-run, kody wyjścia i tryb nieinteraktywny. | Test procesu dla zera argumentów, poleceń i przekierowanego wyjścia. Test klawiatury i zmiany rozmiaru, parzystość wspieranych działań. Wykazać odpowiedniki funkcji F01–F15 przed wycofaniem WinForms z produktu. Przy niedostępnej możliwości widoczna jest przyczyna. |
| **06 · Native DCAT and AppX/MSIX** | Searcher z `ssOthers` i GUID DCAT, metadane online i lokalne, AppCategoryID/CategoryIDs, dokładny Update ID i rewizja. Graf z rolami Install/Bundle/Content i zależnościami, inwentarz pakietów, typów, PFN i znanych Product ID. | Wzorzec R1 odnajduje właściwy liść i frameworki. Dodatkowe przypadki obejmują URL rodzica, współdzielone dzieci, brak metadanych i brak wiarygodnego Product ID. Na Windows przynajmniej jeden odczyt na koncie użytkownika bez aplikacji Store. Wyniki dostępne w CLI i TUI. |
| **07 · User Context and Search Scopes** | MachineOnly i CurrentUserOnly, jawna agregacja dla widoku łącznego, widoczność per konto w granicach API, registered/staged/provisioned. Rozdzielenie użytkownika inicjującego i wykonującego. | N1. Porównać konto standardowe, admina z tokenem zwykłym i podniesionym, elewację innymi poświadczeniami oraz SYSTEM. Każdy wynik wskazuje kontekst. Brak uprawnienia lub niewspierany zakres ma rozpoznawalny status. |
| **08 · Download, Export and Installation** | Selektywny transfer, `IsForced`, ponowny odczyt dynamicznych URL, `CopyFromCache` liści, walidacja tożsamości, manifestu, hashy i zaufania podpisu. Osobna instalacja z zależnościami, zachowanie formatu APPX/MSIX i obu typów bundle. | N2–N3. Wykazać eksport bez instalatora, rozpoznanie mapy jako metadanych, zachowanie przerwanego transferu, brak nadpisania innej wersji i stan po instalacji odczytany z Windows. Wymienić formaty faktycznie przetestowane. |
| **09 · Policies and Update Management** | Zasady AU/sterowników/Store, operacje na usługach, ukrywanie WUA, odczyt i obsługiwany zapis CSP, dziennik i odtwarzanie. Dla PFN osobne pola konfiguracji i zaobserwowanego efektu automatycznego. | N4 i konflikt po cudzej zmianie z N6. Sprawdzić GPO globalne, konkretną ofertę WUA i politykę rodziny z aplikacją kontrolną. Status eksperymentalny pozostaje przy mechanizmie aż do pomiaru. Pin wersji wymaga oddzielnego potwierdzenia. |
| **10 · Testing and Compatibility** | Testy jednostkowe, integracyjne i regresyjne. Porównanie F01–F15 oraz N1–N6 na Windows x64, na NTFS/ReFS oraz standardowym i zmodyfikowanym LTSC. Negatywne przypadki usług, sieci, COM, wygasłego URL i przerwania. | Potwierdzić działanie kompletnego WuMgr na Windows 11 24H2 / LTSC 2024 x64 build 26100. Każdy deklarowany scenariusz ma wersję programu, build OS, konto, wolumin, wynik i odnośnik do dowodu. Oddzielić dane z kompilacji CI, testów jednostkowych i pomiarów właściciela. Uzupełnić [macierz](COMPATIBILITY.md). |
| **11 · CI/CD and Releases** | GitHub Actions dla kompilacji x64 i dozwolonych testów jednostkowych i osobny przepływ wydawniczy. Archiwa przenośne dla `win-x64` (self-contained i framework-dependent do porównania), listy plików, licencje, sumy SHA-256, instrukcje budowania, dokumentacja użytkownika i CLI Reference. | Z oznaczonego commitu odtworzyć build, pobrać artefakty CI, sprawdzić ich sumy i uruchomienie rozpakowanych wydań na minimalnym systemie. Wydać pierwszą stabilną wersję z jawnym zakresem zgodności i znanymi ograniczeniami. |

## Wykonawca i kryteria odbioru Stage 03–11

[AGENTS.md](AGENTS.md) obowiązuje we wszystkich etapach. Agent i CI mogą kompilować, publikować, sprawdzać kod statycznie oraz wykonywać jednostkowe testy niezależne od rzeczywistego Windows. Wszystkie próby uruchomieniowe i integracyjne wykonuje właściciel. Agent przygotowuje jeden pakiet binariów, skryptów, poleceń, oczekiwań i wymaganych logów na zakończenie etapu. Stan niewykonanej próby to `PENDING_MANUAL_VALIDATION`. Prace nad kodem, które mogą postępować bez pomiaru, są kontynuowane. Odbiór zgodności w danym scenariuszu wymaga przeanalizowanego logu z identyfikacją binariów i środowiska.

| Etap | Zakres ręcznego potwierdzenia właściciela |
|---|---|
| 03 | Start aplikacji, rzeczywiste sesje terminalowe, WUA, callback, Harmonogram zadań oraz minimum 26100.x. |
| 04 | Adaptery Core z rzeczywistym WUA, usługami, politykami i konfiguracją Windows. Modele, planowanie i wyniki częściowe nadają się do jednostkowych testów na danych. |
| 05 | Uruchomienia CLI/TUI jako procesów, konsola interaktywna, przekierowania, klawiatura, rozmiar i parzystość operacji. |
| 06 | Natywna usługa DCAT, pakiety AppX/MSIX, odczyt inwentarza i oferta R1. |
| 07 | Konta, elewacja, zakresy skanowania i stan rejestracji pakietów (N1). |
| 08 | Transfer, cache, podpis, odnowienie URL, eksport i instalacja (N2–N3). |
| 09 | Zapis i odtworzenie polityk, usług, ukrycia i efekty CSP/GPO (N4, N6). |
| 10 | Pomiary integracyjne/regresyjne w macierzy Windows, LTSC, NTFS/ReFS i kont. |
| 11 | Uruchomienie opublikowanego pakietu, odbiór wydania na minimalnym kliencie. |

## Kolejne checkpointy

Każdy etap ma osobną gałąź lub jednoznaczną serię commitów. `RESUME.md` odnotowuje rewizję wejściową, decyzje, wykonane próby i pozostałe warunki. Dowód z Windows powinien rozróżniać test z repozytorium, pomiar zewnętrzny i deklarację API. W repozytorium utrzymywać niewielkie, oczyszczone przykłady oraz skróty większych artefaktów z podaniem miejsca i okresu ich dostępności. Mechanizmy R1 są ustaloną podstawą implementacji. Powtórzenie zakończonej próby ma sens, gdy zmienił się program, badana teza albo środowisko. [Procedury B0–B6 i N1–N6](COMPATIBILITY.md)
