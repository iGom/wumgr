# WuMgr — Stage 10: Enterprise N, wyniki walidacji i handoff dla Astry

**Checkpoint:** 06.12.2026 UTC (delta względem r5 z 03.12 i raportu FIX-13 z 04.12).
**Repo:** `iGom/wumgr`, `feature/stage-10`.
**Status:** Stage 10 OPEN; Stage 11 NIEZATWIERDZONY.
**Decyzja właściciela:** wstrzymać `10-effect` A/B/A2 do czasu przekazania raportu i dalszej decyzji. Nie rozpoczynać okna A ani zmieniać polityk w ramach tego checkpointu.

## 1. Punkt wznowienia

- Testowany kit: [`765b12627f32befde48b86c52ee84c16b08a28c8`](https://github.com/iGom/wumgr/commit/765b12627f32befde48b86c52ee84c16b08a28c8). Build potwierdzony w `manual.json` archiwów natywnych.
- Ostatni zweryfikowany HEAD `feature/stage-10`: [`439413d9230e036855b91465d9c3304421198663`](https://github.com/iGom/wumgr/commit/439413d9230e036855b91465d9c3304421198663), checkpoint FIX-01/07 `[skip ci]`. Ostatni udany workflow na tej gałęzi: [47159664899](https://github.com/iGom/wumgr/actions/runs/47159664899), source `765b126`. Stan odczytany przed sporządzeniem raportu; przy wznowieniu sprawdzić ponownie.
- Referencja instrukcji odbioru: [`build/stage-10/RETEST.md`](https://github.com/iGom/wumgr/blob/439413d9230e036855b91465d9c3304421198663/build/stage-10/RETEST.md).
- Druga platforma pełnej walidacji: Windows 11 Enterprise N 26H2 x64, NTFS, z Microsoft Store, niezależna od Windows 11 IoT Enterprise LTSC 2024 x64 / ReFS. Obie obecnie na buildzie 26300.10075.
- Priorytet implementacji: FIX-18 (nowy błąd projekcji klasycznej WUA), rozszerzenie FIX-10 (cykl życia asynchronicznych zadań), poprawka predykatu historii FIX-01, FIX-13 wg osobnego raportu, FIX-07/FIX-17. Kolejność grup jest propozycją autora handoffu, nie decyzją o zmianie zakresu produktu.
- Historyczna macierz 42: 38 PASS / 2 FAIL / 2 PENDING pozostaje zapisem pierwotnego odbioru; nowe wyniki poniżej są deltą, a nie nadpisaniem historycznych FAIL.

### Aktualny stan

| Obszar | Status | Następny krok |
|---|---|---|
| FIX-18 / WUA projection | ROOT CAUSE IDENTIFIED; OPEN | Implementacja i regresje; brak błędu w obecnym zestawie ofert nie zalicza poprawki |
| FIX-10 / 10-network | FAIL | Timeout 900 s; natywne zadanie trwało 54 min 18 s; wdrożyć kontrolowane anulowanie i retest |
| FIX-01 WUA | Instalacja PASS; walidator FAIL | Predykat historii z `service=null`, regresja na zachowanym materiale |
| FIX-01 EXE | PENDING | Kolejna definicja nowsza od obu AV/AS; skan WuMgr już działa |
| FIX-07 | FAIL / częściowe działanie | Canary: F3/Ctrl+F3 na granicy driver/TUI |
| FIX-13 / 10-notice | ROOT CAUSE CONFIRMED; implementacja i odbiór PENDING | Pierwsze użycie WPN, warm, Disabled*, scheduler |
| FIX-17 | PARTIAL / host | Shift+klik, Ctrl+Shift+klik w Canary; bez zmiany semantyki na własną rękę |
| 10-uninstall | PENDING | Brak pozycji z `IUpdate.IsUninstallable=True`; GUI/CBS to inna ścieżka |
| 10-effect A/B/A2 | PENDING / OWNER HOLD | Nie zaczynać bez dalszej decyzji właściciela |
| FIX-09 Reserved Storage | PASS / CLOSED | Nie powtarzać |
| DCAT CatalogCompare | PASS 8/8 / CLOSED | Nie powtarzać |
| Rollback poprzedniego 10-effect (LTSC) | PASS / CLOSED | Nie przenosić starego eksperymentu na Enterprise N |

## 2. Enterprise N — baseline i zmiana stosu aktualizacji

System zainstalowany 04.12 z Windows 11 Business 26H2 (ISO opisane przez właściciela jako oficjalne). Baseline 05.12 przed Internetem, po pierwszym połączeniu i po restarcie. Trzy ZIP-y po 23 wpisy, CRC bez błędów. Potwierdzone bezpośrednim odczytem manifestów, `windows.json`, polityk i stanu Defendera.

| Parametr | Przed / 05.12 | Po aktualizacji 06.12 |
|---|---|---|
| EditionID / Caption | EnterpriseN / Microsoft Windows 11 Enterprise N | EnterpriseN |
| Build | 26300.9974 | 26300.10075 |
| UUS | 1511.2611.5012.0 | 1512.2611.3032.0 |
| Systemowy FS | NTFS | NTFS |
| PS | 7.7.0 | 7.7.0 |
| Platforma Defender | 4.18.25080.5 | 4.18.26100.4 |
| Engine | 1.1.25080.5 | 1.1.26110.6 |
| AV/AS | 1.437.1.0 | 1.463.635.0 |

`ProductName` w rejestrze ma legacy wartość Windows 10 Enterprise N, ale CIM Caption, EditionID i build potwierdzają Windows 11. Początkowo użytkownik ustawił pauzę WU w GUI i połączenie Wi-Fi taryfowe; następnie wznowił WU i wyłączył metered connection. Po pierwszym połączeniu WU pobierał część sterowników, wystąpił reset Wi-Fi (obserwacja właściciela). Nie jest to izolowany eksperyment A/B wpływu sieci lub UUS.

Odczyty polityk we wszystkich trzech snapshotach: `NoAutoUpdate=0`, `AUOptions=2`, `AllowAutoWindowsUpdateDownloadOverMeteredNetwork=0`, Store `AutoDownload=2`, `DODownloadMode=99`. Nie nazywać tego bezwzględną blokadą WUA. Brak klucza polityk powiadomień (`reg query` exit 1), a nie awaria całego baseline. Dalsze zmiany w GUI są zgłoszeniem właściciela; nie wykonano kompletnego nowego snapshotu polityk 06.12.

KB5137006 (.NET Framework Preview) i KB5132057 (Preview CU) zainstalowane przez `MoUpdateOrchestrator`. Po restarcie nowy build. Własna aktualizacja Defendera opisana w §6.

## 3. FIX-18 — odporność projekcji metadanych klasycznej WUA

### Reprodukcja (26300.9974)

WuMgr `updates search` z domyślnym źródłem zwrócił `exitCode=1`, `operation_failed`, `items=[]`, `hResult=-2147024809` = `0x80070057`, komunikat `Value does not fall within the expected range.`. Również jawne Windows Update nie dawało oczekiwanych ofert w narzędziu.

Niezależny WUA COM, Online=true, IncludePotentiallySupersededUpdates=false: sześć skanów (ServerSelection 0, 2, 3; przy 3 jawny ServiceID Windows Update `9482f4b4-e343-43b6-b170-9a65bc822c77`). Wszystkie `ResultCode=2`, bez ostrzeżeń. Standard `IsInstalled=0 and IsHidden=0`: po 40 ofert; kryterium WuMgr z installed/hidden i `DeploymentAction=*`: po 45 ofert. KB2267602 1.463.633.0 dostępna. Wyklucza to brak ofert i sam wybór dostawcy lub kryterium jako wyjaśnienie awarii.

Jedna pozycja `Surface - System - 1.0.3.0`, HardwareID `acpi\qci0704`, DriverClass `OtherHardware`, Type=2. Odczyt `IsDownloaded` przez reflection w PowerShell zwrócił `0x80070057 (E_INVALIDARG)`. Pozostałe odczytane pola (Title, IsInstalled=False, IsHidden=False, IsMandatory=False, IsUninstallable=False, IsBeta=False, AutoSelectOnWebSites=False, InstallationBehavior, DownloadContents, KBArticleIDs, Categories, Type, LastDeploymentChangeTime, MaxDownloadSize, SupportUrl, DriverClass, DriverHardwareID) prawidłowe. Nie zapisano pełnej tożsamości tej rewizji w przytoczonym wyniku; nie wymyślać GUID.

```powershell
[Runtime.InteropServices.Marshal]::GetExceptionForHR(-2147024809).GetType().FullName
# System.ArgumentException
```

Kod `WuMgr.Core/WindowsUpdate/WuaSession.cs` na `765b126`: `Project()` odczytuje `if (u.IsDownloaded) flags |= MsUpdate.UpdateAttr.Downloaded;`; filtr izolacji pozycji `catch (Exception e) when (e is COMException or FormatException)` nie obejmuje `ArgumentException`. Zbieżność dokładnego HRESULT, gettera i mapowania CLR stanowi silny dowód mechanizmu awarii. Nie przeprowadzono instrumentowanego przebiegu WuMgr ze stack trace dokładnego miejsca rzutu; potwierdzenie po patchu należy do odbioru.

### Po 26300.10075

Natywny lokalny skan 15 oczekujących sterowników: wszystkie HRESULT 0, 3 downloaded=true. Problematycznej pozycji Surface 1.0.3.0 nie było w wynikach. WuMgr online `updates search --source 'Windows Update'`: `exitCode=0`, `count=22`, `Succeeded`. AV/AS 1.463.635.0, brak nowszej oferty. Nie ustalono, czy sam getter tej samej rewizji zmienił zachowanie po UUS; nie wolno ogłosić FIX-18 PASS.

### Wymagania implementacji

1. Izolować przewidywalne błędy odczytu COM na granicy właściwości/rewizji, w tym mapowane `ArgumentException` z natywnym HRESULT. Nie maskować błędów programistycznych szerokim `catch Exception` wokół całości. Audyt innych getterów WUA i DCAT.
2. Jeżeli tożsamość i niezbędne dane są prawidłowe, pozostawić ofertę. Stan nieustalony różny od `false` (zwłaszcza Downloaded, Installed, Hidden, Uninstallable). Zachować zgodność kontraktu przez jawny stan/diagnostykę; nie wymuszać działania na nieustalonych przesłankach. Nie nadawać fałszywych flag.
3. Jeśli tożsamość nie może być ustalona, odrzucić wyłącznie wadliwy węzeł, z czytelną diagnostyką. Raportować property, revision identity jeżeli znana, oryginalny HRESULT, typ wyjątku, kontekst źródła. Nie zrzucać prywatnych SID/URL do publicznego logu.
4. Rozróżnić sukces pełny, sukces z problemami metadanych i faktyczną awarię wyszukiwania. Zachować poprawne pozycje i jawnie wykazać niekompletność, nie zwracać 0 ofert jako fikcyjnego sukcesu.

Regresje: pełny zestaw poprawnych danych; getter IsDownloaded → `ArgumentException(0x80070057)` i `COMException`; inny opcjonalny getter; krytyczna tożsamość; jedna wadliwa pośród 45; poprawność list/cache/JSON/TUI; zachowanie predykatów operacji na nieznanym stanie. Co najmniej pozostałe 44 poprawne oferty muszą pozostać. Przypadek problematycznej rewizji odtworzyć deterministycznie test double/fixture, nie wymagać cofnięcia Windows wyłącznie dla reprodukcji.

## 4. FIX-10 — DCAT, timeout, pozostawione zadanie WUA/DO

### 4.1. Selekcja kandydata

| Skan | Roots | Nodes | Edges | Liście z zasobami kwalifikujące się w selekcji |
|---|---:|---:|---:|---:|
| Początkowy 26300.9974 | 34 | 119 | 157 | 0 |
| `--superseded` | 34 | 119 | 157 | 0 |
| Po aktualizacji/restart i unmetered | 36 | 132 | 168 | 3 |

Początkowo 110 `Offered, Unknown, False`, 7 `Installed, Unknown, False`, 2 `Installed, Unknown, True`; 41 niezainstalowanych/niepobranych liści według surowego grafu nie miało zasobów i miało `daNone`. Potem 7 Content (3 Offered niezapisane, 4 Offered downloaded), 5 Bundle, 3 Install, 107 Offered Unknown, 10 Installed Unknown. Wszystkie 36 roots `daInstallation`, 96 węzłów `daNone`. Przyczyna zmiany nieizolowana: build, UUS, stan sieci i metadane zmieniały się jednocześnie.

Uwaga do skryptów selekcji: DCAT używa `Offered`, nie klasycznego WUA `Pending`. Rola Unknown nie dowodzi braku liścia. Porównywać klucz `(updateId, revision)` krawędzi, nie referencyjną równość deserializowanych obiektów `id`. Wcześniejsze polecenia z `Pending` lub porównywaniem całych obiektów mogły dawać błędną selekcję. Walidować strukturę, zasoby i aktualny stan przed transferem. W niniejszym teście poprawność konkretnego wyboru potwierdza ETL.

Wybrana oferta: `Microsoft.VCLibs.140.00.UWPDesktop_8wekyb3d8bbwe`, produkt `9NBLGGH4RV3K`, ServiceID DCAT `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, UpdateID `19b241ea-10fc-4bd8-9480-b2720e682883`, revision 1, `CurrentUserOnly`, rzeczywisty SID użytkownika (w archiwum). Dwa zasoby `kind=Unknown`, `installed=false`, `cached=false`, `issues=[]`, odczyt URLs exit 0; signed resource `2a0007f4-9769-4709-9244-a28f54f70828`, expiry 13:14:49 UTC; drugi zasób bez expiry. Dry-run exit 0, `transfersPayloads=true`, `nativeStagingPossible=true`, `installs=false`, `forcesDownload=false`, `requiresAdministrator=false`. Wygasły URL jest obserwacją, nie dowiedzioną przyczyną timeoutu.

### 4.2. Wynik walidatora

`results-stage10-Failure-20261206-143558-868-131438.zip`: CRC 8/8; `manual.json` source 765b126, EnterpriseN, build 26300.10075, NTFS, FilteredAdministrator, PowerShell 7.7.0, `ConsoleHost`. Faza Failure/network z odłączoną siecią, zwykłe `apps download ... --yes` (bez force/no-network). Context exit 0. `provider-failure.exit.json`: exit -1; stdout pusty; stderr postęp 0% (396 wystąpień ciągu `0%`, 397 linii). Historyczny komunikat walidatora `provider-failure process exit or JSON envelope mismatch`. Limit procesu 900 s. Brak JSON końcowego i niezależnego odczytu settings po tej awarii w ZIP-ie. Odbiór FAIL, nie zaliczać `network_error` ani aggregate HRESULT.

### 4.3. Natywne ETL — ścieżka rzeczywista

Źródło `WuMgr-FIX10-ETL.txt`, wyciąg z `WindowsUpdate-Defender.log` (Select-String po UpdateID/ClientId z kontekstem). Korelacja: `CallerId=WuMgr.DCAT`, call ID `97C13F56-A4E2-445A-952B-696904990EE1`, DO job `3801C69B-A2F0-4931-8408-2972C55859A9`, wskazany UpdateID. Nie mieszać wcześniejszego transferu z 13:03–13:07 dla tego samego ID z próbą FIX-10.

| UTC | Zdarzenie | Oryginalne linie WindowsUpdate.log |
|---|---|---|
| 14:32:57–14:33:09 | Online search 36 ofert, sukces | 36033–36432 |
| 14:35:12–14:35:20 | Local search, 36 ofert, prawidłowa rewizja | 36709–36912 |
| 14:36:07.263 | Federated Download | 37466 |
| 14:36:07.269 | PDC No-Progress-Timeout=4294967295 | 37482 |
| 14:36:07.421 | AppX staging, StreamingDataSource, StagePackageToVolumeAndOptionalPackagesAsync | 37523–37532 |
| 14:36:07.718 | Utworzono DO job, plik .appx | 37544–37549 |
| 14:36:07.746 | 0x80D03805 transient, sieć odłączona, suspend | 37577–37582 |
| 14:36:17.761 | Ponowienie, nadal brak sieci | 37623 |
| ok. 14:51:10 | 0x800706BA przy callbacku do klienta; zadanie nadal działa | 424xx |
| 15:30:25.203 | WUA zarejestrował ponowne połączenie sieci | 54589 |
| 15:30:25.296 | Max attempts, błąd 0x80D03805 przekazany zależnym wywołaniom | 54628–54630 |
| 15:30:25.338 | Download Call Complete; AppX canceling deployment operation | 54634–54637 |

Natywny czas 54 min 18 s, około 39 minut po utracie klienta. W całym wyciągu 329 linii zawierających `80D03805` (nie utożsamiać tej liczby z niezależnymi próbami). Typowe ponowienie co ~10 s; `No-Progress-Timeout=0xFFFFFFFF` jest parametrem PDC, nie dowodem braku innych limitów WUA/DO. Parametry DownloadFlags=0x50010, Priority=3, NetworkCostPolicy=4, Interactive=Yes, Bypass Regulation=Yes, Owner is system=No. Powtarzane `0 of 1 files' URLs are updated.`; brak dowodu skutecznego odnowienia URL. `0x800704C6` w networkcostpolicy.cpp; `0x800706BA` po utracie klienta. Natywny handler sam rozpoczyna staging mimo braku żądania instalacji przez WuMgr. Nie utożsamiać stagingu z zakończoną instalacją.

**Wniosek:** WUA/DO obsługiwał błąd jako przejściowy i ponawiał operację. Limit zewnętrznego skryptu nie zapewnił anulowania natywnego zadania. Finalny item error `0x80D03805` istnieje w ETL, ale nie w odpowiedzi WuMgr. Aggregate `0x80240022` nieudowodniony. Nie można stwierdzić, czy przy wcześniejszym odzyskaniu sieci transfer by się powiódł, ani przypisać awarii wyłącznie expiry. Ponowne połączenie w logu nastąpiło dopiero bezpośrednio przed końcem zadania. Brak dowodu pozostawienia aktywnego zadania po jego natywnym zakończeniu 15:30:25.

### 4.4. Wymagania rozszerzenia FIX-10

- Audyt `PayloadOperations.cs`, asynchronicznego adaptera WUA (Begin/EndDownload), callbacków i cancellation token; odróżnić heartbeat/callback od rzeczywistego wzrostu pobranych bajtów. Dopuszczać jawnie skonfigurowany limit braku postępu oraz niezależny limit całkowity. Wartości domyślne i UX są decyzją implementacyjną do udokumentowania; nie narzucać arbitralnego 10 s.
- Przy anulowaniu/timeout użyć własnego `IDownloadJob.RequestAbort()` i kontrolowanego zakończenia/EndDownload/CleanUp zgodnego z kontraktem WUA; nie wywoływać EndDownload bez ograniczenia czasu, gdy job nie zakończony. Jeśli abort nie doprowadzi do końca w ograniczonym czasie, jawnie raportować stan niepotwierdzonego cleanup. Zachować tożsamość job, korelację i native results, bez globalnego kasowania DO/WUA jobs lub restartowania usług. Nie anulować niezależnych transferów.
- Rozróżnić user cancel, timeout/no-progress, provider network error oraz inne HRESULT. Nie fabrykować `0x80240022` ani `0x80D03805` przy braku wyniku. Oddzielić native item/aggregate i własny powód anulowania. Zachować istniejącą klasyfikację pierwotnej pary HRESULT w osobnej regresji.
- Walidator: timeout nie jest błędem schematu JSON; zachować stdout/stderr, upływ czasu i status procesu, wykonać niezależny odczyt ustawień również po nieudanej operacji. Zewnętrzny watchdog pozostaje ostatnią barierą, z budżetem większym niż wewnętrzny timeout + czas cleanup. Wersjonować dowody, nie reinterpretować starego FAIL jako PASS.
- Testy deterministyczne: powtarzany callback 0%; realny postęp resetuje zegar; chwilowa awaria i odzyskanie połączenia; abort dokładnie raz; ukończenie równocześnie z timeout; błędy abort/EndDownload; ograniczone oczekiwanie na cleanup; prawidłowa pierwotna para HRESULT; brak native result; normalne transfery i pobieranie na ReFS bez regresji.
- Odbiór natywny: kandydat wymagający transferu (aktualna metadata i URL), świadome odłączenie sieci, powrót w uzgodnionym czasie; zachować ETL przed/po, ID call/job i niezależny odczyt stanu; potwierdzić zakończenie własnego zadania, a nie tylko zniknięcie procesu. Osobny wariant dla klasycznego końcowego błędu sieci oraz dla timeout/cancel. Nie powtarzać 54-minutowej próby na tym samym buildzie.

## 5. FIX-01 — Defender, dowód WUA i korekta walidatora

### LTSC, 04.12 — wynik na 765b126

`results-stage10-Classic-20261204-134048-743-67d342.zip` (CRC 32/32). Instalacja KB2267602: ServiceID Windows Update `9482f4b4-e343-43b6-b170-9a65bc822c77`, UpdateID `60673174-2c46-47fe-a35a-0e200fe97f09`, revision 200, scope Default. Początkowo AV/AS 1.463.599.0, cel 1.463.601.0. Instalacja exit 0, item Succeeded, HRESULT 0. Okno instalacji 13:41:06.059–13:41:32.546 UTC. Event 2000 AV i AS (rekordy 1612/1613) utworzone 13:41:32.377–378; pierwszy odczyt 13:41:32.628 bez pary, drugi 13:41:34.771 z parą. Kolektor po poprawce polling zadziałał. AV/AS osiągnęły cel, rescan i zniknięcie Pending potwierdzone.

Niezależne `classic-reference.json`: instalacja o 13:41:32 UTC, exact UpdateID/rev, klient WuMgr, resultCode=2, hResult=0, `service=null`. `Owner-Scenarios.ps1` nadal wymaga `service -eq $identity[0]`. To odrzuca prawidłowy wpis mimo spełnienia pozostałych warunków. Historyczny wynik całego automatycznego testu FAIL pozostaje, funkcjonalny sukces instalacji i kolektora zachować oddzielnie.

Wymaganie: dopuszczać brak ServiceID w historii wyłącznie przy zgodności pozostałych ścisłych kryteriów (exact UpdateID/revision, klient, akcja, wynik, HRESULT, okno czasowe); jawnie sprzeczny ServiceID odrzucać. Zachować null i odrębne oznaczenie braku informacji. Nie wypełniać pola wartością z żądania jako natywnego dowodu. Przetestować zapisane dane i negatywne przypadki (inna usługa, GUID, rewizja, klient, czas, wynik). Poprawić walidator bez ponownego instalowania tej samej wersji. Rewizja 200 występuje dla wielu UpdateID i nie jest unikalna globalnie.

### Enterprise N — FIX-01 EXE

Początkowo BLOCKED przez FIX-18; po aktualizacji systemu wyszukiwanie 22 ofert zakończyło się sukcesem. Aktualne AV/AS 1.463.635.0, `Eligible offers: 0`. Stan PENDING, nie FAIL. Po dostępności nowszej KB2267602 uruchomić `ManualClassic` w nowym workspace, z dokładną tożsamością oferty, `-Apply -AcceptEula`. Warunek wersji: target > AV i target > AS. Wymagane exit instalatora 0, poprawne dwa Event 2000 w oknie operacji, oba odczyty sygnatur, udany rescan i brak dokładnej rewizji w Pending. W lokalnej ścieżce EXE nie wymagać historii instalacji WUA. Jeżeli Defender sam skonsumuje ofertę, to brak okazji do testu, nie sukces WuMgr. Nie cofać już zainstalowanych definicji dla odbioru.

## 6. Natywne automatyczne aktualizacje Defendera (Enterprise N)

Dodatkowa diagnostyka środowiska; nie jest to test instalacji przez WuMgr. WUA History i Event XML dostarczone przez właściciela, uzupełnione dekodowanym ETL (`Pasted text(20261206-154824).txt`).

| UTC 06.12 | Zdarzenie |
|---|---|
| 12:59:27 | KB5137006, MoUpdateOrchestrator, resultCode 4 |
| 13:13:53 | KB5137006, MoUpdateOrchestrator, resultCode 2 / HRESULT 0 |
| 13:34:24 | KB5132057, MoUpdateOrchestrator, resultCode 2 / HRESULT 0 |
| 13:55:06 | Windows Defender — Federated Search |
| 13:55:34–44 | Federated Download KB2267602, sukces |
| 13:55:44–13:56:12 | Federated Install, sukces |
| 13:56:12.267–270 | Defender Event 2002 (317) i Event 2000 AV/AS (318/319), SYSTEM |
| 14:15:06 | Windows Defender — Federated Search |
| 14:15:10–13 | Federated Download KB4052623, sukces |
| 14:15:49 | KB4052623, WUA History resultCode 2 / HRESULT 0 |

Obie pozycje: `ClientApplicationID=Windows Defender`, `ServiceID` w QueryHistory pusty. KB2267602 `bef7dae7-142f-4e18-84e6-6bb8d9d3d727/200`, KB4052623 `384c1ff3-d753-4745-9bae-0a94011ce5a5/200`. XML WU Event 41 nr 99/102 potwierdza dokładne UpdateID/rev transferu. Federated Search obu operacji na `9482f4b4-e343-43b6-b170-9a65bc822c77` (Windows Update, 1 wynik) i `8b24b027-1dee-babb-9a95-3517dfb9c552` (0 w skanie ukierunkowanym na Defendera). Pobieranie obu z pierwszego źródła, metadane z `fe2cr.update.microsoft.com/v6/ClientWebService/client.asmx`, DO i `download.windowsupdate.com`, instalacja `CommandLineInstallation` w `wuuhext.dll`. WU ETL: linie 31133–32170 i 33817–34190+.

```text
CallerId = Windows Defender
DownloadFlags = 0x50010
Priority = 2; NetworkCostPolicy = 4
Interactive = Yes; Bypass Regulation = Yes
Owner is system = Yes
No-Progress-Timeout = 4294967295
```

Defender uruchomił aktualizacje samodzielnie, używając infrastruktury WUA — nie `MoUpdateOrchestrator` i nie bezpośrednie MMPC w tych dwóch operacjach. `Interactive=Yes` dotyczy natywnego transferu, nie oznacza ręcznego działania właściciela. `Bypass Regulation=Yes` nie dowodzi ignorowania każdej polityki. Nie emulować prywatnych flag lub tożsamości klienta Defendera w WuMgr na podstawie samej obserwacji.

Referencyjne kryterium (obie operacje):

```text
(IsInstalled = 0 and IsHidden = 0 and CategoryIDs contains '8c3fcc84-7410-4a95-8b89-a166a0190486' and CategoryIDs contains 'e0789628-ce08-4437-be74-2495b842f43b' and Type = 'Software')
```

Może służyć diagnostyce celowanego skanu, nie zastępować ogólnego wyszukiwania WUA. Pakiet definicji obejmował 7 rewizji podrzędnych na etapie download, 4 do deployment; cmdline handler zakończył wszystkie cztery sukcesem, bez reboot. Oryginalny `ServiceID` znany z ETL pomimo pustego pola QueryHistory dodatkowo uzasadnia FIX-01, ale instalacja Defendera nie jest dowodem klienta WuMgr.

Efektywna konfiguracja 06.12: `SignatureScheduleDay=8`, `SignatureScheduleTime=01:00`, `SignatureUpdateInterval=24`, `SignatureUpdateCatchupInterval=7`, `SignatureFallbackOrder=l` (nieudokumentowana wartość, nieskuteczna jako blokada), `SignatureAuGracePeriod=0`, `SignatureFirstAuGracePeriod=120`, `SignatureBlobUpdateInterval=60`, `SignatureDisableUpdateOnStartupWithoutEngine=True`, `CheckForSignaturesBeforeRunningScan=False`, `MeteredConnectionUpdates=False`, `OobeEnableRtpAndSigUpdate=False`. Log MPLog wskazał `DUE_TRY_1`, `Triggering signature update`, zaległe zadanie `SignatureUpdate -ScheduleJob -RestrictPrivileges`, następnie DUE_TRY_2 i plan 86400000 ms (24 h). Nie wyciągać wniosku, że wyłączenie harmonogramu tygodniowego wyłącza wszystkie mechanizmy aktualizacji. Nie rozstrzygnięto zachowania każdej indywidualnej polityki. Brak wyników w osobnych MpCmdRun*.log nie jest dowodem braku procesu. Diagnostyka ścieżki dwóch aktualizacji zakończona; bez dalszych zmian ochrony w ramach handoffu.

## 7. 10-uninstall — odrębność WUA i CBS

Natywny COM `IsInstalled=1 and DeploymentAction=*` w Windows Update na Enterprise N zwrócił pięć pozycji, wszystkie `IsUninstallable=False`: dwa wpisy KB4052623, KB2267602, KB5132057 i KB5137006. Właściciel wskazał możliwość odinstalowania dwóch ostatnich przez GUI. Niezależny odczyt `Get-WindowsPackage -Online` potwierdza:

| KB | Pakiet CBS (prefix `Package_for_`) | Stan |
|---|---|---|
| KB5132057 | `RollupFix~31bf3856ad364e35~amd64~~26100.10075.1.25` | Installed |
| poprzednia CU | `RollupFix~31bf3856ad364e35~amd64~~26100.9974.1.23` | Superseded |
| KB5137006 | `DotNetRollup_481~31bf3856ad364e35~amd64~~10.0.10009.1` | Installed |
| poprzednia .NET | `DotNetRollup_481~31bf3856ad364e35~amd64~~10.0.10008.1` | Superseded |

WUA native capability nie jest tym samym co dostępność usunięcia pakietu CBS. Stan Installed sam w sobie nie dowodzi, że pakiet jest removable. Nie wykonywano odinstalowania, nie zmieniać flag `IsUninstallable`. W przyszłości rozważyć odrębny backend CBS/DISM ze sprawdzeniem możliwości usuwania i poprawnym mapowaniem KB/pakietów, jako osobne zadanie wymagające zgody, nie jako obejście odbioru `10-uninstall`. Właściwy test WUA pozostaje PENDING do realnej, zaakceptowanej oferty uninstallable.

## 8. Pozostałe poprawki z LTSC — zakres do przeniesienia bez powtarzania zaliczonych prac

### FIX-07 / FIX-17

`results-stage10-HostInput-20261204-090103-591-cdf45e.zip`: CRC 8/8 (korekta wcześniejszej informacji o 13 wpisach), StandardUser, ReFS, source 765b126. Windows Terminal Canary 1.25.3131.0 wg właściciela. W `host-input-summary.json`: ownerConfirmed=yes; console-vk F2, F3, Ctrl+F3; console-vt i swallowed-sequence puste; driver-key/app-key po cztery F2, manager-main i manager-table po F2, sorts=[], chooserOpened=0. Oddzielne próby, nie ciągła ścieżka jednego zdarzenia. Wniosek: błąd przed akcją sort/chooser; zbadać driver Terminal.Gui i tryb konsoli/VT, nie ogłaszać potwierdzonej kolizji sekwencji F3 z CPR. Conhost działał wg obserwacji właściciela.

FIX-17: Shift+klik i Ctrl+Shift+klik w Canary przechodzą w selekcję tekstu terminala; Ctrl+klik działa, Shift+strzałki PASS. Conhost wg właściciela działa. Zachować semantykę zaznaczenia. Alternatywne gesty/własne rozdzielenie zaznaczeń wymagają akceptacji. Retest na nowym buildzie, z warstwową diagnostyką klawiatury/myszy, bez ponownej próby tego samego niezmienionego kitu.

### FIX-13 / 10-notice

Obowiązujący szczegółowy handoff: `WuMgr-FIX13-WPN-root-cause-2026-12-04.md`. Przy pierwszym użyciu niepakietowanej aplikacji `WuMgr.Desktop.UpdateManager`, CreateToastNotifier działa bez wpisu NotificationHandler. Getter Setting rzuca `0x80070490`; WinDbg potwierdził brak rekordu SQLite, SQL bind=0, SQLITE_DONE. Show tworzy handler i dostarcza rzeczywisty toast; potem Setting=Enabled. WpnProbe na oryginalnym Core po bootstrap potwierdził 8 faz, toast, klik i receipt. Nie jest to odbiór pierwszego użycia poprawionej implementacji.

Obsłużyć tylko wskazany HRESULT z gettera Setting jako stan nieustalony, jedna próba właściwego Show, bez fikcyjnego Enabled i bez bootstrap/dummy toast lub edycji bazy. Jawne Disabled* nadal blokują, inne błędy nie są połykane. Ewentualny późniejszy odczyt Setting diagnostyczny, nie ma anulować poprawnego submitted. Normalizacja receipt GUID N/D. Odbiór na świeżym koncie Enterprise N po poprawce (nie rejestrować handlera starym buildem), warm, Disabled*, realny scheduler z pending>0, standard user, brak okna, toast/klik/receipt i cleanup. Stan WpnService nie był samodzielną przyczyną getter failure; wymagalność po bootstrap nie została rozstrzygnięta.

### Zamknięte próby

- FIX-09 Reserved Storage: LTSC 04.12, journal `2d989de3-fddc-423a-9e92-696fb75d3787`, disabled → enabled (WuMgr i niezależny DISM) → dry-run restore → disabled, 7/7, brak restartu. Nie oznacza pomiaru realnie zarezerwowanych bajtów. Wynik właściciela z poprzedniego etapu rozmowy.
- DCAT CatalogCompare: `results-stage10-CatalogCompare-20261204-092314-721-d5ad8c.zip`, CRC 30/30, native PASS 8/8, online/local × exact/all × superseded true/false. Wszystkie full: 18 roots/62 nodes/60 edges; exact: 8/32/24. Focus ScreenPadMaster `77c3a5db-a1e2-4850-a60b-2ec2e079ce18/1` obecny w full, nieobecny w exact również w COM. To zachowanie natywnego selektora, nie błąd projekcji. Brak różnic grafów i flag. Nie powtarzać bez nowej regresji.
- Poprzedni `10-effect` LTSC przerwany, nie PASS. Rollback PASS 04.12 09:15:27 UTC, journal `bedbd6ff-ce89-4a16-b489-318767630bea`, AutoDownload 4→2, niezależne LocalGPO/projekcja HKLM i reg query 2, oba PFN GamingServices/GamingApp DoNotUpdate=0 (SYSTEM). Machine journal niezależny od usuniętego workspace. Nie odtwarzać ponownie starego dziennika na Enterprise N.
- Nie powtarzać zaliczonych FIX-02–06/08/11/12/14–16, R1 i native settings 9/9, chyba że konkretna zmiana wprowadza ryzyko regresji. Zachować wcześniejsze dowody.

## 9. RESUME — implementacja i odbiór

1. Odczytać bieżący HEAD, AGENTS.md, RESUME.md, aktualne RETEST.md i macierz walidacji. Zachować tożsamość źródła `765b126` dla dowodów z tego checkpointu. Nie nadpisywać historycznych wyników.
2. FIX-18: rozwiązać izolację projekcji WUA i dodać regresje. FIX-10: rozwiązać timeout/anulowanie/cykl życia native job i walidator. FIX-01: korekta predykatu historii na zapisanych danych. FIX-13 zgodnie z osobnym raportem. FIX-07/17 zgodnie z pomiarem warstw; bez samodzielnej zmiany UX.
3. Dzielić prace na logiczne grupy. Po każdej ukończonej grupie osobny opisowy commit z FIX ID, aktualizacja RESUME.md (wyniki, blokady, pozostałe zadania) i natychmiastowy push, weryfikacja zdalnego SHA. Nie odkładać synchronizacji do końca całego zadania. Nie force-push.
4. Agent: restore/build/publish/static/unit i przygotowanie artefaktu oraz instrukcji. Bez natywnego uruchamiania WuMgr/COM/WUA/DCAT/AppX, usług, rejestru i GPO w środowisku agenta, bez VM/KVM. Właściciel wykonuje rzeczywiste testy Windows. Sukces CI nie jest native PASS.
5. Właściciel: po dostarczeniu nowego kitu FIX-18 i FIX-10; FIX-01 EXE przy nowszej ofercie; regresja FIX-01 WUA walidatora na zachowanym materiale, rzeczywista próba tylko gdy uzasadniona; FIX-07/17 na hostach; FIX-13 na świeżym profilu i scheduler. `10-uninstall` warunkowo. Przekazać kompletne komendy z inicjalizacją `$wu`, workspace i prawidłowym kontekstem użytkownika, bez zależności od starych ścieżek.
6. **10-effect pozostaje OWNER HOLD.** Nie przeprowadzać nawet zmiany globalnego AutoDownload przed decyzją właściciela. Później nowa, niezależna selekcja target/control i wspólnych zależności; A allow, B target DoNotUpdate=1/control=0, A2 oba=0, globalne allow=4 tylko na czas uzgodnionych okien, przywrócenie początkowej wartości 2 przez nowy journal. Potwierdzać faktyczne autoaktualizacje i nie traktować upływu czasu jako dowodu efektu. Ponowny readback polityk przed rozpoczęciem. Nie mieszać z poprzednim przerwanym LTSC eksperymentem.
7. Stage 10 zamknąć dopiero po rozstrzygnięciu otwartych kryteriów odbioru. Stage 11 nie rozpoczynać. Nowy backend Store FE3/DisplayCatalog i CBS/DISM nie są częścią obecnych napraw.

## 10. Materiał dowodowy i ograniczenia raportu

| Plik | Zastosowanie |
|---|---|
| `BeforeInternet-20261205-123315-361.zip` | Baseline offline, CRC 23/23 |
| `AfterInternet-20261205-125617-560.zip` | Baseline po sieci, CRC 23/23 |
| `AfterInternet-20261205-173803-558.zip` | Baseline po restarcie, CRC 23/23 |
| `results-stage10-Failure-20261206-143558-868-131438.zip` | FIX-10 timeout, CRC 8/8 |
| `WuMgr-FIX10-ETL.txt` | Natywne DCAT/DO, call/job IDs, 54 min 18 s |
| `Pasted text(20261206-154348).txt` | Log Defendera, harmonogram; materiał właściciela |
| `Pasted text(20261206-154824).txt` | Dekodowany wyciąg WU ETL Defendera |
| `results-stage10-Classic-20261204-134048-743-67d342.zip` | FIX-01 WUA, CRC 32/32 |
| `results-stage10-HostInput-20261204-090103-591-cdf45e.zip` | FIX-07, CRC 8/8 |
| `results-stage10-CatalogCompare-20261204-092314-721-d5ad8c.zip` | DCAT, CRC 30/30 |
| `WuMgr-Stage10-checkpoint-2026-12-03-r5.md` | Historyczny checkpoint, delta |
| `WuMgr-FIX13-WPN-root-cause-2026-12-04.md` | Pełny handoff WPN |

Raport oparty na istniejących archiwach i logach oraz wyjściach PowerShell i obserwacjach właściciela z rozmowy. Nie wszystkie wcześniejsze testy mają osobny ZIP w tym checkpointcie (np. rollback i Reserved Storage), dlatego nie przedstawia się ich jako ponownie wykonanych. ETL jest wyciągiem filtrowanym, nie kompletnym śladem wszystkich zdarzeń; nie dowodzi niewystępowania operacji poza zakresem. Dekoder zgłaszał ostrzeżenia o niedopasowaniu części zdarzeń do schematu. Nie wykonano nowych prób Windows, zmian kodu, commitów ani publikacji kitu w ramach tego raportu. Pominięto prywatne SID, nazwy komputerów, lokalne ścieżki i podpisane URL; pełne dowody pozostają w oryginałach. Proponowane wymagania implementacyjne nie są zaimplementowanymi poprawkami.
