# WuMgr — Stage 10: checkpoint 8a7fcd4

**2026-12-02 | `feature/stage-10` | OPEN**

Uzupełnienie `WuMgr-Stage10-progress-2026-12-02-r7.md` (specyfikacja FIX, wcześniejsze dowody i wymagania legacy). Niniejsza rewizja zastępuje checkpoint r2. Natywną walidację przeprowadził właściciel na `3027874`; CI certyfikuje `8a7fcd4` z identycznym kodem aplikacji. Przyjąć zaliczone wyniki bez ponownego analizowania archiwów, implementowania ukończonych funkcji lub powtarzania ich natywnych retestów, o ile dalsze zmiany nie uzasadniają regresji. Testy natywne wykonuje wyłącznie właściciel. Zachować automatyczne testy regresyjne, zasady AGENTS.md, przyrostowe commity, push i aktualizację RESUME.md.

## 1. Certyfikowany checkpoint

| Commit | Zakres |
|---|---|
| `28f1009` | r7, fixture R1, RESUME, AGENTS |
| `5136764` | FIX-02/03 |
| `859dcc9` | FIX-04/05/10/11/15, regresja R1 |
| `8ab003b` | FIX-01 (częściowo), FIX-14 |
| `3027874` | Nazwane elementy krotek `Name`, `Run` w `RemediationTests.cs` (CS1061) |
| `8a7fcd4` | Wyłącznie komentarz w workflow CI |

| Parametr | Wynik |
|---|---|
| HEAD / CI source | `8a7fcd4efd6c586c9e5e1f8adaf004ea8a0669e7` |
| Source natywnych retestów | `3027874593c854f9be77bb4fbd4a885cc4ac7089` |
| Diff | 1 commit, tylko 2 dodane linie (pusta linia i komentarz `# CI checkpoint 3027874`) w `.github/workflows/stage-10-windows.yml` |
| CI | [46901187237](https://github.com/iGom/wumgr/actions/runs/46901187237), completed/success, job `143530919088` |
| Build | .NET SDK 11.0.100, win-x64, 0 błędów, 0 ostrzeżeń |
| Testy | 107/107 PASS |
| Weryfikacja | 247 plików payload; 248 wpisów CRC/SHA-256 PASS; manifest PASS; statyczna inspekcja 6 PE PASS |
| Wewnętrzny ZIP | `WuMgr-Stage10-win-x64.zip`, 49 431 933 B |
| SHA-256 wewnętrznego ZIP | `64ca7438e9a683a0779b2cc00c9944a89ef2958e8ac7b40226771834bb1031e5` |
| Artefakt GitHub | [15617400278](https://github.com/iGom/wumgr/actions/runs/46901187237/artifacts/15617400278), 49 432 310 B |
| SHA-256 zewnętrznego artefaktu | `f9d4a395e8bde5c2b049fbb5383529b2bbf7eef55d175e4008eb803a392cd7eb` |
| Evidence | [15616070924](https://github.com/iGom/wumgr/actions/runs/46901187237/artifacts/15616070924) |

HEAD, diff, status CI, log joba oraz metadane artefaktów zweryfikowane przez GitHub API. SHA wewnętrznego ZIP pochodzi z logu CI, SHA zewnętrznego z metadanych GitHub; nie są to niezależnie przeliczone hashe pobranych bajtów. Lokalny build `3027874`: 107/107 PASS, CRC 248/248, ZIP SHA-256 `b3ccda1e9734b1585e24604dc6c6374eb49207f6afba9160352f6379cef17486`. Nie utożsamiać binariów obu buildów. Nie powtarzać certyfikacji niezmienionego checkpointu. CI nie zastępuje natywnego odbioru.

## 2. Stan odbioru i kolejka

**38 PASS / 2 FAIL / 2 PENDING (42)**, względem r7 (34/4/4): `13-r1-resource-metadata`, `10-dep-resolution`, `10-deploy`, `10-cancel-completed` zmienione na PASS. `10-disk` utrzymuje PASS. Historia r7 pozostaje ważna.

| FIX | Stan / pozostałe zadanie |
|---|---|
| 01 | Predykaty PASS; integracja walidatora, pakowanie i CI nieukończone |
| 02–03 | Natywny PASS |
| 04–05 | Natywny PASS; rozszerzenie FIX-05: tytuł podczas Resolving |
| 06–08 | Implementacja grup, sortowania F3/klik, kolumn sekcji/history |
| 09 | Implementacja Reserved Storage, rollback, diagnostyka FS/HRESULT |
| 10 | Unit PASS; retest offline po A/B/A2 |
| 11 | Natywny PASS; aktualizacja kryterium `10-disk` |
| 12–13 | Implementacja niewidocznego scheduled job, natywnych powiadomień i diagnostyki |
| 14 | Natywny PASS |
| 15 | Natywny PASS kontraktu; rozszerzenie klasyfikacji Power Users |
| 16–17 | Implementacja nowych funkcji TUI (poniżej) |

7 FIX z natywnym PASS, 2 częściowo zweryfikowane, 8 oczekuje implementacji. Dodatkowo diagnostyka DCAT i usunięcie legacy według r7 §8. FIX-16/17 nie zwiększają mianownika 42.

Otwarte scenariusze: `10-network` FAIL (FIX-10); `10-notice` FAIL (FIX-12/13); `10-uninstall` PENDING (WU 0/12, MU 0/17 z Uninstallable; wcześniejsze ResetBase nie dowodzi przyczyny wszystkich braków); `10-effect` PENDING (A/B/A2). Nie przechodzić do Stage 11.

## 3. Wyniki natywne i ograniczenia

Środowisko: Windows 11 IoT Enterprise LTSC 2024 x64, build `26300.10075`, C: ReFS, PowerShell 7.7.0. SID-y lokalne mają wspólny prefiks `[SID lokalnego komputera]-`; XboxTest `1003` (standard), iGom `1001` (admin), test Power Users `1004`.

### FIX-02 — Bundle deployment: PASS

- PowerShell Preview 7.7.0 RC1: osobny PFN `Microsoft.PowerShellPreview_8wekyb3d8bbwe`; SHA-256 `d664c1388e0c2507f915bd62b5ad17c3af771977382a2868130a2536cdb5bf8f`, Bundle `2026.1028.1952.0`, Main x64 `7.7.101.0`. Exit 0, observed true, 2 rejestracje, brak błędu odczytu i issues; Activity `4d744755-8120-0009-7c04-df4d2081dd01`. Dowód CLI; brak jawnej zależności, więc sam pomiar nie zalicza całego `10-deploy`.
- Terminal Canary: Bundle `3001.27.3351.0`, Main x64 `1.27.3351.0`, SHA-256 `c09ad778924a7a24625d5b6c60d7602e362618fd7fe1096d592dea892efdda1f`. Jawna zależność `Microsoft.UI.Xaml.2.8` x64 `8.2306.22001.0`, SHA-256 `9e383f8f8e96997290aad15feb849f136ea421b91ef76bf811760cff1d01066c`. Oba WinVerifyTrust 0, BlockMap true. Exit 0, observed true, 0 → 2 rejestracje Bundle/Main, 0 issues, bez restartu. Activity `4d744755-8120-0004-dec4-674e2081dd01`. `10-deploy` PASS. Dowodzi przekazania i weryfikacji zależności, nie instalacji frameworka od zera.

### FIX-03 — Dependency resolution: PASS

Dev Home `Microsoft.Windows.DevHome_8wekyb3d8bbwe`, `0.2001.758.0` x64, SHA-256 `9cf04a1b93f3a7642f308a6b66bd5614239993ad95ab3c3e5851eca437248186` (identyczny jak pierwotny FAIL), 243 029 705 B. WinVerifyTrust 0, BlockMap true (1218 mapowanych plików, 8504 bloki). Natywny exit 1, `deployment_resolution_failed`, `0x80073CF3`; poprawna identyfikacja brakującego `Microsoft.WindowsAppRuntime.1.5` min. `5001.214.1843.0`. Rejestracje 0 → 0, brak błędu odczytu. Activity `4d744755-8120-0008-f6c9-ce4e2081dd01`. `10-dep-resolution` PASS.

### FIX-04/05 — transfer/cancel: PASS

DCAT `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, CurrentUserOnly, SID 1003, r1. TUI, natywne transfery:

| Pole | Realtek Audio Control (1/2) | ScreenPadMaster (2/2) |
|---|---|---|
| UpdateID | `f94cc6b8-ab1d-4aa8-b250-59dc8c0c6063` | `77c3a5db-a1e2-4850-a60b-2ec2e079ce18` |
| Kind | Content | Main |
| nativeJobStarted | true | true |
| Overall/item | orcSucceeded | orcAborted |
| HRESULT / exit | 0 / 0 | `0x8024000B` / 130 |
| Faza | Reading metadata | Canceling |
| Cache przed → po | false → true | false → false |

Zbiorczy exit 130, oba wyniki zachowane; F9 anulował rozpoczęty drugi native job, nie Resolving. Właściciel potwierdził liczniki, paski i fazy TUI oraz niezależny odczyt CLI. `10-cancel-completed` PASS. Dowód F8 JSON/CLI, bez osobnego ZIP.

**Rozszerzenie FIX-05:** przekazać tytuł zaznaczonego rekordu już w Resolving; zachować UUID/rev i fallback do ID. Nie przebudowywać zaliczonego mechanizmu cancel.

**DCAT — do diagnostyki:** oba dokładne selektory UpdateID/rev zwracały 0 rekordów local/online przy `includeSuperseded=true`, bez issues (13 roots, 52 nodes, 39 edges). Online bez selektora przy `includeSuperseded=false` zwracało obie rewizje i prawidłowe flagi downloaded. Odseparować wpływ selektora i flagi, porównać raw WUA z projekcją. Brak dowodu utraty cache lub potwierdzonego FIX-18.

### FIX-11/15 — CopyFromCache: PASS

Oferta Dolby Access, DCAT jak wyżej, Content `87264ac4-be90-421c-a4b0-d411d764ced0` r1, CurrentUserOnly, `--no-network`.

| Kontekst (SID) | Token | Admin / PowerUser | Wynik |
|---|---|---|---|
| Standard (1003) | Default | false/false | exit 3 `elevation_required`, brak katalogu |
| Admin (1001) | Limited | false/false | exit 3 `elevation_required`, brak katalogu |
| Admin (1001) | Full | true/false | exit 0 `archive.published` |
| Admin (1001), oferta 1003 | Full | true/false | exit 3 `context_mismatch`, brak katalogu |
| Power Users (1004) | Limited | false/false | grupa deny-only, bez próby eksportu |
| Power Users (1004) | Full | false/true | preflight PASS; native `access_denied`, exit 3, `0x80070005` |

Pozytywny eksport: `626e3527-1b3a-49b6-bd17-801b241d94a5.msixbundle`, 79 770 002 B, SHA-256 `9752cfe1499453e3ef8cfb26bbfd11e2b4fd176a4da8592251f84180646bb5b8`; Bundle 3.27.12250.0, trust 0, internalBlockMap true, reused false, cachedBefore true, installedBefore false. URL wygasły, bajty zgodne z wcześniejszym COM/eksportem. X: NTFS, availableBytes 268904804352, stagingCreated true, probeBytes 65536, destinationWriteProbe true, cleanupCompleted true, cleanupError/remainingStaging null.

Power Users Full: ten sam SID co Limited, elevated true, grupa S-1-5-32-547 enabled, Medium Plus (Limited: Medium, deny-only); brak Administrators. ReFS, availableBytes 431926333440, cachedBefore/installedBefore true, zapis 65536 B PASS. Rzeczywista odmowa w `IUpdate.CopyFromCache`, staging cleanup PASS i pusty katalog. Kontrakt WuMgr PASS: nie blokuje dopuszczalnego tokenu, zachowuje HRESULT providera. Nie dowodzi ogólnej dostępności/niedostępności CopyFromCache dla Power Users. Nie usuwać tej grupy z preflight, nie wymagać elewacji zwykłych transferów.

**Rozszerzenie FIX-15:** Limited Power Users obecnie `role=FilteredAdministrator`, Full `role=StandardUser`, mimo prawidłowych flag. Rozróżnić rzeczywiste członkostwo od aktywnego uprawnienia (deny-only/linked token); proponowane `FilteredPowerUser` i `ElevatedPowerUser`. Nie utożsamiać Limited z adminem; deny-only nie zezwala na operację. Uwzględnić guarding, konsumentów `role`, JSON/TUI i regresję istniejących ról.

**FIX-11 negatywny:** T: NTFS, 0 wolnych B, ten sam kandydat Dolby, elevated admin, `10-disk` PASS.

| Pole | r7 | 3027874 |
|---|---|---|
| Exit/code | 1 / disk_full | 1 / disk_full |
| Phase | IUpdate.CopyFromCache | destination.prepare |
| HRESULT | 0x80070070 | null |
| AvailableBytes | 0 | 0 |
| Staging / write probe | true / true | false / false |
| ProbeBytes | 1 | 0 |
| Receipt | brak | brak |
| Niezależny odczyt settings | PASS | PASS |

CleanupCompleted true, remainingStaging null; T: po teście Healthy, 4 407 296 B wolnych jak przed testem. Nowy kod nie wywołuje CopyFromCache przy 0 free. Race po preflight pokryty testem jednostkowym, nie natywnym. Zaktualizować `scenarios.json` dla `10-disk`: rozróżnić preflight (null HRESULT) od native ERROR_DISK_FULL/HANDLE_DISK_FULL. Nie wymyślać HRESULT.

### FIX-14 — InstallerProcess: PASS

`WuMgr.Tests.exe --owner-stage10-installer-paths` używa produkcyjnego `InstallerProcess.Run()`. LongPathsEnabled=1, kopie systemowego `whoami.exe` o identycznym SHA-256 `23240ef9f8b0a9a324110b1c2331de31dc1b0e08f5359cb707e51a939af56cd3`; ścieżki 71/364 znaków, oba exit 0, host exit 0. Nie dowodzi, że MAX_PATH był jedyną przyczyną wcześniejszego błędu Defendera.

## 4. Zadania otwarte — uzupełnienie r7

### FIX-01 — integracja Defender evidence

`Test-DefenderEvidence.ps1` PASS (identity, AV/AS transitions, time window, pending, supersedence). Niezależne od 107 testów zarządzanych. W `Owner-Scenarios.ps1`, `Classic-Probe()` nadal bezwarunkowo używa `Assert (($OfferId -in $installed.data.id) -ne $uninstall) 'Installed-state transition missing.'`; brak integracji `DefenderEvidence.ps1` oraz pakowania skryptu i jego testu w CI. Dokończyć według r7: odrębne dowody WUA (dokładna historia) i manual EXE (exit procesu), niezależne przejścia AV/AS, zdarzenia w oknie, brak pending; nie osłabiać innych KB. Dołączyć skrypt do kitu/manifestu, uruchamiać dedykowany test w CI. Natywny retest dopiero po integracji.

### FIX-16 — schowek TUI

Eksport całej przefiltrowanej tabeli (również poza ekranem) albo zaznaczonych rekordów, nagłówki, bieżąca kolejność sortowania, pełne wartości; TSV, opcjonalnie JSON. Wszystkie sekcje, F6/F1; Ctrl+C nadal kopiuje ID. Dobrać skrót bez konfliktu z Windows Terminal (Ctrl+Shift+C tylko propozycja). Bez zmiany zaznaczenia lub skanowania. Testy serializacji, filtrów, kolejności, zaznaczenia.

### FIX-17 — zakresy zaznaczenia TUI

Shift+klik, Shift+góra/dół: zakres od kotwicy; Ctrl+Shift+klik dodaje zakres. Zachować Ctrl+klik, Space, Ctrl+A/D. Uwzględniać filtrowanie/sortowanie, pomijać nagłówki FIX-06, identyfikować rekordy po ID, nie indeksie. Wszystkie sekcje z multiselect; testy zakresów i stabilności kotwicy/zaznaczeń.

### A/B/A2 i ograniczenia retestów

`10-effect` pozostaje PENDING. Eksperyment na poprzednim buildzie: A rozpoczęte 2026-12-02 08:17 UTC, końcowy pomiar nie wcześniej niż 2026-12-03 08:17 UTC. Zachować istniejące binaria, polityki, usługi, sieć, target/control Gaming Services/GamingApp i ich współdzielone zależności; nie usuwać aktywnego Terminal Preview. Journal globalnego Store `bedbd6ff-ce89-4a16-b489-318767630bea`, końcowy rollback 4 → 2. Dodatkowy czynnik zakłócający podczas A: nowa sesja Power Users i możliwa rejestracja aplikacji; nie zmieniono polityk target/control. Uwzględnić w ocenie, nie powtarzać okna automatycznie. FIX-10 retest offline i osobny eksperyment Reserved Storage dopiero po A/B/A2. Pozostałe warunki i protokół w r7.

## 5. Dowody nowych scenariuszy

| Archiwum | SHA-256 | CRC |
|---|---|---|
| `results-stage10-Resolution-20261202-114346-185-3fa10f.zip` | `6fc14ae50fc0a13ae21780002001765e3ff551b642a36d4d531acba6bd058290` | 19/19 |
| `results-stage10-Deploy-20261202-120501-403-97e72a.zip` | `f4e59e517d3f8cfbceef1fa9916181711eb784c5086ad2d582d97dfe5097e7bf` | 17/17 |
| `results-stage10-Failure-20261202-135902-319-233edb.zip` | `adb6f65f44f8cd821bd55a77d0a2fc8bb4fa8df617eb71e8dce73ef8ed3f1fac` | 11/11 |

Pozostałe wyniki FIX-04/05/14/15 i predykatów FIX-01 pochodzą z natywnego outputu właściciela. R1: deterministyczny fixture i regresja produkcyjnej projekcji/serializacji, bez wymogu nowego żywego przechwycenia; PASS w 107 testach. Nie odtwarzać historycznych dowodów wyłącznie na potrzeby wznowienia pracy.

W kopii repozytorium zanonimizowano prefiks SID komputera. SHA-256 dostarczonego raportu przed anonimizacją: `0c1c83e21e1b6221520ef9d174b47f57236fbddfc03286507c3e228de6e52453`.
