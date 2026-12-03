# WuMgr — Stage 10: checkpoint r4 (03.12.2026)

**Stage 10 OPEN; Stage 11 NIEZATWIERDZONY.** Repo `iGom/wumgr`, gałąź `feature/stage-10`, testowany commit [`b37a16c`](https://github.com/iGom/wumgr/commit/b37a16c67f882719b69b432cbc102c7e460649d8).

## 1. RESUME

**Jedyna aktywna walidacja właściciela: `10-effect` (A/B/A2).** Pozostałe niezależne próby zakończone. Astra kontynuuje implementację bez oczekiwania na zakończenie eksperymentu. Nie powtarzać zaliczonych prób bez konkretnej regresji.

| Macierz 42 scenariuszy | PASS | FAIL | PENDING |
|---|---:|---:|---:|
| r7 (02.12) | 34 | 4 | 4 |
| r3 (02.12) i bieżący checkpoint | 38 | 2 | 2 |

FAIL: `10-network`, `10-notice`. PENDING: `10-uninstall`, `10-effect`. Retesty FIX i `10-native-settings` nie zmieniają historycznego mianownika.

CI testowanego buildu: [run 46908748391](https://github.com/iGom/wumgr/actions/runs/46908748391), 111/111 PASS, 0 błędów i ostrzeżeń; [kit](https://github.com/iGom/wumgr/actions/runs/46908748391/artifacts/15619114660). SHA-256 EXE zgodny z CI w próbie FIX-09. Poprzedni run 46907869601: 110/111, błąd literałów TSV, poprawiony w b37a16c bez zmiany kodu produkcyjnego. CI nie jest natywnym odbiorem.

Środowisko istotne dla testów: Windows 11 IoT Enterprise LTSC 2024 x64, eKB 26H2, build 26300.10075, systemowy ReFS; PowerShell 7.7.0. Projekt .NET 11, C# 15, SDK Windows 10.0.28000.0, min. OS 26100, x64.

Obowiązują AGENTS.md i dotychczasowy podział pracy: agent restore/build/publish, analiza statyczna i portable unit tests; wszystkie natywne testy wykonuje właściciel. Bez uruchamiania WuMgr przez agenta, bez VM/KVM/Windows images. CI jako źródło kitów; po każdej logicznej grupie FIX commit, push, aktualizacja RESUME.md i weryfikacja zdalnego commita. Bez force-push. Zachować historyczne FAIL i nie logować podpisanych URL CDN.

## 2. Status FIX

| FIX | Status | Dowód / dalszy zakres |
|---|---|---|
| 01 | PARTIAL | Predykaty Defender PASS; integracja Classic-Probe otwarta. |
| 02 | PASS | Terminal Canary bundle/main z UI.Xaml.2.8; PowerShell Preview. |
| 03 | PASS | DevHome BlockMap true, 0x80073CF3, brak WindowsAppRuntime.1.5. |
| 04 | PASS | Realtek success, ScreenPadMaster orcAborted 0x8024000B, exit 130, oba wyniki zachowane. |
| 05 | PASS | Resolving z tytułem Dolby i ID/rev, 1/1; liczniki/fazy. |
| 06 | PASS | Grupowanie i nagłówki. |
| 07 | PARTIAL | Sortowanie nagłówkiem PASS; F3 FAIL. |
| 08 | PASS | History, Client/Source i kolumny. |
| 09 | PARTIAL | Odczyt/Overview/plany PASS; apply/read-back/rollback po A/B/A2. |
| 10 | PENDING RETEST | Historyczny FAIL 10-network; retest offline po A/B/A2. |
| 11 | PASS | Disk-full preflight 0 B, null HRESULT, cleanup; kryterium walidatora do aktualizacji. |
| 12 | PASS / CLOSED | Naturalny trigger, GUI job host, brak okna, scan i cleanup. |
| 13 | FAIL / OPEN | 0x80070490, brak toast; aktywacja PENDING. |
| 14 | PASS | Produkcyjny InstallerProcess, identyczne whoami, 71/364 znaki. |
| 15 | PASS / CLOSED | Kontrakt CopyFromCache r3, rzeczywiste Limited/Full Power Users. |
| 16 | PASS | TSV/JSON, pełny widok / zaznaczenie. |
| 17 | PARTIAL | Shift+strzałki PASS; Shift+klik i Ctrl+Shift+klik FAIL. |
| R1 | PASS | Portable fixture, produkcyjna projekcja/serializacja. |
| 10-native-settings | PASS 9/9 | Natywne JSON, cache per SID, narzędzia, hooki, tłumaczenia; legacy wycofane. |

## 3. Wyniki nowych prób natywnych

### FIX-15 — PASS / CLOSED

Na tym samym koncie Power Users potwierdzono oba rzeczywiste tokeny. Po ustawieniu hasła i ponownym logowaniu uzyskano Full; nie ustalono, czy samo hasło było przyczyną. UAC nie zmieniano.

| Pole | Limited | Full |
|---|---|---|
| role | FilteredPowerUser | ElevatedPowerUser |
| elevated | false | true |
| administrator / membership | false / Absent | false / Absent |
| powerUser / membership | false / DenyOnly | true / Enabled |
| membershipReadError | null | null |
| differentAccount | false | false |
| exitCode | 0 | 0 |

Full: Power Users aktywna, Medium Plus, bez Administrators. Zachować kontrakt wcześniejszego r3: Full Power Users przechodzi preflight, natywny CopyFromCache zwrócił 0x80070005, cleanup PASS. Nie powtarzać eksportu ani nie uogólniać dostępności dostawcy. Cleanup tymczasowego konta niepotwierdzony.

### FIX-12/13 — scheduler PASS, toast FAIL

StandardUser, bez elewacji. Naturalny trigger dzienny uruchomił `wumgr-jobs.exe` bez widocznego okna; exit 0, brak pominiętych wyzwoleń. Raporty oraz `jobs list` działają. Cleanup harmonogramu, protokołu i skrótu PASS.

Trzy raporty: Windows Update, scan exit 0, pending=1, notification.status=failed, reason `Element not found. (0x80070490)`, HRESULT `0x80070490`. Nie było toastu. Aktywacja PENDING. Rozdzielenie wyniku skanu i powiadomienia działa.

| Diagnostyka | Obserwacja |
|---|---|
| Protokół `wumgr-jobs` | poprawnie zarejestrowany, właściwa aplikacja i workspace |
| `Get-StartApps` / AUMID skrótu | `WuMgr.Desktop.UpdateManager` |
| ToastActivatorCLSID | `{9EE6A9CF-6B5C-4F36-A2E5-002694CA24BF}` |
| HKCU Software/Classes/AppUserModelId dla WuMgr | odczyt nie zwrócił wpisu |
| WpnService | Stopped / Disabled |
| WpnUserService | Running / Automatic |

Inne powiadomienia działają. Po zaleconym włączeniu WpnService powtórzono zadanie, nadal 0x80070490; faktyczny start i późniejsze przywrócenie usługi niepotwierdzone outputem. Nie jest to rozstrzygający test WPN. Powtórzenie po wcześniejszej rejestracji AUMID osłabia hipotezę opóźnienia indeksacji, ale nie dowodzi poprawności całej rejestracji. Przyczyna HRESULT i konkretna faza awarii nieustalone. Rozdzielić diagnostykę protocol, shortcut/AUMID, CreateToastNotifier, Setting, toast creation, Show, activation. Nie utożsamiać submitted z widocznym toastem. Nie powtarzać na tym samym buildzie.

### 10-native-settings — PASS 9/9

| Kryterium | Wynik |
|---|---|
| Ignorowanie INI | domyślne group=0, language=en mimo legacy |
| Zapis settings.v1.json | schemaVersion=1, entries, zachowane wartości |
| Ponowny odczyt | 11 ustawień, exit 0 |
| Wycofanie importera | settings import: exit 2 invalid_arguments; INI niezmienione |
| Tłumaczenia TUI | potwierdzone wizualnie przez właściciela |
| Reguły KB | KB2267602: BlackList, Color=Cyan; priorytet BlackList |
| Narzędzia | 3 pozycje, local exit 0, właściwy katalog roboczy, stderr pusty |
| OnStart | automatyczny marker START |
| OnClose | automatyczny marker CLOSE |

Cache per SID: `inventory.v1.json`, identyczny SHA-256 źródła i kopii, 12 ofert (11 Installed, 1 Pending). Końcowa projekcja reguły KB potwierdzona; tabela w logu nie stanowi niezależnego dowodu stanu przed regułą. Brak nowego skanu online w próbie cache. Nie odtwarzać legacy; dostosować walidator do natywnych JSON.

### FIX-09 — read/plan PASS, mutacja odroczona

ElevatedAdministrator, systemowy ReFS. `dism.exe /Online /Get-ReservedStorageState` i WuMgr zgodnie zwróciły disabled, exit 0. Overview: ReFS, wolne miejsce, Reserved Storage disabled. Plany disabled→enabled i disabled→disabled: `DISM/Online/ReservedStorage`, Administrator/Device, planned, exit 0, brak błędów/HRESULT. Końcowy DISM: disabled, exit 0. Native getter działa na ReFS; setter i rollback NIE sprawdzone. Zachować effect=PENDING_MANUAL_VALIDATION. Po A/B/A2 i zgodzie właściciela apply/read-back/rollback; ewentualną odmowę native zachować z HRESULT.

## 4. Zadania implementacyjne dla Astry — nie blokować na 10-effect

1. FIX-01: zintegrować DefenderEvidence.ps1 z Classic-Probe w `build/stage-10/Owner-Scenarios.ps1` (bezwarunkowe wymaganie Installed-state transition). Wyłącznie dla właściwego przypadku Defender stosować odrębny dowód WUA/manual EXE, AV/AS, eventy w oknie, brak pending. Zachować rygor dla innych KB. Pakowanie i dedykowany test w CI. Predykaty już PASS, nie przepisywać od nowa.
2. FIX-07: naprawić sortowanie F3; zachować działające kliknięcie nagłówka, klucz/kierunek, grupy i stabilność ID.
3. FIX-13: naprawić natywne toast i rozdzielić fazy diagnostyki zgodnie z §3. Nie modyfikować WPN w kodzie w celu wymuszenia sukcesu. Zachować działający GUI job host, raporty scan/notice, ścieżkę aktywacji do właściwego workspace. Retest widocznego toast i kliknięcia dopiero po zmianie.
4. FIX-17: naprawić Shift+klik i Ctrl+Shift+klik; zachować działające Shift+strzałki, Ctrl+klik, Space, Ctrl+A/D, kotwicę ID, filtrowanie i pomijanie nagłówków. Nie przebudowywać FIX-16.
5. Walidator: zaktualizować 10-disk (preflight null HRESULT vs natywny ERROR_DISK_FULL), zastąpić aktywną fazę Legacy kryterium native JSON, zachować historyczny PASS; sprawdzić MANUAL/MATRIX/scenarios, pakowanie i manifest. Nie zmieniać historycznych dowodów ani wymuszać powtórzenia natywnego 9/9 bez regresji.
6. DCAT: `CatalogComparison.ps1` zawiera Compare-DCAT i 8 kombinacji online/local × exact/all × superseded on/off od 11184f3. W poprzednim audycie brak wywołania w `Invoke-Validation.ps1` i `Owner-Scenarios.ps1`; sprawdzić integrację, fazę oraz pakowanie. Exact UpdateID/rev zwracał 0 przy includeSuperseded=true, bez selektora i z false obie rewizje były dostępne. Porównać raw WUA z projekcją, nie zakładać utraty cache lub potwierdzonego FIX-18. Natywna próba odroczona.

Po logicznych grupach FIX: portable tests, commit, push, RESUME.md, weryfikacja zdalnego commita. CI nowego kitu, lista tylko niezbędnych retestów. Nie zatrzymywać implementacji na czas A/B/A2. Sprawdzić stan remote przed pracą; b37a16c to source testowanego kitu, nie gwarancja aktualnego HEAD.

## 5. 10-effect — jedyna aktywna walidacja

A rozpoczęte 02.12 08:17 UTC; zakończenie A odłożone decyzją właściciela 03.12. Brak potwierdzenia B, A2 lub rollbacku. Upływ czasu nie oznacza zakończenia. Przed przejściem dalej odczytać rzeczywisty stan polityk. Zachować używany kit i warunki eksperymentu.

| Parametr | Wartość |
|---|---|
| Target | Microsoft.GamingServices_8wekyb3d8bbwe, wersja bazowa 39.119.25001.0 |
| Control | Microsoft.GamingApp_8wekyb3d8bbwe, wersja bazowa 2701.1001.31.0 |
| Globalne AutoDownload | 4 przez cały eksperyment; po zakończeniu przywrócić 2 |
| Aktywny globalny journal | `bedbd6ff-ce89-4a16-b489-318767630bea` |
| Początek zakresu eventów A | 2026-12-02T08:16:34.0086396+00:00 |

A: target/control DoNotUpdate=0/0; B: 1/0; A2: 0/0. W B zachować osobny SYSTEM journal i odtworzyć przed A2. CSP weryfikować jako SYSTEM, globalną politykę jako administrator. Po A2 lub przerwaniu obowiązkowy rollback aktywnego globalnego journalu (dry-run, restore, readback 2/2), oba PFN 0. Nie używać starszego journalu. Szczegółowy przebieg Observe i archiwa dowodowe pozostają w poprzednich raportach.

Warunek PASS: rzeczywista porównywalna okazja automatycznej aktualizacji, wiarygodne źródło operacji, niezależne wersje i logi. Brak okazji = PENDING. Nie wymuszać operacji na target/control ani współdzielonych zależnościach. Nie zmieniać usług, polityk ani Reserved Storage w trakcie obserwacji.

Odstępstwa 03.12: próba Power Users i nowe sesje, trzy skany WU przez scheduler, tymczasowa rejestracja powiadomień (usunięta), zalecone tymczasowe włączenie WpnService (stan po próbie niepotwierdzony), izolowany test JSON/cache, odczyt i plan DISM bez zmian. Brak dowodu zmiany target/control lub ich polityk. Uwzględnić przy ocenie porównywalności; nie restartować A automatycznie. Przed kolejnym oknem potwierdzić stan WpnService i polityk.

## 6. Odroczona kolejka natywna

| Warunek | Próba |
|---|---|
| Po A/B/A2 i odtworzeniu stanu | FIX-09 apply/read-back/rollback; FIX-10 offline; diagnostyka DCAT |
| Po poprawionym buildzie | FIX-01 walidator, FIX-07 F3, FIX-13 toast i aktywacja, FIX-17 mysz |
| Gdy pojawi się kandydat | 10-uninstall (poprzednio WU 0/12, MU 0/17 Uninstallable) |

Żadna z powyższych prób nie jest obecnie aktywna. Nie powtarzać zaliczonych FIX-02–06/08/11/12/14–16, R1, native settings ani odczytu/planu FIX-09 bez konkretnej regresji. Stage 11 dopiero po decyzji właściciela.

## 7. Zintegrowana macierz 42 scenariuszy

Kolejność i historyczne dowody z r7; cztery przejścia r3, uzupełnienia bieżących prób. Mianownik bez zmian.

| ID | Faza | Status | Dowód / warunek |
|---|---|---|---|
| `10-cli` | Contracts | PASS | 4 role; JSON, exit, stderr, dry-run, odmowa bez potwierdzenia. |
| `10-history` | History | PASS | 178/178 wpisów, wielozbiór i unikalne ID wierszy. |
| `10-source` | Sources | PASS | Rejestracja/usunięcie MU, odtworzenie początkowej listy i domyślnego AU. |
| `10-cab` | Cab | PASS | 16 ofert, SHA, tymczasowe źródło i cleanup. |
| `10-legacy` | Legacy | PASS (historyczny) | Legacy usunięte; następca 10-native-settings PASS 9/9, osobny retest. |
| `10-tools` | Legacy | PASS | Native tools.v1.json potwierdzone ponownie na b37a16c. |
| `10-hooks` | Interactive | PASS | Native tłumaczenia i automatyczne OnStart/OnClose potwierdzone. |
| `10-schedule` | Scheduler | PASS | FIX-12: naturalny trigger, GUI host, brak nowego okna, exit 0, cleanup. |
| `10-notice` | Interactive | FAIL | Trzy raporty notification.failed / 0x80070490, FIX-13 OPEN, aktywacja PENDING. |
| `10-pair` | Interactive | PASS (ręczny) | Sterownik Intel, CLI/TUI, Enter, F5, F8; zgodny ID i źródło. |
| `10-account` | Contracts | PASS | Cztery role, rzeczywisty token, blokada niewłaściwego SID. |
| `10-ordinary` | Transfer | PASS | Dwa pobrania z `cachedBefore=false` do `cachedAfter=true`, bez force/install. |
| `10-renew` | Renew | PASS | Dolby Access r1: extended_expiry, ten sam host i fingerprint, native success. |
| `10-expired` | Renew | PASS | Wcześniej wygasły zasób Dolby ponownie ważny; historyczny FAIL VCLibs zachowany. |
| `13-r1-resource-metadata` | R1 (portable regression, nowy build) | PASS | r3: deterministyczny fixture, produkcyjna projekcja i serializacja. |
| `10-cache-probe` | Export | PASS | Zapis/flush/delete staging działa, rozdzielona faza dostawcy. |
| `10-export` | Export | PASS | Elewowany iGom, exact Dolby r1, WinVerifyTrust=0, verified receipt i SHA-256; historyczne FAIL zachowane, FIX-15. |
| `10-reuse` | Archive | PASS | `reused=true`, niezmieniony receipt i payload; weryfikacja natywnego trust i SHA. |
| `10-content-conflict` | Archive | PASS | Exit 5 `archive_conflict`; oryginał i konfliktowa prywatna kopia zachowane. |
| `10-cancel-completed` | Interactive | PASS | r3: Realtek sukces, ScreenPadMaster native orcAborted 0x8024000B, oba wyniki, exit 130. |
| `10-wua-install` | Install | PASS | Framework/Runtime .NET Native 1.6, native success i observed installed. |
| `10-classic-install` | Classic | PASS (korekta) | KB2267602, WUA oraz Defender event 2000; skrypt zgłosił FAIL. |
| `10-uninstall` | Uninstall | PENDING | WU 0/12, MU 0/17 Uninstallable, brak okazji. |
| `10-deploy` | Deploy | PASS | r3: Terminal Canary bundle/main z UI.Xaml.2.8, PowerShell Preview. |
| `10-dep-file` | Dependency | PASS | Exit 4, `dependency_file_missing`, `deploymentStarted=false`. |
| `10-dep-resolution` | Resolution | PASS | r3: DevHome BlockMap true, native 0x80073CF3, brak WindowsAppRuntime.1.5. |
| `10-disk` | Failure | PASS | r3: destination.prepare, disk_full, null HRESULT przy 0 B, cleanup PASS; kryterium do aktualizacji. |
| `10-network` | Failure | FAIL | Historyczny 0x80240022 / 0x80D03805, wua_failed; FIX-10 retest po A/B/A2. |
| `10-service` | Failure | PASS | Wyłączony wuauserv; 0x80070422, service_unavailable/4, settings exit 0, stan usług odtworzony. |
| `10-effect` | Observe | PENDING | A od 02.12 08:17 UTC; brak potwierdzenia B/A2/rollback. Jedyna aktywna walidacja. |
| `10-scm` | Interactive | PASS (ręczny) | Rzeczywista odmowa SCM: Win32 5, mapped 0x80070005, reported 0x80004005; dry-run i rollback exit 0, historyczny błąd zachowany. |
| `10-kill-apply-intent` | PolicyFault | PASS | Rzeczywiste zakończenie procesu i odzyskanie journalu. |
| `10-kill-apply-provider` | PolicyFault | PASS | Jak wyżej, bariera provider. |
| `10-kill-apply-readback` | PolicyFault | PASS | Jak wyżej, bariera readback. |
| `10-kill-restore-intent` | PolicyFault | PASS | Rzeczywiste zakończenie procesu restore i odzyskanie. |
| `10-kill-restore-provider` | PolicyFault | PASS | Jak wyżej, bariera provider. |
| `10-kill-restore-readback` | PolicyFault | PASS | Jak wyżej, bariera readback. |
| `10-busy` | PolicyFault | PASS | Konkurencyjny proces zwrócił busy/6, brak dodatkowych zapisów. |
| `10-sharing` | PolicyFault | PASS | Dwa wstrzyknięte 0x80070020, odzyskanie markera. |
| `10-recover-marker` | PolicyFault | PASS | Osobny recovery po GUID, provider Absent, journal restored. |
| `10-classic-manual` | ManualClassic | PASS (korekta) | EXE exit 0, wersja Defendera 1.463.558.0 → 1.463.568.0; dwa eventy 2000; surowy FAIL kryterium Installed. FIX-01/14. |
| `10-driver` | Interactive | PASS (ręczny) | WUA/CIM/CLI zgodne; Hidden zachowany. |

## 8. Zakres i ograniczenia

Checkpoint konsoliduje wcześniejsze raporty r7/r3 oraz wyniki właściciela z 03.12; nie jest nowym audytem CI, ZIP ani natywnym testem agenta. Historia FAIL pozostaje w poprzednich raportach. Nie zmieniano repozytorium. Przyczyna toast FAIL nieustalona, końcowy stan WPN i cleanup konta Power Users niepotwierdzone. Macierz 42 bez zmian; native settings jako osobny zaliczony retest.

**RESUME: 38 PASS / 2 FAIL / 2 PENDING; native settings 9/9; tylko 10-effect aktywne. Kontynuować implementację.**
