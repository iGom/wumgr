# WuMgr · punkt wznowienia

## Stage 11 · CI/CD i wydania

Gałąź `feature/stage-11` wychodzi z odbioru `fb15c0dccee637944320d2d53477b2909631204f`. Pierwsze wydanie stabilne wymaga potwierdzenia uruchomienia konkretnego pakietu przez właściciela.

**Windows CI zakończone sukcesem** dla `0a391e331865c39b1df3718443ab0359707fb953`. [Pakiety](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135806880) · [Dowody CI](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135841881) · [SHA-256 i polecenie odbioru](validation/stage-11/README.md)

Następna decyzja dotyczy wydania po otrzymaniu raportów `*.result.json` ze startu obu wariantów. Przepływ tworzenia szkicu jest ręczny i wymaga obecności na domyślnej gałęzi master. Wznowienie pomiarów `exact_fe3` oraz `stale_metadata` zależy wyłącznie od dostępności odpowiednich ofert.

### Checkpointy Stage 11

- FIX-11E · CI 50095580556 / 154453291019. Nowe testy pakowania 7/7 PASS, zachowane C# 128/128. Inspekcja PE i manifesty PASS, framework-dependent 46 wpisów, self-contained 241. Weryfikacja na podstawie logów, metadanych oraz małego artefaktu dowodowego. Definicja promocji 2f593ab. Oba nowe starty mają status PENDING_MANUAL_VALIDATION.

- FIX-11D · Ręczne tworzenie szkicu GitHub Release po akceptacji obu wariantów. Weryfikacja tagu, źródeł, pochodzenia przebiegu i sum przed przekazaniem istniejących ZIP. YAML odczytany, bash -n przeszedł dla trzech kroków. Wywołanie produkcyjne wymaga definicji na master, tagu i potwierdzenia właściciela. Kolejny zapis obejmie wyniki oraz identyfikatory artefaktów.

- FIX-11C · Po odmowie zbiorczej aktualizacji ref zapisano workflow przez GitHub Contents API i potwierdzono oba SHA na gałęzi (9c8e154, 9c90607). Skrypt publikacji zapisano tą samą drogą w 0a391e331865c39b1df3718443ab0359707fb953. GitHub zarejestrował [przebieg 50095580556](https://github.com/iGom/wumgr/actions/runs/50095580556). Windows CI dla release win-x64, dwa locked restore i publish, analiza pięciu komponentów w każdym układzie, dwa artefakty Actions. Stage 10 reaguje na push wyłącznie na swojej gałęzi. Odczytano oba YAML i sprawdzono zgodność SHA interop. Git potwierdził brak zmian wejść C# od f0c4dc9. Następnie odczytać wynik CI, przygotować promocję tego samego pakietu po odbiorze i zapisać raport.

- FIX-11B · Przewodnik terminala i CLI Reference w docs, OWNER.md i izolowana próba startu obu nowych układów plików. Sprawdzono odnośniki w przewodnikach i składnię przykładów względem parsera oraz skrótów TUI. Analiza składni PowerShell w planowanym CI. Oba starty pakietów pozostają PENDING_MANUAL_VALIDATION. Dalej integracja Build.ps1, workflow i instrukcja wydania.

- FIX-11A · Pakowanie FDD i self-contained z osobnymi manifestami, inwentarzem NuGet, licencjami, CRC oraz SHA-256. Inspektor PE uwzględnia oba hosty produkcyjne i granice zależności. Składnia obu plików Pythona sprawdzona. Siedem nowych prób na plikach syntetycznych czeka na pierwsze CI razem z kompilacją. Dalej przewodniki, skrypt właściciela, integracja Windows i przepływ wydania.

## Stage 10 · odbiór końcowy 17 grudnia 2026

Właściciel zatwierdził przejście do Stage 11. Macierz bazowa po retestach obejmuje 41 PASS i 1 OWNER_CLOSED (FIX-10, zachowany wynik formalny sieci). Osobno potwierdzono A/B/A2 dla polityki PFN na Enterprise N 26300.9974 i siedem faz retestu f0c4dc9 na LTSC 26300.10253 z ReFS. Przywrócono AutoDownload=2, CSP obu rodzin do 0 i App Installer Full 1.30.320.0 w odpowiednich środowiskach.

Do późniejszej walidacji przechodzą tylko dwa dodatkowe przypadki, ze statusem `PENDING_MANUAL_VALIDATION`. Są to rzeczywista oferta `exact_fe3` oraz odmowa `stale_metadata` na wygasłym korzeniu Pending. Wznawiać przy odpowiedniej ofercie. Wcześniejsze wpisy opisują stan poszczególnych pomiarów. [Rozliczenie Stage 10](validation/stage-10/FINAL.md) · [Macierz](validation/stage-10/final-matrix.csv) · [Retest LTSC](validation/stage-10/remediation/owner-f0c4dc9-ltsc.md) · [Polityki](validation/stage-10/remediation/owner-10-effect-r4.md)

Punkt wejściowy `63964f80ef618234c6578ad6dc8f3cf9cb973895`. Z raportem CI porównano SHA-256 ZIP i EXE, źródło, SDK oraz numer przebiegu. Zachowano 128/128 z CI 48734521947. Rozpoczęto prace nad przenośnymi pakietami produkcyjnymi na `feature/stage-11`.

## Historyczny pakiet po 07D · 11 grudnia 2026

Najpierw wykonaj `BindingControl` na tym samym koncie, wskazując zachowany workspace z 981c27d jako `-PriorWorkspace`. Z otrzymanego `raw/binding-control.json` weź `workspaceWithHistory` do następnych prób. Historyczny FAIL pierwszej instalacji Full i odmowa przed uruchomieniem WUA dla Stub pozostają w raporcie. Nowa instalacja Stub, odczyt kolektora PS5.1, aktualna oferta exact_fe3 i dokładne akcje korzenia w TUI mają status `PENDING_MANUAL_VALIDATION`. [Polecenia i oczekiwane wyniki](build/stage-10/RETEST.md)

Źródło binariów `f0c4dc9d49f4e9d7ec82151f011e55f92aea3e6b`. SHA-256 wewnętrznego ZIP `47644c5bbe6eb867bfd948d335830c5be7490a1079232249b736771c45dafb08`. SDK 11.0.101, 128/128 testów jednostkowych, siedem grup asercji PowerShell, zero ostrzeżeń i błędów. CI sprawdziło CRC 270 wpisów ZIP, sumy 269 plików manifestu i 7 plików PE/AMD64. [Pakiet win-x64](https://github.com/iGom/wumgr/actions/runs/48734521947/artifacts/16496317393) · [Mały artefakt dowodowy](https://github.com/iGom/wumgr/actions/runs/48734521947/artifacts/16496520395) · [GitHub Actions](https://github.com/iGom/wumgr/actions/runs/48734521947) · [Raport CI](validation/stage-10/remediation/ci-ltsc-r2.json) · [Wyniki jednostkowe](validation/stage-10/remediation/ci-ltsc-r2-unit-tests.txt)

## Wcześniejszy odbiór Stage 10 · LTSC / 981c27d

10 grudnia właściciel potwierdził conhost 4/4, F2/F3/Ctrl+F3, instalację Dolby i odroczoną rejestrację Terminal bez retry. Pełny raport zachowuje FAIL kolektora PS7, pierwszy niepotwierdzony wynik instalacji Full i zablokowaną instalację Stub. Kod i testy kolejnej wersji obejmują generacje dziennika, rzeczywisty stan po każdej próbie, referencję WinRT i komunikat o TTL. Kontrola w nowym workspace ma być osobnym odczytem porównawczym, a poprzedni workspace pozostaje źródłem historii. F3/Shift w Windows Terminal poza zakresem właściciela. Stage 11 pozostaje odrębny. [Raport pomiarów](validation/stage-10/remediation/owner-981c27d-ltsc-r2.md)

### Checkpointy LTSC r2

- FIX-09 / 10-effect — osobny pomiar Enterprise N/NTFS na ad35ca0. B/After PASS funkcjonalny, CSP przywrócony pod SYSTEM, A2/Before z aktywnym oknem. Pełne A/B/A2 pozostaje PENDING_MANUAL_VALIDATION. [Wyniki r3](validation/stage-10/remediation/owner-10-effect-20261210-r3.md)

- FIX-21 / FIX-22 / QA-05 — pakiet po 07D porównuje czysty workspace z kopią historycznego receipt. Chroni oryginał skrótem, porównuje oba skany i rejestracje, pozwala osobno zapisać wymuszone przygotowanie, instalację Stub i wynik tej próby. Instrukcja obejmuje również exact_fe3, dokładne menu korzenia i końcowe przywrócenie Full. Statycznie sprawdzono 84 unikalne ID, siedem wskazanych przypadków i zgodność profilu. Poprawione ścieżki Windows czekają na odbiór właściciela. [Instrukcja](build/stage-10/RETEST.md)

- FIX-UI-03 — menu surowego korzenia DCAT wyświetla odczyt statusu raz. Regresja obejmuje dokładne akcje korzenia niepobranego, pobranego i zainstalowanego. Odbiór tego menu w TUI pozostaje PENDING_MANUAL_VALIDATION.

- FIX-QA-05 — kolektor Full/Stub izoluje rzeczywisty odczyt WinRT w systemowym x64 Windows PowerShell 5.1 z pełną nazwą assembly. Weryfikuje wersję hosta, SID, rodzinę, dokładny Main, IsStub i preferencję jako osobne obserwacje. Przy odmowie po TTL skrypt podaje źródła przeterminowanych danych i polecenie odświeżenia. Dodano testy pozytywne i negatywne dla powiązania referencji. Natywny odczyt PS5.1 pozostaje próbą właściciela.

- FIX-22 — każda nowa próba zapisuje najpierw wynik WUA, następnie niezależny odczyt dokładnego root i Main. `unconfirmed` zostaje przy pierwszej próbie, nawet gdy późniejsza instalacja otrzyma `confirmed`. Historyczne wpisy v1 bez odczytu pokazują `legacy_unknown`. Dla 06A zachowano prawdziwy negatywny przypadek w teście przenośnym. Kolektor PS5.1 i pakiet stanowią następny przyrost.

- FIX-22 — aktywna generacja przechowuje własne Main, czas obserwacji i próby. Świeża projekcja może rozpocząć generację Stub dla tego samego korzenia, grafu, rodziny i SID. Odczyt z cache jest pasywny. Spóźnione wyniki trafiają do właściwej generacji. Dodano przenośną regresję z rzeczywistego dziennika v1 i testy zmiany rewizji, SID, grafu oraz kolejności zapisu. Weryfikacja działania na Windows `PENDING_MANUAL_VALIDATION`.

- Potwierdzono raport CI źródła 981c27d, 126/126 przenośnych testów, manifest, CRC i 7 plików PE. Odczytano sześć małych archiwów właściciela, w tym obie historyczne odmowy i migawkę stanu. [Raport CI](validation/stage-10/remediation/ci-981c27d.json)

## Stan po retestach r2 i r8 · 8 grudnia

FIX-19 odebrany funkcjonalnie, FIX-20 zamknięty. Interaction 7/7 PASS i zgłoszenia szczegółowe pozostają zapisane osobno. Historyczny formalny FAIL QA-03 i PENDING FIX-07 zachowane. Wznowienie od opublikowanego ad35ca0. Docelowe prace to wybór Full/Stub i fallback dokładnego FE3, odczyt odroczonej rejestracji, pasek sekcji, komunikaty oraz walidatory QA-03/04. Canary odroczone, 10-effect OWNER HOLD. [Dowody i statusy](validation/stage-10/remediation/owner-e64263f-20261208.md)

## FIX-21 · implementacja po CU05 · 8 grudnia 2026

CU01–05 właściciela: potwierdzono Full/Stub, niezależny od aktualnego IsStub wybór preferencji w dwóch próbach stagingu oraz dokładny Main Xbox z FE3 bez zgodnego DisplayCatalog. CU05 native WUA succeeded, root cached, Main bez zmian; install NOT_RUN. Pierwszy przyrost kodu zachowuje ApplicabilityBlob z obu źródeł, wiąże FE3 z numeric ID/moniker i odczytuje IsStub oraz StubPreference oddzielnie. Resolver nadal niezmieniony, następny przyrost: stosowalność i fallback FE3 z regresjami. Kompilacja/testy jednostkowe do potwierdzenia w CI; Windows `PENDING_MANUAL_VALIDATION`. Nie powtarzać CU01–05.

## Historyczny pakiet odbiorczy Stage 10 · 7 grudnia 2026

Źródło `e64263fde433b2af97cc141832c04b0fac54e802`. SHA-256 wewnętrznego ZIP `be835b226484166e1c6d3ef9f4e9eb93fee4089d8eb8d47d5772a6ad7f68d637`. CI zakończyło Release z SDK 11.0.100, 0 ostrzeżeń i 0 błędów. Wykonano 123/123 testy jednostkowe oraz cztery zestawy przenośnych asercji PowerShell. CI sprawdziło 265 wpisów ZIP, 264 pliki manifestu i 7 obrazów PE/AMD64. [Pakiet win-x64](https://github.com/iGom/wumgr/actions/runs/47814837150/artifacts/16057232435) · [Dowody CI](https://github.com/iGom/wumgr/actions/runs/47814837150/artifacts/16057262387) · [Wynik kompilacji](https://github.com/iGom/wumgr/actions/runs/47814837150)

| Zakres | Checkpoint implementacji | Następny pomiar |
|---|---|---|
| FIX-19, profile FE3 i przygotowanie korzenia | `39f2bc0`, `5a2eb88`, `e64263f`. Testy przenośne używają kontrolnych odpowiedzi właściciela dla pięciu rewizji. | CatalogUpdates na niepobranej bieżącej ofercie, osobno przygotowanie i instalacja |
| FIX-20, CBS z MUM/MumX | `19c1f0a`. Testy obejmują klasyczny pakiet .NET, rzeczywiste dane LCU oraz odmowę przy konflikcie, brakach lub ochronie. | Dokładne usunięcie WuMgr i CbsAfter z własnym receipt po wymaganym restarcie |
| UI-01–08, QA-01–02 | `893026c`, `99b34d5`, `e64263f`. Źródło wybiera kontekst wiersza, czyta rzeczywisty tryb AU i rozdziela wykrycie hosta od etykiety właściciela. | Interakcja w zmienionych widokach, formalny HostInput |
| FIX-10 i 10-effect | Zamknięty przez właściciela zakres FIX-10. 10-effect ma OWNER HOLD. | Poza bieżącym planem |

Stage 10 jest gotowy do częściowej walidacji nowego źródła. Nowe próby Windows mają status `PENDING_MANUAL_VALIDATION`. Powrót po logach właściciela. [Zbiorcze polecenia](build/stage-10/RETEST.md) · [Raport CI](validation/stage-10/remediation/ci-20261207-r5.json) · [Wyniki jednostkowe](validation/stage-10/remediation/ci-20261207-r5-unit-tests.txt) · [Odbiór a04e166](validation/stage-10/remediation/owner-a04e166-r5.md)

## Retest właściciela · 7 grudnia 2026

Na a04e166 właściciel zamknął FIX-10 i usunięcie pakietu .NET przez WuMgr. Osobne natywne usunięcie LCU z restartem ma REFERENCE PASS. Dalszy zakres obejmuje FIX-19 (FE3 zwraca HTTP 200 bez plików), FIX-20 (utrata metadanych DISM przy MumX), UI-01–08 i QA-01–02. Formalne CatalogUpdates i CbsAfter wymagają danych z poprawionego klienta. Canary odroczone decyzją właściciela, 10-effect OWNER HOLD. [Pełny stan prób](validation/stage-10/remediation/owner-a04e166-r5.md)

## Wcześniejszy pakiet Stage 10 po odbiorze r6

Binaria pochodzą z `a04e166d676aa5a506af7b72c5323b369613ebb8` na `feature/stage-10`. SHA-256 wewnętrznego ZIP wynosi `674a2d0630b31dee9eb0b03616f0b6c737e60370d756e1c58d85478fd8c461e3`. [Pakiet win-x64](https://github.com/iGom/wumgr/actions/runs/47712750631/artifacts/16013817170) · [Mały artefakt dowodowy](https://github.com/iGom/wumgr/actions/runs/47712750631/artifacts/16013712136) · [Run CI](https://github.com/iGom/wumgr/actions/runs/47712750631)

Release z SDK 11.0.100 przeszedł 120/120 testów jednostkowych i trzy zestawy asercji PowerShell. CI zgłosiło 0 ostrzeżeń i 0 błędów. Sprawdziło CRC wszystkich 261 wpisów ZIP, manifest SHA-256 dla 260 plików i siedem obrazów PE/AMD64. [Raport CI](validation/stage-10/remediation/ci-r6.json) · [Lista wyników jednostkowych](validation/stage-10/remediation/ci-r6-unit-tests.txt)

| Zakres | Stan dla następnej sesji |
|---|---|
| FIX-01, FIX-13 i FIX-18 | Odebrane przez właściciela na wcześniejszych binariach 3ea4810. [Pomiary r6](validation/stage-10/remediation/owner-20261206-r6.md) |
| FIX-10 | Limity WUA/DCAT bez przyrostu bajtów i czasu całkowitego, anulowanie oraz wynik dostawcy. Próby `Failure/stall` i `Failure/network` na nowym pakiecie mają status `PENDING_MANUAL_VALIDATION`. |
| FIX-07, FIX-17 i interfejs | `HostInput` mierzy osobno F3, Ctrl+F3 i zakresy myszy. `Interaction` obejmuje pasek poleceń, typowane ustawienia i anulowanie planu w Windows Terminal, Canary i conhost. `PENDING_MANUAL_VALIDATION`. |
| Aktualizacje aplikacji | `CatalogUpdates` dla świeżej oferty z niezależnym pomiarem i bez uprzedniego transferu. CLI i TUI korzystają z tego samego połączenia PackageManager, WUA, DisplayCatalog i FE3. `PENDING_MANUAL_VALIDATION`. [Referencja Xbox Identity](validation/stage-10/remediation/owner-xboxidentity-20261206.md) |
| 10-uninstall | Właściciel wybiera kwalifikujący się pakiet CBS. `Uninstall` zapisuje odczyty i decyzję DISM. Przy wymaganym restarcie `CbsAfter` sprawdza stan końcowy. `PENDING_MANUAL_VALIDATION`. |
| 10-effect | **OWNER HOLD** do kolejnej decyzji właściciela. |

Stage 10 pozostaje otwarty do odbioru. Historyczna macierz 42 przypadków zachowuje 38 PASS, 2 FAIL i 2 PENDING. [Zbiorcza instrukcja](build/stage-10/RETEST.md) · [Macierz regresji](build/stage-10/MATRIX.md)

## Historia FIX-13 · korekta kompilacji CI · 6 grudnia 2026

[Run 47673513299](https://github.com/iGom/wumgr/actions/runs/47673513299) na `0b13415` zakończył build błędem CS0136 w `WuMgr.Tests/Program.cs:62`: lokalna zmienna `report` w gałęzi owner-stage10-notice kolidowała z deklaracją `report` w zewnętrznym zakresie Main. Zmieniono wyłącznie nazwę lokalną i dwa odwołania na `noticeReport`, bez zmiany wywołania Submit, serializacji lub kodu wyjścia. Sprawdzenie statyczne zakresów i różnicy; kompilacja oraz jednostki wymagają nowego CI. FIX-18/01/13 odbiór PENDING_MANUAL_VALIDATION; FIX-10/07/17 nadal otwarte. 10-effect pozostaje OWNER HOLD.

## Delta właściciela · 6 grudnia 2026

Stage 10 OPEN. Enterprise N 26H2 x64 na NTFS z Microsoft Store stanowi drugie środowisko pełnej walidacji obok LTSC/ReFS bez Store. Pomiary rozróżniają 26300.9974 i 26300.10075. Historyczna macierz 42 ma 38 PASS, 2 FAIL i 2 PENDING. Na źródle `765b126` instalacja WUA Defender i polling mają funkcjonalny PASS, predykat historii FAIL. W Canary F3 dotarł do osobnego odczytu Win32, a w próbie TUI na poziomie driver-key odczytano tylko F2. Timeout transferu Enterprise N ma FAIL, a błąd dostawcy po 54 min 18 s dokumentuje ETL. FIX-18 ma zidentyfikowany mechanizm awarii gettera; wynik na wadliwej rewizji po poprawce jest otwarty.

**10-effect jest wstrzymany decyzją właściciela.** Poprzedni eksperyment LTSC został przerwany, rollback zakończył się PASS. FIX-09 Reserved Storage 7/7 i DCAT CatalogCompare 8/8 są zamknięte. Osobne pomiary WPN potwierdziły rejestrację handlera przy pierwszym Show. [Handoff obu platform](validation/stage-10/remediation/owner-enterprise-n-20261206.md) · [Wyniki WPN](validation/stage-10/remediation/owner-wpn-20261204.md)

## Pakiet odbiorowy po r5

Źródła `765b12627f32befde48b86c52ee84c16b08a28c8`. [CI 47159664899](https://github.com/iGom/wumgr/actions/runs/47159664899) zakończyło się powodzeniem z SDK 11.0.100. Wewnętrzny ZIP ma SHA-256 `f2760947cadafb96091d2e1c55a2e7e42351f824ca36a081aa3e04d9da007f84`. [Pakiet win-x64](https://github.com/iGom/wumgr/actions/runs/47159664899/artifacts/15751999827) · [Mały artefakt dowodowy](https://github.com/iGom/wumgr/actions/runs/47159664899/artifacts/15752239290) · [Instrukcja właściciela](build/stage-10/RETEST.md)

CI wykonało 114/114 testów jednostkowych i dwa zestawy asercji PowerShell, sprawdziło CRC i SHA wszystkich 256 wpisów oraz siedem PE/AMD64. Do odbioru pozostaje jedna sesja HostInput w Canary oraz pomiar kolektora na dwóch osobnych przyszłych ofertach Defender (WUA i EXE). Te próby mają status `PENDING_MANUAL_VALIDATION`. Okno A/B/A2 pozostaje na dotychczasowym pakiecie, debug WPN prowadzi właściciel. [Raport CI](validation/stage-10/remediation/ci-r5.json)

## Historyczny stan Stage 10 OPEN · obserwacje właściciela r5

Na buildzie 26300.10075 instalacja KB2267602 rev 200 przez WUA ma funkcjonalny PASS. Kolektor przerwał się przed historią i reskanem. Dalsza praca obejmuje niezależne zebranie tych dowodów oraz ślad F3 w Canary. Właściciel prowadzi debug WPN i kontynuuje rozpoczęte okno A na poprzednim pakiecie. Historyczna macierz 42 przypadków pozostaje na poziomie 38 PASS, 2 FAIL i 2 PENDING_MANUAL_VALIDATION. [Pomiary r5](validation/stage-10/remediation/owner-r5.md) · [Raport WPN](validation/stage-10/remediation/owner-fix13-wpn.md)

## Wcześniejsza walidacja właściciela r4

Na `b37a16c67f882719b69b432cbc102c7e460649d8` właściciel potwierdził grupy, dane History, tytuł w Resolving, role Power Users, kopiowanie, zakresy z klawiatury, zadanie bez okna i 9/9 kryteriów natywnej konfiguracji. Odczyt i plan DISM były zgodne na systemowym ReFS. W TUI zawiodły F3 oraz zakresy myszy. Trzy skany z pending=1 zakończyły się powodzeniem, a powiadomienia błędem 0x80070490. Etap pozostaje otwarty z **38 PASS, 2 FAIL i 2 PENDING na 42**. `10-effect` jest jedyną aktywną próbą. Właściciel odłożył zakończenie A. Oddzielne wyniki napraw oraz `10-native-settings` nie zwiększają mianownika. [Raport r4](validation/stage-10/remediation/owner-r4.md) · [Macierz z przypisaniem źródeł](validation/stage-10/remediation/owner-r4.csv)


## Pakiet poprawek po r4

Źródła `0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1`, CI `47098306511` SUCCESS. 113/113 testów zarządzanych i osobny test predykatów Defender PASS, 0 ostrzeżeń i błędów. CI sprawdziło 254 wpisy ZIP i 7 obrazów PE/AMD64. SHA-256 wewnętrznego pakietu `9979a01faf3f93609f5b2548bf608304eae130f63491fb87b6d9a45f318b336b`. Natywny odbiór nowych zmian ma status `PENDING_MANUAL_VALIDATION`. [Pakiet](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15713897668) · [Mały raport CI](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15715550282) · [Raport FIX](validation/stage-10/remediation/README.md) · [Instrukcja właściciela](build/stage-10/RETEST.md)

## Wcześniejszy odbiór Stage 10 · r3

38 PASS, 2 FAIL, 2 PENDING na 42 scenariusze. Próby Windows wykonał właściciel na `3027874593c854f9be77bb4fbd4a885cc4ac7089`, LTSC/ReFS 26300.10075. Osobny build `8a7fcd4efd6c586c9e5e1f8adaf004ea8a0669e7` ma identyczny kod aplikacji i własną certyfikację CI (107/107). Zaliczono R1 portable, deploy z zależnością, rozpoznanie brakującego frameworka po BlockMap i natywne anulowanie drugiej pozycji. 10-disk zachowuje PASS. Wykonane próby FIX-02–05/11/14/15 są odebrane w zmierzonym zakresie.

Otwarte FAIL: 10-network i 10-notice. PENDING_MANUAL_VALIDATION: 10-uninstall (WU 0/12, MU 0/17 kwalifikujących się) oraz 10-effect (okno A/B/A2 na poprzednim buildzie). Retest bez sieci dopiero po A/B/A2. Eksperyment Reserved Storage po walidacji Stage 10 i oknach CSP. [Raport właściciela](validation/stage-10/remediation/owner-r3.md) · [Stan 42 scenariuszy](validation/stage-10/remediation/owner-r3.csv)


**Historyczny punkt wejścia r7 na `feature/stage-10`.** Walidacja poprzedniego builda `aee06dd` obejmuje 34 PASS, 4 FAIL i 4 PENDING na 42 przypadki. Raport, 42-wierszowa macierz i historyczny capture R1 mają własny checkpoint. SHA-256 raportu `3c4689a7261826ec709326b4d7133afb74e0c4b49c2d77d415b96ca2be4af569`. Właściciel nadal prowadzi eksperyment `10-effect`. Dla `10-uninstall` wykazał WU 12/0 i MU 17/0 po ResetBase. Oba pozostają PENDING_MANUAL_VALIDATION. [Raport](validation/stage-10/remediation/owner-r7.md) · [Macierz wyników](validation/stage-10/remediation/owner-r7.csv)

### Checkpointy poprawek r7/r3

- FIX-21/22, FIX-QA i FIX-UI — nowy profil retestu zawiera wspólny pakiet, fazy CatalogVariants, VariantAfter i DeferredStatus oraz cztery ukierunkowane obserwacje interakcji. Lokalna kontrola statyczna sprawdziła JSON, unikalność identyfikatorów, powiązanie faz, składnię pakowania i diff. Następny checkpoint zapisze rzeczywisty wynik kompilacji, dozwolonych testów jednostkowych, integralności i linki Actions. Pomiary nowych binariów na Windows pozostają `PENDING_MANUAL_VALIDATION`. [Instrukcja](build/stage-10/RETEST.md)

- FIX-21/22 — uzupełniono warunek wyboru pojedynczego jawnego wariantu Stub i zapis osobnych flag restartu WUA. Dziennik instalacji scala kolejne próby z bieżącą generacją zapisu. Dodano test plikowego odczytu dwóch prób na danych zarządzanych. Instrukcja walidacji i wspólny CI w przygotowaniu.

- FIX-UI-01/03/09/10 — klikalny wiersz poleceń nad tabelą pokazuje akcję bieżącej sekcji również po zmianie rozmiaru. Menu wiersza aplikacji obejmuje wybrany rekord. DISM 740 zachowuje HRESULT i wyjaśnia potrzebę elewacji. Conhost używa znaków ASCII na przyciskach i wyłącza cienie kontrolek. Dodano asercje odczytu błędu i menu rejestracji. Ocena widoczności w obu hostach `PENDING_MANUAL_VALIDATION`.

- FIX-QA-03/04 — Walidator sprawdza `data.operation` i typy flag trzech rzeczywistych planów Xbox TCUI. Formalny pomiar conhost sprawdza każdą kontrolkę konsolową, przejście F2 oraz parę zmian kierunku tej samej kolumny. Ślad rezerwuje miejsce osobno dla każdej warstwy. Przenośne fixtures obejmują historyczny brak F2, sześć prawidłowych zmian i przypadki negatywne. Wykonano statyczną kontrolę diff, CI i retest właściciela przed odbiorem.

- FIX-22 — Rozdzielono wynik instalacji i późniejszy stan aplikacji. `apps install-status ROOT` odczytuje ofertę, graf, oba Main i pending. Dziennik zachowuje historyczne HRESULT. Procesy są obserwowane w sesji właściciela. Przygotowano testy CU35–37, różnej rewizji i niepełnego odczytu; kompilacja i testy grupowane w następnym CI. Walidacja Windows `PENDING_MANUAL_VALIDATION`.

- FIX-21A/B: wspólny odczyt reguł Bundle, wersji platformy i preferencji Full/Stub, dokładny fallback FE3 z kontrolą korzenia, kategorii, rodziny, rewizji i pliku, źródło oraz powód decyzji w JSON/TUI. Dodano regresje z CU01/CU04; oczekują na zbiorcze CI. Nowe odczyty Windows PENDING_MANUAL_VALIDATION.

- CI 47814485686 wykryło CS8978 w odczycie pustego cache FE3. Poprawiono dopasowanie typu, uzupełniono asercje dla odpowiedzi A bez danych i dołączono aktualną macierz retestu do pakietu. Ten historyczny build nie wyprodukował binariów.

- QA-01/02 oraz FIX-19/20: walidator rozpoznaje host także przy odziedziczonym WT_SESSION, wiąże receipt z buildem i następnym startem, wybiera dokładny pakiet CBS według KB lub tożsamości i odróżnia przygotowanie korzenia od osobnej instalacji. Zestaw próbuje tylko otwarte scenariusze. Dane Windows zbiera właściciel.

- FIX UI-01–08: pasek poleceń bez cienia, bezpośredni skan aplikacji, menu jednego wiersza, szczegóły i edycja, odczyt trybu AU przy istniejącym harmonogramie, osobne pola WUA i pewności identyfikacji, przyczyna kwalifikacji CBS oraz informacje o restarcie. Dodano regresje przenośne. Renderowanie, kliknięcia i rzeczywiste operacje pozostają PENDING_MANUAL_VALIDATION.

- FIX-19 · CLI apps download --install-root i osobna akcja TUI pozwalają przygotować cache dokładnego korzenia natywnym WUA bez zewnętrznej sesji COM. Wymagane są bieżący graf, tożsamość, SID, scope i typ instalacyjny. Pobranie liścia i jawna instalacja mają odrębne plany. Dodano test kontraktu i przewidziano osobny pomiar właściciela.

- FIX-20 · zachowano pola natywne DISM przy braku MUM. Dokładny kontener MumX i widoczna rejestracja o tej samej tożsamości mogą kwalifikować nadrzędny LCU do decyzji CBS. Właściwość ExpressType=Baseline z rzeczywistego pakietu kontrolnego blokuje zmianę. Przed wywołaniem DISM ponawiana jest pełna kwalifikacja. Dodano regresje z trzech rekordów RollupFix i receipt .NET. W10UI przypięto jako referencję bez kopiowania batch. Z oryginalnych bajtów odtworzono poprawny SHA-256 receipt .NET. Odbiór produktu LCU/CbsAfter nadal wymaga oryginalnego receipt po restarcie.

- FIX-19 · wprowadzono profil ekspansji FE3 zweryfikowany w CU-02A (56/556 ID), klucz cache z wersją i kanałem, liczniki struktury SOAP i dodatkowe zapytania dla brakujących dokładnych rewizji w kategoriach zależności oraz Retail/WIS. Puste odpowiedzi nie są utrwalane jako świeże metadane. Stan natywny jest osobny od pewności tożsamości. Z czterech odpowiedzi właściciela utworzono redagowane fixture A/B. Ich struktury i pochodzenie zweryfikowano statycznie. Testy przenośne wykona wspólne CI.

- FIX-10-uninstall/10-network · po mutacji CBS unieważniane są oferty WUA bieżącego kontekstu z kontrolą wersji pliku. Wynik DISM, restart, odczyt WUA i błąd dostawcy mają oddzielne pola. Skrypt zachowuje niezależny odczyt CBS przy częściowym wyniku i pierwotny błąd transferu przy błędzie odczytu ustawień. Dodano regresję kombinacji wyników. Następny wspólny run CI dotyczy nowych źródeł, odbiór Windows pozostaje PENDING_MANUAL_VALIDATION.

- FIX-DCAT/TUI · CI 47711975671 dla f8db19c5 zakończyło się powodzeniem. W przeglądzie ścieżek wykryto możliwość skojarzenia stosowalności innego korzenia oraz zwrócenia migawki o błędnym rynku. Powiązano rodzinę, kategorię FE3 i ścieżkę właściwego korzenia, rozdzielono zaznaczenie tabel i cele install/download, dodano testy konfliktu korzeni, cache innego konta/rynku i timeoutu HTTP. Kontrola diff przeszła. Zmiany obejmie wspólne CI z poprawką dowodów CBS.

- FIX-10 · CI 47711791165 wykryło konflikt nazwy TaskScheduler z interopem. Jawny alias System.Threading.Tasks obsługuje kontynuacje. Oba limity są teraz dostępne także jako ustawienia workspace w TUI, z możliwością nadpisania dla pojedynczego polecenia. Usunięto martwą gałąź WUA uninstall z poprzedniej procedury właściciela. Nowy run wykonuje dozwolone testy.

- FIX-10/07/17/TUI/CBS/DCAT · przygotowano jeden zestaw r6 z HostInput, Interaction, CatalogUpdates, Failure/stall, Uninstall i CbsAfter oraz macierzą czynności. Sprawdzono lokalnie strukturę fixture, pola źródłowe i podział scenariuszy. Weryfikację kompilacji, testów, manifestu, CRC i PE wykonuje CI. Następny checkpoint zapisze jego rzeczywisty wynik.

- FIX-DCAT · dodano osobny pomiar Xbox Identity Provider. Pięć dokładnych rewizji wśród 21 rekordów FE3, Main 12.130.2510.6003 → oferta 12.130.16001.0. Dwa wcześniejsze exit 2 i późniejszy PASS zwykłego pobrania są opisane oddzielnie. Fixture zachowują krawędzie, nieznaną widoczność i wyższe numery 2017.x z katalogu. Nowy backend nadal oczekuje na własny odbiór.

- FIX-TUI · wspólny pasek i menu poleceń udostępniają sekcje, operacje, zaznaczanie, filtr, szczegóły, odświeżenie, anulowanie i wyjście. Dialogi polityk korzystają z wyborów i aktualnych wartości modelu Core, AU ma odrębny wybór dnia i godziny, źródła/PFN mają selektory, a pliki i katalogi natywne okno terminalowe. Plan nadal przechodzi przez dotychczasowe potwierdzenie i kontrolę uprawnień. Odbiór myszy i klawiatury w każdym hoście PENDING_MANUAL_VALIDATION.

- FIX-07/17 · Windows Terminal z pseudokonsolą używa wejścia ANSI biblioteki Terminal.Gui, conhost z widocznym własnym oknem używa sterownika Win32. Tabela przetwarza modyfikatory przed domyślną obsługą komórki. Dodano oddzielny wynik zakresów myszy i warstwy śladu bez rejestrowania wprowadzanego tekstu. Regresje historyczne Canary dotyczą poprzedniego pakietu. Skuteczność zmiany PENDING_MANUAL_VALIDATION.

- FIX-DCAT · udostępniono apps updates i tę samą operację w TUI. Wynik łączy zarejestrowane Main, stosowalność WUA, FE3 po dokładnej rewizji i katalog po PFN, korzeniu, rozmiarze i SHA-256. Wersje Bundle/Main oraz wielkości WUA i FE3 są odrębne. Cache per SID/region/kategoria działa offline, transfer WUA odświeża metadane rewizji. Test rzeczywistych fixture wymaga 3/15 dokładnych liści, siedmiu Bundle i odrzuca konflikt, inną rewizję oraz downgrade. Weryfikacja Windows PENDING_MANUAL_VALIDATION.

- FIX-DCAT · klient metadanych DisplayCatalog i FE3 używa publicznego produktu oraz GetCookie/SyncUpdates. Zachowuje dokładne rewizje, SHA-256, rozmiary i jawny profil urządzenia, a parser wiąże obie części odpowiedzi po NumericId. Wyciągi fixture pochodzą z trzech sprawdzonych plików właściciela. XML odtwarza strukturę protokołu z pomiaru JSON. Liczby min/max i opis WUA mają osobne odczyty. Pozostaje podłączenie listy aplikacji do CLI/TUI i odbiór na Windows.

- FIX-10-uninstall · DISM online enumeruje pakiety, wiąże manifest nadrzędny z dokładną tożsamością, sprawdza stan pod blokadą i usuwa jedynie jawnie potwierdzoną tożsamość CBS. Dodano CLI cbs list/show/remove, selektor TUI, niezależny odczyt po operacji, obsługę restartu i testy kwalifikacji. WUSA/KB usunięte ze ścieżki wykonawczej. Pomiar referencyjny właściciela zachowuje PASS, nowy backend PENDING_MANUAL_VALIDATION.

- FIX-10 · dodano osobne limity bez postępu bajtowego i czasu całkowitego, pojedynczy RequestAbort, odczyt EndDownload oraz ograniczone oczekiwanie na CleanUp. Klasyczne WUA i DCAT zachowują natywne wyniki i stan zakończenia. Walidator rozróżnia deadline aplikacji, watchdog i błąd sieci dostawcy. Dodano siedem przebiegów z kontrolowanym zegarem. Odbiór Windows PENDING_MANUAL_VALIDATION.

- FIX-13 · wyłącznie ERROR_NOT_FOUND w getterze Setting dopuszcza jeden właściwy Show. Stan nieustalony i post-check są zachowane w śladzie. Osobne próby first/warm/Disabled nie skanują WUA, rzeczywisty scheduler ma odrębny odbiór. Dodano testy z wstrzykniętymi getterami i Show, bez Windows. Pełny odbiór PENDING_MANUAL_VALIDATION.

- FIX-01 · odczytano bezpośrednio classic-reference i okno z archiwum właściciela. Zanonimizowana fixture zachowuje null dla ServiceID, exact 60673174/200 i natywne czasy. Korelacja wymaga dokładnej pozycji WuMgr, odróżnia brak informacji, konflikt i awarię odczytu. Przygotowano testy negatywne, git diff --check bez uwag. Historyczny FAIL pozostaje, EXE czeka na nowszą ofertę.

- FIX-18 · projekcja izoluje błędy natywnych getterów i pojedynczego ID, wystawia nieznane stany w cache/JSON/TUI i hamuje operacje wymagające nieustalonej właściwości. Regresja obejmuje zestaw 45 syntetycznych rewizji i oba typy wyjątku dla E_INVALIDARG. Sprawdzono diff, wykonanie regresji w zbiorczym CI. Odbiór na Windows PENDING_MANUAL_VALIDATION.

- FIX-18/10/01/13/07/17 · zapisano wyniki 765b126 i właścicielski hold 10-effect. Remote przed zmianami 439413d. Kolejne grupy obejmują izolację metadanych WUA, cykl życia transferu, korelację historii, WPN i obsługę wejścia. Archiwa i udane próby pozostają historyczne.

- FIX-01/07 · CI 47159664899 SUCCESS dla 765b12627f32befde48b86c52ee84c16b08a28c8. Raport i wyniki jednostkowe zapisane. Otwarte próby właściciela obejmują Canary, dwie nowe rewizje Defender, WPN i trwające A/B/A2. Stage 10 OPEN.

- FIX-01/07 · wspólny pakiet r5 obejmuje HostInput w Canary, nowe rewizje Classic i ManualClassic oraz oba raporty właściciela. Sprawdzono unikalność 42+14 ID, składnię XML projektów, JSON lockfile i zgodność profilu skryptu z pakowaniem. Źródła przygotowano do certyfikacji Windows CI. Natywne próby właściciela pozostają PENDING_MANUAL_VALIDATION.

- FIX-07 · nowa faza HostInput zapisuje dwa pomiary w wybranym terminalu: rekordy Win32 oraz przejście klawiszy przez Terminal.Gui i właściwy ekran Overview. Tryb właściciela zapisuje wyłącznie rozpoznane sekwencje funkcyjne i wynik sortowania. Dodano przenośny test dekodowania. Ręczny wynik Canary pozostaje PENDING_MANUAL_VALIDATION. Następny checkpoint obejmuje instrukcję r5 i certyfikację CI.

- FIX-01 · kolektor zapisuje osobno wynik instalacji, oba odczyty sygnatur, historię WUA, reskan, Pending i zdarzenia. Dodano ograniczone próbkowanie i testy z kontrolowanym zegarem, błędami oraz opóźnioną dostępnością. git diff --check bez uwag. Wykonanie jednostkowe w zbiorczym CI, odczyty Windows na kolejnej rewizji: PENDING_MANUAL_VALIDATION.

- FIX-01/07/13/17 · zapisano dowody r5 dla 0f5454d9, w tym Event 2000 #1534/#1535 i miejsce błędu WPN. Do przygotowania są poprawka kolektora, pomiar wejścia Canary i wspólny pakiet. Osobne wyniki r5 nie zmieniają bilansu 42 przypadków.

- FIX-01/07/10/11/13/17 · checkpoint certyfikacji pakietu 0f5454d. Run 47098306511 zakończony SUCCESS. Testy 113/113 oraz osobne predykaty PowerShell PASS, 254/254 CRC/SHA, 7 PE/AMD64. Nowe zachowania oczekują na właściciela według RETEST.md. Dalsza decyzja odbiorowa pozostaje w Stage 10.

- FIX-01/07/10/11/13/17 · zestaw r4 łączy walidator Defender, dedykowany test predykatów w CI, diagnostykę DCAT oraz ukierunkowane próby F3, myszy i toastu. RETEST.md wskazuje warunki odroczenia. Kontrola lokalna PASS: 42 historyczne ID zgodne z macierzą, 13 osobnych obserwacji, spójne manifesty skryptów i składnia projektu/YAML/Python. Build, jednostki, CRC, SHA-256 oraz PE publikuje nowy run CI.

- FIX-13 po r4 · śledzenie protocol/process-aumid/app-identity/shortcut-aumid/CreateToastNotifier/Setting/toast.create/Show. Rejestracja HKCU obejmuje jawny AUMID, a zgodny skrót jest ponownie używany. Aktywacja ma identyfikator i przypisanie do właściwego workspace. Powtórzenie trzech wcześniejszych błędów nie jest wymagane. Widoczny toast i kliknięcie nowego buildu PENDING_MANUAL_VALIDATION.

- FIX-07/17 po r4 · F3 natychmiast odwraca bieżący klucz, Ctrl+F3 i F6 wybierają kolumnę. Tabela zachowuje modyfikatory z naciśnięcia i zużywa odpowiadający mu syntetyczny klik po zatwierdzeniu zakresu. Testy kolejności ID, nagłówka i sekwencji press/release/click dołączone do najbliższego CI. Natywny odbiór obu gestów pozostaje otwarty.

- FIX-05–09/12–17 · zapisano dowody r4 dla b37a16c i wyników CI 111/111. Następna grupa obejmuje F3, mysz z modyfikatorami, powiadomienia z rozpoznaniem fazy oraz integrację kolektora Defender/DCAT. Aktywne okno A pozostaje na dotychczasowych binariach.

- DCAT · odseparowano selektor dokładnej rewizji od IncludePotentiallySupersededUpdates w CLI i TUI, zachowując dotychczasowe wartości domyślne. Dodano test planu i porównanie ośmiu komórek WUA z surową migawką oraz projekcją. Diagnostyka właściciela po A/B/A2 pozostaje PENDING_MANUAL_VALIDATION. Nadal brak dowodu utraty cache.

- FIX-01–17 · zmiana zakresu wspólnego dla CLI/TUI: natywne wersjonowane JSON ustawień, tłumaczeń, reguł KB i Tools/hooków; usunięte aktywne importery starego cache/INI i ich dedykowane testy. Historyczny PASS 10-legacy pozostaje w r7/r3; aktualny następca 10-native-settings ma osobne kryterium. Dodane testy formatu. Bezokienkowy launcher i notyfikacje są na 72fbae4.

- FIX-12/13 · harmonogram uruchamia osobny apphost Windows GUI pod tym samym tokenem. Powiadomienia ToastGeneric z AUMID i aktywacją do historii workspace zapisują attempted/submitted/failed/skipped obok wyniku skanu. Dodano test decyzji o wysłaniu. Naturalny trigger, widoczna notyfikacja i aktywacja w WT/conhost pozostają PENDING_MANUAL_VALIDATION. FIX-16/17 są na e3a5a9a.

- FIX-16/17 · F7/F6 eksportuje pełny przefiltrowany widok lub zaznaczone rekordy jako TSV/JSON. Nagłówki grup są poza eksportem i zakresem. Shift+klik/strzałki używa kotwicy ID; Ctrl+Shift+klik dodaje zakres. Dodano regresje kolejności, pól wieloliniowych i filtrowania. Retest interakcji WT/conhost pozostaje PENDING_MANUAL_VALIDATION. FIX-06–09 opublikowano w bb59494.

- FIX-06–09 · osobne wiersze grupujące w tabelach, sortowanie F3/nagłówkiem, kolumny History i zachowane oba kody WUA. DISM reserved-storage korzysta z dziennika polityk, planu, kontroli konfliktów i rollbacku. Testy layoutu i modelu DISM dodane do wspólnego CI. Próby Windows widoków i DISM są PENDING_MANUAL_VALIDATION. Rozszerzenia FIX-05/15 zapisano w 26ee44e.

- FIX-05/15 · dodano tytuł wybranej rewizji od pierwszego Resolving oraz jawne atrybuty grup Administrators/Power Users. Uprawnienia nadal pochodzą z IsInRole aktywnego tokenu; deny-only służy klasyfikacji. Dodano regresje dla tytułu, Limited/Full Power Users i nieznanej grupy. Natywnie pozostają tylko odczyt ról i tytułu nowych binariów. Stan właściciela r3 opublikowano w f76ed7a.

- Przyjęto r3. Kolejne grupy: tytuł Resolving i rozpoznanie Power Users, FIX-06–09/12/13/16/17, konfiguracja JSON, połączenie walidatora Defender z CI oraz kontrolowane porównanie zapytań DCAT. Nowe pomiary wymagające Windows zbiera właściciel.

- FIX-01/14 · predykaty dowodów Defendera i regresje dla AV/AS, jawny CreateProcessW z pełną ścieżką EXE, kod Win32 i HRESULT, host diagnostyczny porównujący identyczny whoami.exe. Do wykonania CI i próba właściciela na dwu długościach ścieżek. FIX-04/05/10/11/15 i capture R1 są na 859dcc9.

- FIX-04/05/10/11/15 i R1 · licznik postępu całej selekcji, faza i stan natywnego joba, klasyfikacja DO, ograniczenie CopyFromCache do właściwego SID/tokena i pomiar miejsca przed eksportem. Regresja obu historycznych zasobów R1 korzysta ze wspólnej projekcji apps urls. Testy dodane do zbiorczego CI, Windows PENDING_MANUAL_VALIDATION. Poprzedni checkpoint FIX-02/03: 5136764.

- FIX-02/03 · rejestracja według typu i dokładnej wersji Bundle/Main, jednokrotne dekodowanie segmentów ZIP i wykrywanie kolizji BlockMap. Dodano przypadki jednostkowe. Wynik wspólnego CI i ponowne Deploy/Resolution właściciela są jeszcze otwarte. Dowody poprzedniego buildu: 28f1009.

- Dowody właściciela i wejście testu `13-r1-resource-metadata` zapisane. Pozostałe zadania obejmują FIX-01–15, natywne ustawienia, testy i certyfikację nowego pakietu. Brak pomiarów Windows dla nowego kodu.


## Wcześniejsze checkpointy

**Stage 08 częściowo odebrany na głównym LTSC/ReFS 26300.10075.** [Częściowy odbiór Stage 08](validation/stage-08/owner-26300.10075/README.md). Focus07 zakończony w zakresie obserwacji. Checkpoint odbioru Stage 08 to [b8315a7](https://github.com/iGom/wumgr/commit/b8315a7162f1f41e3078a147cd8d4fc286111fc3).

**Stage 09 częściowo odebrany na gałęzi `feature/stage-09`.** Dostępne pomiary właściciela obejmują polityki oraz poprawki Stage 08. [Procedura właściciela, A/B/A′ i poprawki Stage 08](build/stage-09/MANUAL.md).

**Stage 06 · poprawka po walidacji na 26300.10075, systemowy ReFS. Właściciel potwierdził 13/15 prób i 4/4 TUI dla pierwotnych binariów. Właściciel odebrał trzy poprawione mechanizmy (3/3 PASS na 26300.10075 bez elewacji).**

**Stage 05 zakończony implementacyjnie w `feature/stage-05`. Windows CI i jednostkowe 29/29 PASS, właściciel odebrał 15/15 prób CLI i 6/6 obserwacji TUI na 26300.10075 z systemowym ReFS. Backend Stage 04 odebrano po 11/11 próbach na LTSC/ReFS. Stage 03 odebrano na 26300.10075.** Punkty wejścia to [checkpoint Stage 02](https://github.com/iGom/wumgr/commit/0ca0c1e6c76aa9e45a06d95a997dee8a5fb5e004) i [decyzja architektoniczna 0eaba9e](https://github.com/iGom/wumgr/commit/0eaba9ef306af2a0a1978d279a9661704c08aa55).

| Element | Trwały punkt odniesienia |
|---|---|
| Repozytorium | [iGom/wumgr](https://github.com/iGom/wumgr) |
| Oryginalny kod do kompilacji | [2f02767cc1b7882cb2f913cc2a5ab5cfed733203](https://github.com/iGom/wumgr/commit/2f02767cc1b7882cb2f913cc2a5ab5cfed733203), drzewo `cf95ea5832f023806b2f9fb4ff9723b2d21085f8` |
| Dokumentacja Stage 01 | [Pierwotny checkpoint fe70219](https://github.com/iGom/wumgr/commit/fe702190caa68231af0517ac54c8c6143c9299f1) · [Gałąź audytu](https://github.com/iGom/wumgr/tree/audit/stage-01) · [Audyt i F01–F15](AUDIT.md) · [Architektura](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Zgodność, źródła i procedury](COMPATIBILITY.md) |
| Podstawa techniczna DCAT | R1 w [macierzy](COMPATIBILITY.md), raport `GamingServices-DCAT-WUA-APPXBUNDLE-recovery-2026-11-28.md`, SHA-256 pliku MD `ad337b5e3030243a1729c378b56f6ccd99b51b102ad42ae75b5741363385da02` |

## Co wykonano w Stage 01

- Porównano HEAD forka i upstream, odczytano rekurencyjne drzewo i sprawdzono tożsamość wszystkich 64 plików. Ustalono różnicę między commitem źródłowym, tagiem `v1.1` i numerem assembly.
- Prześledzono ścieżki GUI → WUA, ręcznego download/install, polityk i usług, konfigurację, narzędzia, historię oraz przełączniki. W [audycie](AUDIT.md) zapisano inwentarz funkcji i konkretne miejsca wymagające regresji.
- Siedem raportów Windows powiązano z zakresem ich pomiarów. Zweryfikowano kontrakty Microsoft dla zakresów, wyboru usługi, wyszukiwania, eksportu, ukrywania i CSP. Wyodrębniono hipotezy i przypadki bez dowodu.
- Zaprojektowano `WuMgr.Core`, `WuMgr.Cli`, `WuMgr.Tui` i `WuMgr.Tests`, tożsamość ofert, per-user DCAT, osobne pobranie/eksport/instalację oraz odwracalne zmiany polityk. Rozpisano kryteria odbioru Stage 02–11.
- Kontrola dokumentacji objęła parsowanie pięciu plików jako GitHub Flavored Markdown, zgodność odsyłaczy w repozytorium i zakresów linii przypiętego kodu, obecność dziewięciu sekcji TUI, jedenastu etapów i trzynastu procedur Windows. Identyfikatory oraz skróty referencyjnego pakietu porównano z tekstem R1.

**Wyniki uruchomieniowe audytu.** W Stage 01 wykonano analizę źródeł i kontrole dokumentacji. Build klasyczny, testy .NET, WUA/AppX na Windows, GitHub Actions, próby polityk i instalacje mają status `not run`. Jedynym źródłem wyników eksperymentalnych DCAT i ReFS na tym etapie są wcześniejsze raporty.

## Decyzja po Stage 01

- **Cel.** .NET 11 STS, C# 15, Windows SDK `10.0.28000.0`, TFM `net11.0-windows10.0.28000.0`, `SupportedOSPlatformVersion=10.0.26100.0`. Wydanie wyłącznie `win-x64` dla Windows 11 od 24H2, w tym LTSC 2024. Terminal.Gui dla TUI i Spectre.Console dla CLI. [Założenia platformy](ARCHITECTURE.md#platforma-docelowa)
- **Wykonana próba.** Właściciel projektu potwierdził kompilację minimalnego projektu na .NET SDK `11.0.100`. Domyślnie wystąpił `NETSDK1140`. Łączne ustawienie `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true` dało build bez błędów. Ten wynik dotyczy przykładu z podanym TFM.
- **Kryteria z wejścia do Stage 03.** Wprowadzić udokumentowane właściwości MSBuild i `global.json` (`11.0.100`, `latestPatch`, `allowPrerelease=false`). Zweryfikować targeting pack na czystym restore, zależności terminalowe i COM Interop na .NET 11, działanie CA1416 oraz uruchomienie na głównym kliencie x64 ze wspólnej gałęzi serwisowej. Wyniki właściwego rozwiązania są w checkpoincie Stage 03 poniżej. [Konfiguracja](ARCHITECTURE.md#konfiguracja-stage-03) · [Procedura Windows](COMPATIBILITY.md#weryfikacja-stage-03)

## Checkpoint Stage 02

Oryginalne `wumgr.sln` skompilowało się w Debug i Release na Windows Server 2022 Datacenter x64. Dla obu konfiguracji pełny MSBuild zgłosił siedem ostrzeżeń `MSB3305` podczas importu COM i zero błędów. EXE Release wyświetlił pomoc i zakończył ją kodem 0. Podstawowy skan oryginalnego WuMgr przeszedł przez usługę Windows Update. Liczbę ofert, pełne SHA-256, wersje narzędzi i wyniki B0–B6 zapisano przy artefaktach. [Raport Stage 02](baseline/stage-02/README.md) · [Wyniki pomiaru](baseline/stage-02/results.json) · [Oba EXE i logi](baseline/stage-02/classic-baseline.zip)

## Checkpoint Stage 03

Kod pochodzi z [85d1511](https://github.com/iGom/wumgr/commit/85d15115427b7c23ee0348e6a72453c93beae6f6). Gałąź `modernize/stage-03` zawiera również zapis wyników. Drzewo katalogu `baseline` jest identyczne z `0ca0c1e`. Klasyczny build i siedem ostrzeżeń MSB3305 pozostają dostępne w artefaktach Stage 02.

| Czynność | Wynik |
|---|---|
| Czysty restore na Windows | SDK `11.0.100`, locked mode, osobny pusty cache NuGet. W obu projektach referencja kompilatora pochodzi z `Microsoft.Windows.SDK.NET.Ref/10.0.28000.87`. Efektywne minimum `10.0.26100.0`, C# 15, x64. |
| Właściwa aplikacja i diagnostyka | Debug i Release mają po 0 błędów. Wszystkie 222 ostrzeżenia w każdej konfiguracji dotyczą projektu aplikacji. 219 dotyczy analizy nullowalności, dwa to CA2200 w TokenManipulator, jedno to SYSLIB0014 w historycznym downloaderze. Liczby dotyczą jednej konfiguracji. |
| CA1416 | Niezabezpieczone wywołanie metody oznaczonej jako dostępna od 28000 dało 1 błąd CA1416. Po usunięciu kontrolnego wywołania projekt diagnostyczny zbudował się z 0 błędów i 0 ostrzeżeń. |
| COM i zależności | Normalny build korzysta z przypiętych referencji x64, a kompilator osadza użyte typy. Odczyt metadanych opublikowanych DLL wykazał 75 typów WUA/Task Scheduler w aplikacji i 18 w diagnostyce. Osobny import TlbImp zgłosił siedem TI3015 dla akcesorów ParentHwnd i GetRunTimes. Terminal.Gui 2.6.0 oraz Spectre.Console 0.57.2 są w lockfile diagnostyki. Wybrany natywny plik Onigwrap to `libonigwrap.dll` dla win-x64. |
| Publikacja | Jeden zestaw self-contained dla właściciela. Sprawdzono CRC archiwum, SHA-256 względem manifestu, nagłówki PE/AMD64 oraz brak odwołań assembly do zewnętrznych wrapperów. Właściciel potwierdził działanie opublikowanych binariów na głównym kliencie 26300.10075. |

[Wyniki i sumy](validation/stage-03/results.json) · [Pełne tekstowe logi w repozytorium](validation/stage-03/build-logs.zip) · [Build i binlogi w Actions](https://github.com/iGom/wumgr/actions/runs/46309042305) · [Zestaw dla właściciela](https://github.com/iGom/wumgr/actions/runs/46309042305/artifacts/15329390852) · [Instrukcja i oczekiwane wyniki](build/stage-03/MANUAL.md)

Wersja przejściowa zachowuje formularz i Dispatcher. Zastąpiono wycofane API menu, grup ListView i ACL odpowiednikami .NET, przeniesiono ustawienie DPI oraz wskazano `wumgr.exe` przy rejestracji autostartu i zadań. Stage 04 następnie wydzielił Core, a Stage 05 zastąpił formularz. Projekt `WuMgr.Tests` dostarcza wykonywalną diagnostykę do użytku właściciela.

**Odtworzenie kompilacji.** W czystym checkout z Git, stabilnym SDK .NET 11 x64 z pasma 11.0.1xx oraz PowerShell 7 na Windows uruchomić z katalogu rozwiązania:

```powershell
pwsh -File .\build\stage-03\Build.ps1
```

Wynik trafia do `artifacts/stage-03/`. Skrypt zapisuje ZIP, SHA-256 i logi, w tym binlogi obu konfiguracji. Domyślny build działa z wersjonowanymi definicjami COM. Opcjonalna regeneracja korzysta z x64 TlbImp z .NET Framework SDK oraz z opisanych bibliotek typów Windows. Generator zapisuje wersje i hashe rzeczywistych wejść i wyjść. [Generator](build/interop/Import-TypeLibraries.ps1) · [Pochodzenie wrapperów](interop/provenance.json)

## Walidacja właściciela na 26300.10075

**Stage 03 zakończony — PASS na systemowym ReFS.** Główna konfiguracja projektu to zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, build `26300.10075`, systemowy wolumin `C:` na ReFS, bez `Microsoft.WindowsStore` i `Microsoft.StorePurchaseApp`. Binaria z `85d1511` działały z runtime .NET 11.0.0. Diagnostykę uruchomiono z podniesionym tokenem w MTA. Cztery SHA-256 zgadzają się z binariami, manifestem i checkpointem `852c1d2`. Wszystkie 20 kroków ma zgodne pary w dzienniku JSONL. Pomoc i diagnostyka zwróciły kod 0. Właściciel uruchomił także właściwy formularz i sprawdził listy. Dwa skany aplikacji wypisały po 20 tytułów i po 0 oczekujących. Log CAB kończy się po rozpoczęciu skanu. Historyczny log nie obejmuje końcowego wyniku skanu CAB ani obsługi menu. Dalsza regresja dotyczy odpowiedników w terminalu i końcowego skanu CAB. [Pomiar](validation/stage-03/owner-26300.10075/probe.json) · [Log aplikacji z rozmowy, z anonimową ścieżką profilu](validation/stage-03/owner-26300.10075/application.txt)

## Stage 04 · Backend Refactoring

Gałąź `refactor/stage-04` wychodzi z [zapisu pomiarów fe1d123](https://github.com/iGom/wumgr/commit/fe1d123bcbf00169693a9be5ce337b5366053205). Dokumentuje on logi właściciela dla [checkpointu 852c1d2](https://github.com/iGom/wumgr/commit/852c1d23e38e20997a72e967101e666fa35c23a5). Odbiór na głównym ReFS i wspólnej gałęzi serwisowej zapisano w [checkpoincie fade2d3](https://github.com/iGom/wumgr/commit/fade2d3060098e34881b9ce0359db5b4c88f1db3). Zachowano konfigurację platformową 0eaba9e oraz oryginalny baseline i surowe logi właściciela.

- `UpdateManager` obsługuje źródła, skany, historię i operacje na pełnej tożsamości oferty. Zwrot zawiera wynik całej operacji i poszczególnych rewizji, HRESULT, kod instalatora oraz stan restartu. Formularz deleguje operacje do tego API. Historyczne narzędzia, harmonogram i zasobnik są jeszcze w aplikacji przejściowej.
- Stary plik cache pozostaje czytelny i zachowuje bajty. Nowy cache JSON rozróżnia oferty według źródła, ID, rewizji, zakresu i SID czytającego. Historia ma osobne rekordy. Działanie na ofercie wymaga świeżego skanu.
- Tylko jawne polecenie instalacji w formularzu łączy pobranie i instalację. Błąd pobrania, niepełna partia lub anulowanie kończy ten ciąg. Wyniki procesów zewnętrznych i wymagany restart trafiają do logu. Stan po instalatorze zewnętrznym wymaga odświeżenia skanu.
- Dozwolony zestaw jednostkowy to wyłącznie `WuMgr.UnitTests`. `WuMgr.Tests` jest binarium diagnostycznym właściciela. Nowe wejście `--stage04` używa tego samego backendu co formularz. [Archiwalna instrukcja Stage 04](build/stage-04/MANUAL.md) · [Zasady wykonawców](AGENTS.md)

### Wyniki kompilacji i przekazanie pakietu

| Sprawdzenie | Wynik |
|---|---|
| Źródła binariów | [6944aa7](https://github.com/iGom/wumgr/commit/6944aa73372c6d37010cbb3ff3cc81a9000d4cf7), SDK 11.0.100, Windows x64, Release, locked restore. |
| Kompilacja | 0 błędów. 72 ostrzeżenia w przejściowym projekcie `wumgr` (70 dotyczących nullowalności, 2 CA2200). CA1416 jako błąd od 26100.0, zero zgłoszeń CA1416. |
| Jednostkowe | 13/13 lokalnie i 13/13 w CI. W obu przebiegach wykonano tylko jawny zestaw `WuMgr.UnitTests`. |
| Publikacja | Self-contained `win-x64`. ZIP ma 112615866 bajtów i 519 plików. SHA-256 `f8d7393f5324d80e3f9a6fb3bc0ec368d5cd408c129735818bf671450a5fc10d`. Zweryfikowano CRC, 8 wpisów manifestu i zgodność obu kopii Core. Analiza tabel PE wykazała AMD64, 59 osadzonych typów WUA w Core i zależność formularza oraz diagnostyki od Core. |
| Windows po refaktoryzacji | **PASS 11/11** na 26300.10075, 8/8 hashy. Właściciel uruchomił aplikację i potwierdził sprawdzone zachowanie. [Dowody](validation/stage-04/results.json) · [Analiza odrębnego cache](validation/stage-04/owner-26300.10075/inventory-summary.json) |

[Wyniki i metadane PE](validation/stage-04/results.json) · [Logi kompilacji i jednostek](validation/stage-04/build-logs.zip) · [Przebieg CI](https://github.com/iGom/wumgr/actions/runs/46314149954) · [Binaria i SHA-256](https://github.com/iGom/wumgr/actions/runs/46314149954/artifacts/15331340780) · [Instrukcja właściciela](build/stage-04/MANUAL.md)

## Stage 05 · CLI and TUI

Punktem wejścia jest [odbiór backendu b3ec6f5](https://github.com/iGom/wumgr/commit/b3ec6f572bc16637a5191c48e3e479d2cf233d6b). Przeniesiono produkcyjny punkt wejścia na konsolowy `wumgr.exe`. CLI i TUI korzystają bezpośrednio z `WuMgr.Core`. Wycofany formularz jest dostępny w historii. Polecenia, przykłady, kody procesu, obsługa potoków, katalogów danych i skrótów są zebrane w [CLI.md](build/stage-05/CLI.md).

| Weryfikacja Stage 05 | Wynik |
|---|---|
| Źródła i CI | [7d28c96](https://github.com/iGom/wumgr/commit/7d28c966d9b5e8a95e2b6444146ea31afebfa18a), [Windows CI 46323609580](https://github.com/iGom/wumgr/actions/runs/46323609580), SDK 11.0.100 i `win-x64`. |
| Build i testy | Locked restore, Release i publish self-contained przeszły. 0 ostrzeżeń, 0 błędów, CA1416 jako błąd od 26100.0. Lokalne i CI 29/29 dozwolonych testów jednostkowych, w tym 16 nowych przypadków terminalowych. |
| Pakiet | [WuMgr-Stage05-win-x64.zip i SHA256SUMS.txt](https://github.com/iGom/wumgr/actions/runs/46323609580/artifacts/15334982905), 50445647 bajtów, 239 wpisów. SHA-256 ZIP `74823939d3b734ba82fb1bc739485866d3d2cf5ac300a13112e9155a466e1e97`. CRC i 12/12 hashy manifestu zgodne. |
| Graf produktu | Odczyt tabel PE potwierdził host konsolowy AMD64, CLI → TUI i Core, TUI → Core. WUA i Task Scheduler osadzone w Core. Pakiet zawiera .NETCore.App 11.0.0, Terminal.Gui 2.6.0, Spectre.Console 0.57.2. |
| Dowody | [Wyniki, metadane PE i manifest](validation/stage-05/results.json) · [Oryginalne logi CI i manifest](validation/stage-05/build-logs.zip). |

Właściciel odebrał Stage 05 w zakresie wykonanych prób. Dla źródeł `7d28c96` i checkpointu `19c6a9e` pasuje 12/12 hashy. Na głównym kliencie, zwykłym tokenie i systemowym ReFS uzyskano 15/15 PASS dla CLI oraz 6/6 PASS dla TUI. Obserwacja odświeżenia potwierdza zakończony skan, postęp i log. Przerwanie skanu oraz mutacje pozostają oddzielnymi przypadkami. [Raport](validation/stage-05/owner-26300.10075/summary.json) · [Oryginalny arkusz TUI](validation/stage-05/owner-26300.10075/tui.csv)

Ostatnia poprawka obejmuje ciche instalacje w automatyzacji, odseparowanie odziedziczonych strumieni procesów i jednoznaczność wersji urządzeń. Punktem wejścia do Stage 06 jest odbiór Stage 05. Jego podstawą pozostaje istniejący raport R1 z tożsamością, grafem i hashami pakietów. W tym checkpoincie zapisano interfejs dostępności Applications.


## Stage 06 · Native DCAT and AppX/MSIX

Gałąź `feature/stage-06` wywodzi się z [checkpointu 19c6a9e](https://github.com/iGom/wumgr/commit/19c6a9ed7f20a4f92e468a1c819f8343d50f697c) przez [odbiór 03e7abe](https://github.com/iGom/wumgr/commit/03e7abe19037498765628d8fb29a2d00d76f8784). Na tym kliencie właściciel wykazał 15/15 CLI i 6/6 TUI dla binariów Stage 05. Oryginalny wypełniony [tui.csv](validation/stage-05/owner-26300.10075/tui.csv) pozostaje częścią dowodów.

Stage 06 dodaje odczyt bieżących rejestracji, natywny DCAT online i z lokalnych metadanych, rekurencyjny graf z rozróżnieniem rewizji, typów, zależności i znanych identyfikatorów. CLI i TUI korzystają z jednego backendu. [Architektura](ARCHITECTURE.md#implementacja-stage-06) · [Polecenia](build/stage-06/CLI.md)

Pierwszy [pakiet diagnostyczny](build/stage-06/MANUAL.md) wykonano. Wyniki i otwarte przypadki opisano poniżej. Stage 07 obejmie konteksty maszynowe, użytkowników i provisioning. Stage 08 obejmie transfer, odnowienie, eksport i instalację pakietów.

| Dowód Stage 06 | Wynik |
|---|---|
| Źródła i kompilacja | [Commit 2f342db](https://github.com/iGom/wumgr/commit/2f342db6e13724f108094ad543cc1055f8c4dcba) · [Windows CI 46379133337](https://github.com/iGom/wumgr/actions/runs/46379133337). SDK 11.0.100, Release x64, locked restore, CA1416 jako błąd od 26100.0. 0 ostrzeżeń, 0 błędów. |
| Zestaw jednostkowy | 41/41 lokalnie i 41/41 w CI, w tym 12 nowych przypadków. Zestaw sprawdza model R1, planowanie, tożsamość, współdzielone węzły, rewizje, cykl, anulowanie, migawki i kontrakt odpowiedzi. [Wyniki](validation/stage-06/results.json) · [Logi CI](validation/stage-06/build-logs.zip) |
| Publikacja | Self-contained, win-x64, .NETCore.App 11.0.0. 50500013 bajtów, 239 plików, CRC i 14/14 sum zgodne. SHA-256 ZIP `7ed5f348a93223c8fda7ebaf2ee42fef33f7e6ffdd63465b58adba923aabecab`. [Binaria](https://github.com/iGom/wumgr/actions/runs/46379133337/artifacts/15357223785) · [SHA256SUMS.txt](validation/stage-06/SHA256SUMS.txt) |
| Analiza statyczna | Host konsolowy AMD64, CLI i TUI odwołują się do Core. Metadane Core zawierają Microsoft.Windows.SDK.NET, osadzone interfejsy WUA i odwołania do enumeracji pakietów, zależności, zakresu, wyboru usługi i przejścia BundledUpdates. |

Checkpoint dokumentuje źródła, opublikowany artefakt i stan dowodów na końcu Stage 06. Logi z pierwotnego pakietu stały się podstawą poprawki.


### Poprawka po pomiarze właściciela

Punkt wejścia [a44b5aa](https://github.com/iGom/wumgr/commit/a44b5aaafa3c21b6335ee45fd434df5b7fe73aad), pomiar dla binariów z `2f342db`, zapisany w [185b43b](https://github.com/iGom/wumgr/commit/185b43b4fc06d48f638e09c15f84e7cddaca9b86). Zgodne 14/14 sum manifestu. Właściciel uzyskał 13 PASS, jeden FAIL w klasyfikacji frameworków, jedną otwartą obserwację zasobów i 4/4 PASS TUI. Dwa niezależne odczyty pakietów dały identyczne 107 pełnych nazw. [Wyniki pomiaru](validation/stage-06/owner-26300.10075/summary.json) · [Arkusz TUI](validation/stage-06/owner-26300.10075/tui.csv)

Nowa projekcja wykorzystuje oryginalne tytuły i kategorie WUA oraz zarejestrowane zależności. Zachowuje surowy graf i rozdziela dopasowania od potrzebnych do nawigacji potomków. Próba 15 w dawnym skrypcie miała PASS za obecność rewizji. Nowe kryterium wymaga jednego bezpośredniego dopasowania i zachowania wszystkich dodatkowych ofert w odczycie surowym. Dokładna odpowiedź historyczna istnieje w postaci 52 płaskich wierszy. Dla regresji nawigacji powiązano ich identyfikatory z oddzielnie zapisanym grafem online. [Pochodzenie fixtures](WuMgr.UnitTests/fixtures/stage06-owner/README.md)

Pakiet poprawki grupuje trzy nowe próby: zależności R1 z rejestracji Main x64, semantykę PFN/produktu i dokładną rewizję z pełnym grafem. Właściciel uzyskał 3/3 PASS na głównym kliencie dla źródeł `86e2e2c`. Wszystkie 14 pozycji w jego raporcie odpowiada opublikowanemu manifestowi CI. [Wyniki odbioru i identyfikatory CI](validation/stage-06/correction/results.json) Obserwację pustych zasobów R1 przypisano do Stage 08. [Polecenia i oczekiwane wyniki](build/stage-06/correction/MANUAL.md)

## Stage 07 · User Context and Search Scopes

Obie powłoki korzystają ze wspólnego odczytu tokenu, jawnych zakresów i inwentarza PackageManager. Po zmianie konta w UAC zapytania użytkownika wymagają właściwej sesji. W pierwszym pakiecie każde wykonane polecenie kończyło się przed zwróceniem kontekstu. [Trzy raporty i oryginalna odpowiedź błędu](validation/stage-07/owner-26300.10075/summary.json) [Nowe mechanizmy](ARCHITECTURE.md#implementacja-stage-07) · [Pakiet i polecenia właściciela](build/stage-07/MANUAL.md)

### Pierwszy pakiet Stage 07 · historyczny

| Element | Wynik |
|---|---|
| Źródła pakietu | [4f4f00150e78cefcedb2b1a75f910665dad77269](https://github.com/iGom/wumgr/commit/4f4f00150e78cefcedb2b1a75f910665dad77269) |
| Kompilacja i analiza | SDK 11.0.100, locked restore, Release win-x64, 0 ostrzeżeń i 0 błędów na Windows. 59/59 testów jednostkowych lokalnie i w Actions, w tym 10 nowych przypadków. |
| Publikacja | Self-contained, 49 236 044 bajty. CI sprawdziło CRC i SHA-256 238 wpisów, w tym manifest i 237 plików. Statyczna kontrola objęła apphost i trzy assembly WuMgr. |
| Dystrybucja | [Pakiet właściciela](https://github.com/iGom/wumgr/actions/runs/46430600862/artifacts/15384328268) · [Przebieg Actions](https://github.com/iGom/wumgr/actions/runs/46430600862) · [Wyniki, identyfikatory i digest opakowania Actions](validation/stage-07/results.json) |
| SHA-256 wewnętrznego ZIP | `f572a660e55d99dcfa29161f3472d8b5a3f93569e84673e9ed8a4eb312646aa1` |
| Walidacja Windows | 0 PASS, 20 FAIL, 4 `PENDING_MANUAL_VALIDATION` w próbach skryptu. Osobne obserwacje TUI/UAC oczekują na wykonanie. [Pierwotna instrukcja](https://github.com/iGom/wumgr/blob/4f4f00150e78cefcedb2b1a75f910665dad77269/build/stage-07/MANUAL.md) · [Raporty CI bez binariów](validation/stage-07/ci-evidence.zip) |

### Poprawka praw uchwytu tokenu

Właściciel przekazał trzy zbiory logów dla buildu 26300.10075 z systemowym ReFS. W sesjach 2 i 3, w tym z aktywną grupą administratorów, polecenia kończyły się tym samym HRESULT `0x8013150A`. Trzy pierwotne raporty zanonimizowano z zachowaniem powiązań kont i wyników poszczególnych prób. [Historyczny zapis 2d39e27](https://github.com/iGom/wumgr/commit/2d39e27cef90b4e408aabb34fe79a8c3979187c8) · [Wyniki właściciela](validation/stage-07/owner-26300.10075/summary.json)

`SessionIdentity.Read` i sprawdzenie administratora przy operacjach korzystają z Query i Duplicate. Sam SID wymaga Query. Test przechwytuje maskę przy otwieraniu tokenu. W poprawionym skrypcie właściciela typ elewacji i jej flaga są porównywane z tokenem procesu PowerShell. [Diagnoza i audyt miejsc użycia](validation/stage-07/token-fix/README.md)

| Element | Poprawiony pakiet |
|---|---|
| Źródła binariów | [e59292217eeccc1bd221b77d3b886e4cc2502558](https://github.com/iGom/wumgr/commit/e59292217eeccc1bd221b77d3b886e4cc2502558) |
| GitHub Actions | [Run 46539215078](https://github.com/iGom/wumgr/actions/runs/46539215078) · [Zestaw właściciela](https://github.com/iGom/wumgr/actions/runs/46539215078/artifacts/15435795912) · [Mały raport CI](https://github.com/iGom/wumgr/actions/runs/46539215078/artifacts/15436285278) |
| SHA-256 wewnętrznego ZIP | `0b83c46caf6c8a4dac69f1f091d3dc697872c62f3acc67d054b85488b008647d` |
| CI | Release 0 ostrzeżeń i błędów, 61/61 jednostkowych, statyczna kontrola czterech PE, kontrola SHA-256 i CRC 238 wpisów ZIP. [Wynik i metadane](validation/stage-07/token-fix/results.json) |
| Odbiór Windows | 23 PASS, 5 FAIL, 4 oczekujące i 3/3 funkcjonalne PASS TUI. [Pomiary](validation/stage-07/token-fix/owner-26300.10075/summary.json) |

Checkpoint kończy prace nad poprawką Stage 07. Obserwacja 13-r1-resource-metadata pozostaje w planie Stage 08.

## Odbiór poprawki tokenu

[Odbiór Stage 07](validation/stage-07/token-fix/owner-26300.10075/README.md). Zachowano pierwotne 20 FAIL, dane obu pomiarów i osobny defekt renderowania. Otwarte próby trafią do wspólnego zestawu Stage 08.

## Stage 08 · Download, Export and Installation

Wejściem jest [odbiór Stage 07](https://github.com/iGom/wumgr/commit/c30f60e37428be50f5ee7acc343845d0443bbe2d). Oba interfejsy wywołują Core. Transfer WUA, odczyt zasobów, odnowienie, eksport z cache, weryfikacja lokalna, instalacja WUA oraz wdrożenie z zależnościami mają oddzielne żądania. Zestaw łączy pozostałe obserwacje Stage 07 z N2–N3, w tym 13-r1-resource-metadata. Pomiary właściciela dla wcześniejszych binariów zachowują własne identyfikatory.

Następny odbiór obejmuje faktyczny transfer, zaufanie podpisu, odczyt po instalacji, odnowienie adresu dla tej samej rewizji oraz czytelność obu hostów. [Polecenia, oczekiwane wyniki i zakres logów](build/stage-08/MANUAL.md)

### Checkpoint dystrybucji Stage 08

| Pozycja | Wynik |
|---|---|
| Źródła binariów | [`506a0492dfe051e2fdb18898f2a5437ee10497b1`](https://github.com/iGom/wumgr/commit/506a0492dfe051e2fdb18898f2a5437ee10497b1) |
| Pakiet właściciela | [WuMgr-Stage08-win-x64.zip](https://github.com/iGom/wumgr/actions/runs/46622288927/artifacts/15471814728) |
| SHA-256 wewnętrznego ZIP | `774010b957ed8d5ce123bd108faebe9de00cbf5dc9362f9e19245231cec1bc4c` |
| CI Windows x64 | [Przebieg](https://github.com/iGom/wumgr/actions/runs/46622288927) · [Mały raport](https://github.com/iGom/wumgr/actions/runs/46622288927/artifacts/15472728928) · [Zapisany wynik](validation/stage-08/results.json) |
| Odbiór właściciela | [Częściowy odbiór Stage 08](validation/stage-08/owner-26300.10075/README.md). 5/1/5 w skrypcie i 4/0/2 w obserwacjach. |

## Stage 09 · Policies and Update Management

Polityki urządzenia są dostępne z sekcji Policies oraz przez `policies get|plan|apply|history|restore`. GPO obejmuje Store, AU, harmonogram, sterowniki, WSUS, zewnętrzne endpointy i widoczność strony ustawień. SCM zgłasza uprawnienia każdej usługi. WMI Bridge udostępnia skonfigurowany stan DoNotUpdate jednej rodziny AppStore pod SYSTEM. IsHidden dotyczy SID, źródła, zakresu, ID i rewizji. Dziennik zapisuje zamiar przed operacją i pozwala odtworzyć pierwotny stan po częściowym zapisie. Zmiany obce powodują jawny konflikt. Odczyt skuteczności aktualizacji wymaga pomiarów właściciela w cyklu automatycznym.

W tym samym zestawie jest poprawiony wspólny dialog tekstowy i diagnostyka CopyFromCache z fazą, HRESULT, pierwotnym stanem cache i kontekstem. Po nadejściu logów przypisz wyniki poszczególnym próbom. Zachowaj wcześniejsze PASS i FAIL, w tym historyczną odmowę eksportu i nieudane odniesienie DISM administratora. Aktualny zakres prac kończy się na Stage 09.

### Publikacja zestawu Stage 09

| Element | Wynik |
|---|---|
| Źródła binariów | [a090cae9c8c3b8d0ac1260bfa2f67e0094d06871](https://github.com/iGom/wumgr/commit/a090cae9c8c3b8d0ac1260bfa2f67e0094d06871) |
| GitHub Actions | [Pakiet win-x64](https://github.com/iGom/wumgr/actions/runs/46645121475/artifacts/15487491924) · [Mały raport CI](https://github.com/iGom/wumgr/actions/runs/46645121475/artifacts/15487866763) · [Przebieg](https://github.com/iGom/wumgr/actions/runs/46645121475) |
| SHA-256 wewnętrznego WuMgr-Stage09-win-x64.zip | `db38a5c888bb5e3f3e09b8363fa7530091cbab9d6bd80f35569f039aac3082d1` |
| Kompilacja i jednostkowe | .NET SDK 11.0.100, Release x64, 0 ostrzeżeń, 0 błędów i 82/82 lokalnie oraz w CI. CI skontrolowało CRC i SHA-256 wszystkich 238 wpisów oraz cztery obrazy PE. [Raport](validation/stage-09/results.json) · [Testy jednostkowe](validation/stage-09/ci-unit-tests.txt) |
| Późniejsza walidacja właściciela tego pakietu | Częściowy odbiór zapisano poniżej. Skrypty polityk 12/12 PASS, skuteczność A/B/A′ otwarta, dwa eksporty FAIL. [Pomiary](validation/stage-09/owner-26300.10075/README.md) |

## Odbiór Stage 09

Na 26300.10075 z systemowym ReFS właściciel potwierdził 12/12 prób skryptowych polityk (11 przypadków), read-back DoNotUpdate, odtworzenie dokładnej rewizji, globalne GPO, odzyskanie SCM, konflikt WSUS i końcowy rollback po 0x80070020 oraz dialogi i historię TUI. Po przywróceniu CSP zarejestrowano aktualizację Gaming Services pod SYSTEM. Pełny efekt A/B/A′ pozostaje `PENDING_MANUAL_VALIDATION`. Eksport obu dostępnych liści ma FAIL, diagnostyka fazy PASS. [Pomiary i granice odbioru](validation/stage-09/owner-26300.10075/README.md)

## Checkpoint do odbioru Stage 10

Źródła binariów to [aee06dd40579a7327262364909faaf4167614559](https://github.com/iGom/wumgr/commit/aee06dd40579a7327262364909faaf4167614559). [Windows CI](https://github.com/iGom/wumgr/actions/runs/46672539078) zakończyło kompilację Release bez ostrzeżeń i błędów oraz **100/100 testów jednostkowych**. CI sprawdziło 248 wpisów ZIP i sześć PE/AMD64. SHA-256 wewnętrznego `WuMgr-Stage10-win-x64.zip` wynosi `65f5dec816ee3cc090343ee6ec6d2e50da7e85fdd7b6434164b4bcd197420edf`. [Pakiet właściciela](https://github.com/iGom/wumgr/actions/runs/46672539078/artifacts/15501901089) · [Mały artefakt CI](https://github.com/iGom/wumgr/actions/runs/46672539078/artifacts/15502180432) · [Raport](validation/stage-10/results.json)

Po otrzymaniu wyników uzupełnić [42 scenariusze](validation/stage-10/owner-matrix.csv) na podstawie `manual.json`, stdout/stderr i obserwacji właściciela. W pierwszej kolejności porównać dziennik po utracie procesu i celowane wyniki dla konkretnej rewizji DCAT. Bieżący stan integracji Windows to `PENDING_MANUAL_VALIDATION`.
