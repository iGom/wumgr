# WuMgr — Stage 10: raport postępu walidacji

**Rewizja 7 — stan na 2 grudnia 2026, po zaliczeniu eksportu, reuse, konfliktu i retestu braku miejsca oraz zatwierdzeniu zawężonego FIX-11 i FIX-15.**
Status etapu: **OPEN — częściowa walidacja, bez odbioru końcowego.**

## 1. Podsumowanie

| Wynik | Liczba | Udział |
|---|---:|---:|
| PASS (ocena zintegrowana) | 34 | 81,0% |
| FAIL | 4 | 9,5% |
| PENDING | 4 | 9,5% |
| Razem | 42 | 100% |

38/42 scenariuszy ma rozstrzygnięty wynik (90,5%); cztery FAIL i cztery PENDING. Stage 10 pozostaje OPEN, Stage 11 niezatwierdzony. FIX-01–15 zatwierdzone, w tym rozszerzenie FIX-01, zawężenie FIX-11 i nowy FIX-15. Żadnej poprawki nie wdrożono w testowanym buildzie.

**Zmiana od r6 (30/6/6):** `10-export` FAIL → PASS; `10-reuse` i `10-content-conflict` PENDING → PASS; `10-disk` FAIL → PASS. Natywne COM oraz WuMgr w elewowanym kontekście potwierdziły poprawny eksport. Pierwotne odmowy przy braku elewacji pozostają dowodami dla FIX-15. FIX-11 zawężono do preflightu i cleanup; natywna klasyfikacja disk_full działa. Okno A `10-effect` trwa, z odnotowanym odstępstwem; `AutoDownload=4` tymczasowo aktywne, rollback do 2 obowiązkowy. Pozostałe cztery FAIL: deployment bundle, BlockMap, klasyfikacja DO i powiadomienia.

### Jak liczony jest wynik

W r7 ponownie odczytano `manual.json` wszystkich 41 dostępnych ZIP-ów Stage 10, sprawdzono 594 wpisy CRC i zgodność source; SHA-256 indeksu zweryfikowano. Najnowsze surowe wyniki 35 unikalnych ID: 28 PASS, 5 FAIL, 2 PENDING; 7 ID bez wpisu w manual.json. Ręczne PASS: `10-hooks`, `10-driver`, `10-pair`, `10-scm`; korekty dwóch surowych FAIL: `10-classic-install`, `10-classic-manual` → PASS; ręczny FAIL `10-notice`. Łącznie 34/4/4. Oryginalne wyniki zachowano; ręczna ocena nie zmienia walidatora.

PASS dotyczy konkretnego przypadku; nie oznacza braku regresji w całym komponencie. PENDING oznacza niespełniony warunek lub brak okazji, nie pominięcie. FAIL oznacza niespełnienie kryterium. Mianownik 42 bez zmian.

## 2. Testowany checkpoint

| Pole | Wartość |
|---|---|
| Repozytorium | `iGom/wumgr` |
| Gałąź | `feature/stage-10` |
| Source commit | `aee06dd40579a7327262364909faaf4167614559` |
| Checkpoint walidacyjny | `ade3398beb486dab06b83f0ce2a62fc94fbc4407` |
| GitHub Actions | [46672539078](https://github.com/iGom/wumgr/actions/runs/46672539078) |
| Artefakt | [15501901089](https://github.com/iGom/wumgr/actions/runs/46672539078/artifacts/15501901089) |
| Wewnętrzny ZIP — SHA-256 (wcześniej zweryfikowany) | `65f5dec816ee3cc090343ee6ec6d2e50da7e85fdd7b6434164b4bcd197420edf` |
| Build/portable unit tests (wcześniejsza walidacja CI) | 0 błędów, 0 ostrzeżeń, 100/100 PASS |
| System właściciela | Windows 11 IoT Enterprise LTSC 2024, x64, build 26300.10075 |
| SDK / PowerShell | .NET SDK 11.0.100 / PS 7.7.0 |
| Woluminy | C: ReFS; X: NTFS (porównanie eksportu); T: NTFS (izolowany test braku miejsca) |
| Reserved Storage | Disabled (DISM); FSUTIL: No storage reserve area(s) found. |
| Konta | XboxTest StandardUser (SID końcówka -1003), iGom Filtered/ElevatedAdministrator (-1001), SYSTEM (S-1-5-18) |

Źródło i checkpoint to różne commity. Raport dotyczy binariów z powyższego source commit, nie przyszłego builda naprawczego. Nie uruchamiano WuMgr ani natywnych testów Windows po stronie agenta.

Dokumentacja: [MATRIX.md](https://github.com/iGom/wumgr/blob/ade3398beb486dab06b83f0ce2a62fc94fbc4407/build/stage-10/MATRIX.md) · [scenarios.json](https://github.com/iGom/wumgr/blob/ade3398beb486dab06b83f0ce2a62fc94fbc4407/build/stage-10/scenarios.json) · [MANUAL.md](https://github.com/iGom/wumgr/blob/ade3398beb486dab06b83f0ce2a62fc94fbc4407/build/stage-10/MANUAL.md).

## 3. Pełna macierz — 42 przypadki

Kolejność odpowiada oryginalnemu `scenarios.json`. Dowody archiwalne z pełnymi nazwami podano w dodatku A. Ręczne obserwacje pochodzą z wyników dostarczonych w rozmowie.

| ID | Faza | Status | Wynik / warunek dalszej próby |
|---|---|---|---|
| `10-cli` | Contracts | PASS | 4 role; JSON, exit, stderr, dry-run, odmowa bez potwierdzenia. |
| `10-history` | History | PASS | 178/178 wpisów, wielozbiór i unikalne ID wierszy. |
| `10-source` | Sources | PASS | Rejestracja/usunięcie MU, odtworzenie początkowej listy i domyślnego AU. |
| `10-cab` | Cab | PASS | 16 ofert, SHA, tymczasowe źródło i cleanup. |
| `10-legacy` | Legacy | PASS | Import ustawień, cache, reguły i kolory; funkcja przeznaczona do usunięcia w zakresie zgodności legacy. |
| `10-tools` | Legacy | PASS | Narzędzie z właściwym katalogiem/kontem; zachować funkcjonalność natywną. |
| `10-hooks` | Interactive | PASS (ręczny) | Tłumaczenia/cache; znaczniki OnStart/OnClose. |
| `10-schedule` | Scheduler | PASS | Naturalny trigger LUA, job zapisany, pending=1, cleanup. |
| `10-notice` | Interactive | FAIL (ręczny) | Dwa joby pending=1, brak widocznego powiadomienia z WPN OFF i ON; FIX-12/13. |
| `10-pair` | Interactive | PASS (ręczny) | Sterownik Intel, CLI/TUI, Enter, F5, F8; zgodny ID i źródło. |
| `10-account` | Contracts | PASS | Cztery role, rzeczywisty token, blokada niewłaściwego SID. |
| `10-ordinary` | Transfer | PASS | Dwa pobrania z `cachedBefore=false` do `cachedAfter=true`, bez force/install. |
| `10-renew` | Renew | PASS | Dolby Access r1: extended_expiry, ten sam host i fingerprint, native success. |
| `10-expired` | Renew | PASS | Wcześniej wygasły zasób Dolby ponownie ważny; historyczny FAIL VCLibs zachowany. |
| `13-r1-resource-metadata` | R1 (portable regression, nowy build) | PENDING | Zatwierdzony deterministyczny fixture z historycznego WUA; oczekuje implementacji i wykonania testu produkcyjnego kodu. Live R1 zachowany jako dodatkowa obserwacja. |
| `10-cache-probe` | Export | PASS | Zapis/flush/delete staging działa, rozdzielona faza dostawcy. |
| `10-export` | Export | PASS | Elewowany iGom, exact Dolby r1, WinVerifyTrust=0, verified receipt i SHA-256; historyczne FAIL zachowane, FIX-15. |
| `10-reuse` | Archive | PASS | `reused=true`, niezmieniony receipt i payload; weryfikacja natywnego trust i SHA. |
| `10-content-conflict` | Archive | PASS | Exit 5 `archive_conflict`; oryginał i konfliktowa prywatna kopia zachowane. |
| `10-cancel-completed` | Interactive | PENDING | Trzy próby; zachowanie pierwszego wyniku i niezależny cache potwierdzone, natywne anulowanie drugiego transferu niepotwierdzone. Retest po FIX-04/05. |
| `10-wua-install` | Install | PASS | Framework/Runtime .NET Native 1.6, native success i observed installed. |
| `10-classic-install` | Classic | PASS (korekta) | KB2267602, WUA oraz Defender event 2000; skrypt zgłosił FAIL. |
| `10-uninstall` | Uninstall | PENDING | Brak zainstalowanej oferty z flagą Uninstallable. |
| `10-deploy` | Deploy | FAIL | Natywny sukces; WuMgr błędnie nie potwierdza wersji bundle. |
| `10-dep-file` | Dependency | PASS | Exit 4, `dependency_file_missing`, `deploymentStarted=false`. |
| `10-dep-resolution` | Resolution | FAIL | BlockMap false negative; właściwy natywny test zależności nie rozpoczęty. |
| `10-disk` | Failure | PASS | Elewowany iGom, T: NTFS 0 B; natywny 0x80070070 / disk_full, brak receipt, settings exit 0. Cleanup T: potwierdzony; FIX-11 zawężony. |
| `10-network` | Failure | FAIL | Native orcFailed, overall 0x80240022 / item 0x80D03805, wua_failed zamiast network_error; FIX-10. |
| `10-service` | Failure | PASS | Wyłączony wuauserv; 0x80070422, service_unavailable/4, settings exit 0, stan usług odtworzony. |
| `10-effect` | Observe | PENDING | Okno A w toku od 02.12 08:17 UTC; jeden pomiar pośredni; rollback globalnego journalu obowiązkowy. |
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

## 4. Co już działa — najważniejsze dowody

### 4.1. Kontrakty, historia i źródła

- Contracts: cztery role; syntax exit 2, dry-run exit 0, brak potwierdzenia exit 2, niedopasowany SID exit 3; ustawienie kontrolne bez zmian. Każda rola ma odrębne archiwum.
- History: 178 wierszy WUA i WuMgr (porównanie wielozbioru, nie tylko GUID), 178 unikalnych row ID. Powtarzające się zdarzenia nie są scalane.
- Sources: Microsoft Update `7971f918-a847-4430-9279-4a52d1efe18d` zarejestrowany/usunięty w próbie; właściciel odtworzył pierwotną rejestrację. Lista czterech usług i domyślne AU wróciły do stanu wyjściowego.
- CAB: 16 ofert, tymczasowy service `4b89d3fe-57fd-41b2-a9df-90689a19387e` zarejestrowany i usunięty. SHA-256 `dc92a1c6285eab68d76360d4de4447e1f8b88241e196db7b9f8404a4e68e3518`. Następny skan zwykłego źródła zakończony pomyślnie.

### 4.2. Polityki i odporność na przerwanie

Osiem przypadków PolicyFault + osobny recovery marker: **9/9 PASS**. Sześć rzeczywistych zakończeń procesów potomnych w kontrolowanych barierach apply/restore. Testowane są izolowane markery LocalGPO i mechanizmy journalu, a nie wszystkie możliwe awarie każdego dostawcy. Wstrzyknięcie sharing violation jest celowe; nie jest dowodem naturalnego wystąpienia tej awarii na wszystkich politykach.

Recovery `307815d2-5530-4302-8a75-088df982bebf`: prepared/writing, before Absent, desired 1, następnie provider 1 i odzyskanie do Absent, journal restored. Właściciel zasymulował utratę kontrolera przez brak automatycznego cleanup, nie rzeczywiste zakończenie procesu kontrolera. Nie mylić z sześcioma testami realnego zakończenia workera.

### 4.3. Tools, hooki i harmonogram

Legacy fixture i narzędzia zaliczone. Ręcznie potwierdzono tłumaczenie/kolory oraz `start.marker` 15:39:01 UTC i `close.marker` 15:41:56 UTC. Nie usuwać funkcjonalności Tools i hooków podczas usuwania zgodności z legacy.

Naturalne wykonanie zadania w trybie InteractiveToken po zamknięciu TUI: job `20261201T1817284153105-08fcf2823973430a9a052dd9fed3d144`, pending=1. Cleanup testowego zadania PASS. Powiadomienie jest odrębnym scenariuszem: FAIL w r4, szczegóły w §5.4. Harmonogram pozostaje PASS.

### 4.4. Pobieranie DCAT/WUA

Wszystkie poniższe Content liście mają rewizję 1, source Store Prod `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, scope CurrentUserOnly, XboxTest. Bez publikowania query credentials URL.

| Oferta | UpdateID | Cache przed → po | Rezultat |
|---|---|---|---|
| Gaming Services | `5a685e7c-03d5-4392-a762-59c44ad17e54` | true → true | Native success, pierwsza próba nie wystarczyła do PASS |
| VCLibs 140.00 | `addca3d4-7d1c-4b6e-b9d4-95ba502f65de` | false → true | PASS |
| Dolby Access | `87264ac4-be90-421c-a4b0-d411d764ced0` | false → true | PASS |

W każdej próbie ordinary `forced=false`, native overall/item orcSucceeded, HRESULT 0. Nie zlecono instalacji. VCLibs i Dolby były już zainstalowane, lecz treść nie była cached. To ważne rozróżnienie.

### 4.5. Instalacja WUA aplikacji

Dwie oferty, oba przypadki PASS (liczone jako jeden scenariusz `10-wua-install`):

| Pakiet | UpdateID r1 | Wersja potwierdzona niezależnie |
|---|---|---|
| Microsoft.NET.Native.Framework.1.6 | `a9d2ed58-8b65-4330-bd24-a5bbaba2c1b2` | 1.6.27413.0 |
| Microsoft.NET.Native.Runtime.1.6 | `bf3c3eea-1548-4942-9880-c5764a8816ef` | 1.6.24903.0 |

Native overall/item success, installedBefore false → installedAfter true, cache true, brak restartu. `Get-AppxPackage` potwierdził x64 i x86, Status Ok. Historia w tej próbie była pusta; nie dopisywać fikcyjnego powiązania z historią.

### 4.6. Klasyczna instalacja Defendera — korekta wyniku

KB2267602, UpdateID `5e4614da-57b3-451b-892f-62b7a0cacd3f`, revision 200, source Windows Update, iGom elevated. WuMgr exit 0, per-item Succeeded, HRESULT 0, brak restartu. Niezależna historia WUA Installation, client WuMgr, ResultCode 2, HRESULT 0.

Walidator zapisał `Installed-state transition missing.` i FAIL. Jednak Defender Operational ID 2000 o 20:03:40 UTC potwierdza zmianę AntiVirus i AntiSpyware z `1.463.548.0` na `1.463.558.0` (Delta), dla tego samego konta. Windows Security pokazuje Last update 20:03; ponowny skan nie ma pending. Real-time protection ponownie włączona, AMService/Antivirus/RealTimeProtection True.

**Ocena:** PASS funkcjonalny, false negative skryptu. Zachować oryginał i poprawić kryterium wyłącznie dla właściwie zidentyfikowanych aktualizacji sygnatur; wymagane dokładne native/history oraz potwierdzenie wersji/czasu. Nie usuwać wymagania installed-state dla zwykłych KB.

### 4.7. Sterowniki i CLI/TUI

Intel Display 31.0.101.3251, UpdateID `f957a326-a7bd-43e4-aa69-9d5480999e4c` r1, Windows Update, Default, XboxTest. WUA/CIM/CLI:

- Wersja zainstalowana `32.0.101.7092`; oferowana `31.0.101.3251` (z tytułu WUA).
- WUA HardwareID `pci\ven_8086&dev_46a6&subsys_11dd1043`; CIM ten sam z sufiksem `&REV_0C`.
- DriverDate 2022-07-15; data oferty 2022-11-13; producent Intel Corporation.
- Enter pokazuje te same szczegóły co `drivers show`; F5/F8 exit 0, trzy Hidden (dwa Apple USB i Intel), 15 rekordów całego skanu, 0 pending.

Ręczny `10-pair` PASS według alternatywnego scenariusza Drivers opisanego w MATRIX.md; nie zastępuje osobnego testu archive reuse/conflict. Dowody: `drivers-cim.json`, `image(20261201-202443).png`, JSON CLI/TUI/F8 w rozmowie. Typ hosta dla tej konkretnej próby nie został niezależnie utrwalony w odrębnym raporcie.

### 4.8. Brakujący plik zależności

Gaming Services 39.119.20001.0, oryginalny bundle `b2b26bce-e375-489a-81dd-76bfd58c0357.appxbundle`, 205431552 B. Weryfikacja main PASS; brakująca ścieżka zależności: exit 4, `dependency_file_missing`, phase `open_dependency`, 0x80070003, `deploymentStarted=false`. Rejestracja GS 39.119.25001.0 niezmieniona. Nie wykonano downgrade.

### 4.9. Anulowanie operacji zbiorczej — częściowe potwierdzenie (1 grudnia, po 21:00 UTC)

Katalog po skanie: 28 roots, 100 nodes, 101 edges; 33 Content (23 uncached, 10 cached). Wszystkie wybrane rewizje r1, Store Prod, CurrentUserOnly, XboxTest -1003, sesja 14. Ręczne dowody: JSON F8 i niezależne odczyty cache dostarczone w rozmowie; nie są nowymi ZIP-ami walidatora.

| Próba | Pierwszy element | Drugi element | Ocena |
|---|---|---|---|
| Wstępna (nie jest próbą anulowania) | `482e4ca7-8753-41da-80c9-383723c15bde` — niewłaściwy węzeł | brak | exit 2 `invalid_arguments`, wymagany exact Content leaf; prawidłowa odmowa |
| 1 | VCLibs 110 `2ea3a7eb-cab9-4f3b-879e-709dc89cab40` — native overall/item orcSucceeded, HRESULT 0; anulowany reread, item exit 130 | nie rozpoczęto | PENDING, zbiorczy 130 |
| 2 | VCLibs 110 `7ed25847-5029-4f06-8eef-cea42003bb6a` — exit 0, cachedBefore=false, cachedAfter=true, native success | DesktopAppInstaller `0d56c0d9-12a0-4ec3-a577-fda635890009` — native success, exit 130 (anulowany reread) | PENDING, zbiorczy 130; niezależny odczyt local DCAT potwierdził Downloaded=True dla obu |
| 3 | VCLibs 120 `0f33a6ef-f586-47cb-a5e9-9ed0c21adc2e` — exit 0, cachedBefore=false, cachedAfter=true, native success | WindowsAppRuntime.2 `13044ac6-5280-4bd0-bd65-5caea98bb77e` — exit 130, data=null | PENDING, zbiorczy 130; brak dowodu, czy rozpoczęto natywny download i uzyskano orcAborted; niezależny cache tej konkretnej pary jeszcze nieodczytany |

W próbach 2 i 3 pierwsza pozycja zachowała pełny wynik sukcesu. Próba 2 ma niezależne potwierdzenie cache pierwszego elementu; nie potwierdza natywnego abort drugiego. Próba 3 nie identyfikuje fazy anulowania. Nie zaliczać pełnego `10-cancel-completed` na tej podstawie. Zwykły transfer VCLibs 110 (próba 2) odnowił wygasły URL 25.11 13:45:24 → 01.12 21:25:26 UTC, VCLibs 120 (próba 3) 25.11 13:44:56 → 01.12 21:40:49 UTC, w obu przypadkach identyczny resource ID, host i pathFingerprint, forced=false. Nie jest to odrębny Renew.

Właściciel zgłosił, że nie da się jednoznacznie rozpoznać fazy download: TUI pokazuje Resolving, paski i stale 1/1. Powtórzyć scenariusz po FIX-04/05 albo wcześniej, jeżeli da się niezależnie potwierdzić aktywny natywny transfer. Nie powtarzać w ciemno na kolejnych pakietach. Zachować wcześniejsze dowody; status PENDING, nie FAIL ani PASS.

Do selekcji kandydatów: `apps search --scope current --json` zwraca tablicę ofert, `apps list --cached` rejestracje AppX, a `apps graph --scope current --cached --raw --json` graf w `data.nodes`. Filtr `role=Content`, `metadata.downloaded=false`. W TUI: Ctrl+D z fokusem tabeli, F6 → Browse all WUA roots (raw graph) → CurrentUserOnly → Install → Bundle → dokładny Content → Select this revision for operations. Esc, powtórzyć dla drugiego, F6 → Selected application records potwierdzić oba ID, F6 → Download selected content. Nie wybierać rootów ani bundle. Na pytanie o licencję nie akceptować nowych warunków bez decyzji właściciela.

### 4.10. SCM — `10-scm` PASS (1 grudnia 2026)

Kontekst: iGom ElevatedAdministrator, SID końcówka -1001, session 14, elevation Full. Odczyt bazowy i plan exit 0. Journal `4e85d2ca-f8ce-468a-990d-f6d4f470e735`, utworzony 21:52:48.9121701 UTC.

| Usługa | Przed (CIM) | Po apply (CIM) | Po restore (CIM) |
|---|---|---|---|
| UsoSvc | Auto / Running | Disabled / Stopped | Auto / Running |
| WaaSMedicSvc | Manual / Stopped | Manual / Stopped | Manual / Running |
| wuauserv | Manual / Running | Manual / Running | Manual / Stopped |

Plan obejmował tylko UsoSvc i WaaSMedicSvc. Apply exit 5 `partial`, journal `incomplete`. Dwa kroki UsoSvc `applied`, WaaSMedicSvc Status `unchanged`, StartType `writing` z `lastOutcome=failed`, odczyt 3 (Manual), żądane 4. Nie zmieniano ACL. Zapis błędu 21:52:49.2420344 UTC: `operation=apply`, `phase=provider`, `code=access_denied`, `win32=5`, `hResult=-2147024891` (0x80070005), `reportedHResult=-2147467259` (0x80004005), `message=Access is denied.` Zgodność WuMgr i CIM potwierdzona.

Dry-run restore exit 0, trzy kroki, wszystkie `conflict=false`; dla WaaSMedicSvc aktualny StartType już równy wartości przed zmianą (3), bez konieczności wymuszenia zapisu. Restore exit 0, journal `restored`, updated 21:57:21.1438682 UTC; `lastOperation=restore`, `lastOutcome=restored`, bieżące `hResult/error=null` dla przywróconych kroków, historyczne `failures` zachowane w całości. WaaSMedicSvc Status pozostał w journalu `unchanged`. Niezależny odczyt potwierdza przywrócenie wszystkich StartMode i stanu UsoSvc. Bieżące stany WaaSMedicSvc i wuauserv zmieniły się między pomiarami; przyczyna nieustalona, nie jest to dowód zmiany ich konfiguracji przez rollback. Rozróżniać runtime od StartMode. Nie ma podstaw do przypisywania odmowy SCM do ReFS/Reserved Storage.

Dowód: ręczne JSON context/get/plan/apply/restore dry-run/restore i trzy tabele CIM przekazane przez właściciela w rozmowie. Nie powstał dodatkowy ZIP; zachować te dowody w scalonym odbiorze. PASS zgodny z kryterium MATRIX.md, bez ponawiania Stage 09.

### 4.11. Renew — `10-renew` i `10-expired` PASS (02.12)

Archiwum `results-stage10-Renew-20261202-083106-002-550799.zip`, XboxTest StandardUser, sesja 18, start 08:31:06 UTC. Dolby Access PFN `DolbyLaboratories.DolbyAccess_rz1tebttyb220`, content `87264ac4-be90-421c-a4b0-d411d764ced0` r1, źródło `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, CurrentUserOnly, SID -1003. Odczyt `apps urls` przed próbą potwierdzał wygasły URL. `renew.stdout.json`: exit 0, forced true, installed/cached przed i po true, overall/item orcSucceeded, oba HRESULT 0, reboot false, issues []. Ten sam zasób `626e3527-1b3a-49b6-bd17-801b241d94a5`, host `tlu.dl.delivery.mp.microsoft.com`, fingerprint `8c35b074a8529fe9e384c9ad21c4211638893dde83f26c610c08484196ed7195`, Unknown, delta false. Expiry 2026-12-01 19:21:58 → 2026-12-02 09:04:20 UTC (+13 h 42 min 22 s); klasyfikacja `extended_expiry`. Drugi zasób bez expiry pozostał niezmieniony. `manual.json`: oba PASS. To dowód odnowienia metadanych WUA, nie niezależnego HTTP GET podpisanego URL; URL nie ujawniono. Nie powtarzać bez przyczyny. Operacja dotyczyła Dolby, nie testowanych PFN w oknie A.

### 4.12. Klasyczna ręczna instalacja — `10-classic-manual` PASS (korekta, 02.12)

Źródło WU `9482f4b4-e343-43b6-b170-9a65bc822c77`, Default, SID -1001, iGom ElevatedAdministrator, sesja 18, ReFS. KB2267602, sygnatury początkowe AV/AS 1.463.558.0, czas wersji 01.12 10:27:48; LongPathsEnabled=1.

| Próba UTC / ZIP (końcówka) | Tożsamość r200 / wersja | Workspace / wynik |
|---|---|---|
| 08:54:34 `843-8f9415` | `1eec051d-0cad-4566-b845-beb76211a273` / 1.463.566.0 | Domyślny długi workspace, download exit 0; install exit 1 `operation_failed`, HRESULT 0x80004005, brak kodu procesu, „The system cannot find the file specified.” |
| 09:00:24 `218-1d3bfa` | Ta sama oferta | `C:\W10M-090022`, lokalny odczyt oferty OK, download exit 4 unavailable/Skipped: A current scan of the same source, revision and user is required. Brak katalogu packages. |
| 09:05:23 `335-6f0549` | `ab436cca-b10e-4f19-ae5f-75279793f3bd` / 1.463.568.0 | `C:\W10M-090521`, download 0, install 0, kod EXE 0, reboot false; rescan 0, brak pending; classic-reference [], surowy FAIL Installed-state transition missing. |

Po próbie 2 świeży online scan potwierdził nową ofertę 1.463.568.0; stary ID nie był już oczekującą ofertą. Nie traktować próby 2 jako retestu MAX_PATH. W próbie 1 istniejący plik `am_delta_patch_1.463.558.0_47780c8f81695b7e552cea427f4ee6807ea11c98.exe` miał 706984 B i długość pełnej ścieżki 295. W próbie 3 `am_delta_patch_1.463.558.0_4b36076986de7187600e3bd6b637f08b65bc33d1.exe` miał 3955112 B i ścieżkę 207. Oba adresy pochodziły z metadanych WUA, HTTP download.windowsupdate.com. Brak dostarczonego wyniku Authenticode; nie deklarować jego weryfikacji. Nie zmieniano LongPathsEnabled.

Niezależny dowód właściciela: dwa zdarzenia Microsoft-Windows-Windows Defender/Operational ID 2000 o 09:05:54 dnia 02.12.2026, AntiSpyware oraz AntiVirus, Current 1.463.568.0, Previous 1.463.558.0, Update Type Delta, User DESKTOP-I83UG73\iGom, silnik przed i po 1.1.26110.3. `Get-MpComputerStatus`: obie wersje 1.463.568.0, LastUpdated 03:27:17 (nie utożsamiać z czasem instalacji). Zrzut `image(20261202-090707).png`: wersja 1.463.568.0, created 03:27, last update 09:05. Razem z kodem procesu 0 i brakiem pending potwierdza funkcjonalny PASS mimo braku wpisu WUA i nieutrzymania rewizji w Installed. Nie edytować surowego FAIL. Właściciel zatwierdził rozszerzenie FIX-01 oraz FIX-14 po odczycie ścieżki i eventów.

**Analiza kodu:** `ManualPackages.cs` przechowuje ready w pamięci, ale `ManagementSession.Mutate` dla `install --manual` najpierw wykonuje ManualDownload w tej samej sesji. Hipoteza utraty ready między procesami nie wyjaśnia próby 1. `ManualPackages.Run` używa ProcessStartInfo, UseShellExecute=false, CreateNoWindow=true. Długa ścieżka i komunikat startu procesu wspierają hipotezę MAX_PATH, lecz zmieniły się również pakiet oraz workspace, więc mechanizmu nie udowodniono na identycznych bajtach. Zachować NativeErrorCode (jeśli dostępny) obok zgłaszanego HRESULT; rozwiązać długie ścieżki bez rezygnacji z tożsamości pakietu, weryfikacji integralności, bezpiecznego cytowania argumentów i izolacji katalogów. Regresja: ten sam zaufany nieszkodliwy plik wykonywalny w ścieżce krótkiej i >260, kod procesu i brak zmiany bajtów; test Windows właściciela. Nie uruchamiać starego delta po aktualizacji sygnatur.

**FIX-01 rozszerzony:** dla WUA zachować natywny sukces, historię dokładnej rewizji, niezależną zmianę sygnatur i brak pending; dla manualnej ścieżki kod procesu, niezależną zmianę wersji/event 2000 i brak pending, bez wymagania WUA History. Nie osłabiać kryteriów innych KB. Weryfikować wersję, nie tylko zniknięcie oferty, uwzględniać supersedence. Retest po poprawkach.

## 5. Rejestr problemów — bieżące i historyczne FAIL

### B1 — `10-export`: historyczne odmowy CopyFromCache, rozstrzygnięte 02.12 (PASS / FIX-15)

| Próba | Cel | Wynik |
|---|---|---|
| GS | C: ReFS | exit 3 / 0x80070005 |
| GS | X: NTFS | exit 3 / 0x80070005 |
| VCLibs po świeżym pobraniu | X: NTFS | exit 3 / 0x80070005 |
| Dolby po świeżym pobraniu | X: NTFS | exit 3 / 0x80070005 |

Każda historyczna próba: `phase=IUpdate.CopyFromCache`, installed/cachedBefore=true, stagingCreated=true, destinationWriteProbe=true, `cacheFileAccess=not_observable`. Katalog zapisywalny, odmowa przy natywnym wywołaniu. Cztery próby StandardUser; nie klasyfikować ich jako awarii ReFS.

**02.12 — niezależna diagnostyka COM:** ta sama oferta Dolby Access `87264ac4-be90-421c-a4b0-d411d764ced0` r1, Store Prod `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, CurrentUserOnly, lokalny search, includeSuperseded, toExtractCabFiles=false, cel X: NTFS. W każdej próbie Search ResultCode=2, Installed/Downloaded=true.

| Konto / SID suffix | Elewacja | COM | Root count |
|---|---|---|---:|
| iGom -1001 | Full | SUCCESS | 28 |
| iGom -1001 | Bez elewacji | 0x80070005 | 18 |
| XboxTest -1003 | Bez elewacji | 0x80070005 | 28 |
| Roro -1002 | Bez elewacji | 0x80070005 | 18 |

Porównanie tego samego SID silnie potwierdza wpływ tokenu/uprawnień w badanym środowisku. Różne root counts nie zmieniają dokładnej tożsamości liścia. Dokumentacja [WUA secured methods](https://learn.microsoft.com/en-us/windows/win32/wua_sdk/secured-methods-and-properties-in-the-wua-api) opisuje także Power Users; nie testowano tej grupy, nie utożsamiać wszystkich odmów z brakiem elewacji. Nie zmieniano ACL ani członkostwa.

Eksport COM: `X:\WU-COM-20261202-094250-857\626e3527-1b3a-49b6-bd17-801b241d94a5.msixbundle`, 79770002 B; przesłany plik SHA-256 `9752cfe1499453e3ef8cfb26bbfd11e2b4fd176a4da8592251f84180646bb5b8` zgodny z późniejszym eksportem WuMgr. Dowody COM pochodzą z rozmowy; nie osobny ZIP walidatora.

**Eksport WuMgr PASS:** `results-stage10-Export-20261202-095541-767-3bdd9c.zip`, 09:55:43 UTC, iGom ElevatedAdministrator -1001, session 18, C: ReFS → X: NTFS. `apps export ... --no-network --yes`, exit 0, `archive.published`, issues=[], reused=false. `archive.v1.json` exact scoped identity, exportedAt 09:55:59.1217623Z; Dolby Access 3.27.12250.0, 5 członków bundle, 79770002 B, SHA-256 jak COM, `verified=true`, WinVerifyTrust=0 (cache-only chain retrieval), internalBlockMap=true; niezależne file length/SHA w walidatorze zgodne. External BlockMap nie dostarczony (null); nie deklarować jego weryfikacji. URL wygasł 09:04:20 UTC; eksport bez sieci i bez renew. `10-cache-probe` również PASS.

**Archive PASS:** `results-stage10-Archive-20261202-095852-228-82dffd.zip`, ten sam SID i exact offer; root `X:\WuMgr-Archive-Admin-20261202-095539`. Reuse exit 0, reused=true, receipt i payload zweryfikowane, receipt SHA-256 `ae4757736348aff37d858d60b97ffaac999eb989e9985a02cef007924559355a`, timestamp bez zmian. Conflict exit 5 `archive_conflict`, phase `archive.publish`, komunikat `Existing archive bytes conflict with the verified export.`; oryginalny SHA-256 i 2-bajtowa prywatna kopia zachowane. Oba scenariusze PASS. Nie usuwać oryginalnego archive root.

**FIX-15 zatwierdzony przez właściciela:** preflight wymaga odpowiednich uprawnień do CopyFromCache, jawne `elevation_required` przy potwierdzonym braku uprawnień, zachować rzeczywiste `access_denied` dla innych odmów. CLI/TUI informują przed operacją; nie elewować całej aplikacji automatycznie i nie zmieniać SID przy CurrentUserOnly (elewacja innym kontem nie jest tym samym kontekstem). Przeglądanie i zwykłe pobieranie nadal bez admina. Testy StandardUser, FilteredAdministrator, ElevatedAdministrator, odmowa po elewacji i mismatch SID. Uwzględnić dokumentowane role WUA, bez nieudowodnionego założenia, że wyłącznie admin ma dostęp. Eksport działa, nie przebudowywać jego mechanizmu bez potrzeby.

### B2 — historyczny FAIL `10-expired` i PENDING `10-renew` (oba obecnie PASS)

| Próba | Expiry przed → po (UTC) | Obserwacja |
|---|---|---|
| GS ordinary | 01.12 14:43:23 → 19:41:22 | Ten sam resource i path fingerprint |
| GS Renew | 01.12 19:41:22 → 19:41:22 | `still_valid_same_expiry` |
| VCLibs ordinary | 01.12 11:41:18 → 18:54:52 | Ten sam resource i path fingerprint |
| Dolby ordinary | 30.11 13:00:24 → 01.12 19:21:58 | Ten sam resource i path fingerprint |
| VCLibs Renew 19:31 | 01.12 18:54:52 → 18:54:52 | `unconfirmed`, exit 5 |

VCLibs resource `9683459a-02fa-4bd6-9ae6-af8ddfbeef35`; Renew forced=true, native overall/item success HRESULT 0, cache pozostał true. Komunikat `No currently valid candidate URL with measurable expiry.` Nie wykazano wymaganej pary wygasły→ważny w **oddzielnym poleceniu Renew**, choć zwykłe pobieranie odświeżyło metadane. Nie dowodzi to ani ogólnej awarii odnowienia CDN, ani błędu backendu; wymagana diagnostyka cyklu cache/dostawcy i ewentualny kontrolowany retest. Nie zamieniać sukcesu transferu na PASS Renew.

**Rozstrzygnięcie 02.12 — oba PASS:** zob. §4.11. Poprzednie niepowodzenie VCLibs zachowano; przyczyna różnicy zachowania dostawcy pozostaje nieustalona, ale obecna walidacja wykazała osobne skuteczne Renew i nie wymaga nowego FIX.

### B3 — `10-deploy`: błąd potwierdzania rejestracji bundle

Pakiet: Windows Terminal Preview 1.26.3133.0 (bundle 3001.26.3133.0), 24577308 B, SHA-256 `320ad5eda00cff7e38765f6c08f51e5e3f1e4644577eb76d8469401df1d1fc16`. Jawna zależność Microsoft.UI.Xaml.2.8 x64 8.2501.31001.0 (minimum 8.2305.5001.0), SHA-256 `1421dba0b7f1da87e6ad52e17c25d38bcd2159bd7f91c85034cfa837238abaaa`; obydwa pakiety verified=true, trustStatus=0. Wcześniej zarejestrowany XAML x64 8.2511.26001.0 był nowszy, więc nie testowano instalacji brakującego frameworka; testowano jawne przekazanie rzeczywistego pliku zależności.

PackageManager AddPackageAsync sukces, activity `4d744755-8120-0008-c33e-a54e2081dd01`, brak extended/operation error. Rejestracja przed 0, po 2 (niezależny odczyt). WuMgr zwrócił `observed=false`, `registered` tylko pakiet x64, exit 5 `partial`.

Natywny AppX log (604, 855, 400, 478) potwierdza obie tożsamości i sukces po 734 ms:

- `Microsoft.WindowsTerminalPreview_3001.26.3133.0_neutral_~_8wekyb3d8bbwe`
- `Microsoft.WindowsTerminalPreview_1.26.3133.0_x64__8wekyb3d8bbwe`

Stabilny Terminal 1.25.3131.0 pozostał Status Ok. Event 471, 0x5 przy usuwaniu starego GS `installserviceplugin.dll`, jest niezależnym problemem cleanup, nie porażką Terminala.

Kod: [`LocalDeployment.cs`](https://github.com/iGom/wumgr/blob/aee06dd40579a7327262364909faaf4167614559/WuMgr.Core/Applications/LocalDeployment.cs). `FindPackagesForUser("", identity.Family)` nie zwrócił bundle w tym pomiarze; warunek `p.Version == identity.Version` nie może dopasować wersji main do wersji bundle. Naprawa: jawna enumeracja odpowiednich `PackageTypes` (Bundle dla bundle), ścisła tożsamość i wersja, test regresyjny różniących się wersji. Nie usuwać kontroli wersji. Retest wymaga świeżej rejestracji Preview (usunąć wyłącznie Preview za zgodą właściciela lub dobrać inną wersję), nie samego odczytu już istniejącej rejestracji. Na razie Preview pozostaje zainstalowany.

### B4 — `10-dep-resolution`: false negative BlockMap

Kandydat `DevHome-x64.msix`, pełny pakiet z oficjalnego Dev Home 0.2001.758.0, 243029705 B. SHA-256 `9cf04a1b93f3a7642f308a6b66bd5614239993ad95ab3c3e5851eca437248186`. Manifest: Microsoft.VCLibs.140.00.UWPDesktop >=14.0.24217.0 spełniony; Microsoft.WindowsAppRuntime.1.5 >=5001.214.1843.0 niespełniony. WinVerifyTrust 0, lecz `verification_failed` exit 1, `Internal block map refers to missing entries.` Resolution zakończył się jeszcze przed deploymentem.

1222 wpisy ZIP, 1218 pozycji BlockMap, 2 niedopasowane. Po dekodowaniu URI obie znalezione. Ręczny odczyt potwierdził:

| ZIP (ścieżka względna w `DevHome.SetupFlow/Assets/Apps/`) | BlockMap | B | SHA-256 Base64 (zgodny) |
|---|---|---:|---|
| `Notepad%2B%2B.Notepad%2B%2B.ico` | `Notepad++.Notepad++.ico` | 1291 | `J90qLIvbkhdJo9hppRKJdT0s/y/pOD8xbUVm1EVR0Yc=` |
| `Orwell.Dev-C%2B%2B.ico` | `Orwell.Dev-C++.ico` | 2281 | `sQYaiUifdwOPh6giLrn6KhCRMGl4nHhEPc2rdtSJCnA=` |

Kod: [`PackageBlockMap.cs`](https://github.com/iGom/wumgr/blob/aee06dd40579a7327262364909faaf4167614559/WuMgr.Core/Applications/PackageBlockMap.cs). Obecnie tylko zamiana separatorów i porównanie case-insensitive; brak dopasowania zakodowanej nazwy ZIP do literalnej nazwy BlockMap. Potwierdzony powód dwóch brakujących wpisów; pełna weryfikacja wszystkich pozostałych plików przez WuMgr nadal wymaga retestu.

Naprawa: zgodna ze specyfiką MSIX normalizacja nazw, jednokrotne dekodowanie właściwej reprezentacji ZIP, brak zamiany `+` na spację, odrzucanie niejednoznacznych/kolizyjnych nazw, diagnostyka konkretnego wpisu; zachować CRC, rozmiary i hashe bloków. Testy `%2B`, `%20`, `%25`, podwójne kodowanie i kolizje. Nie modyfikować podpisanego pliku i nie wyłączać BlockMap. Po poprawce ponownie verify, a następnie Resolution: oczekiwany native 0x80073CF3 z dowodem konkretnej niespełnionej zależności, brak zmiany rejestracji. Sam 0x80073CF3 nie wystarczy do PASS.

### V1 — korekta walidatora Defendera (nie jest dodatkowym FAIL macierzy)

`Owner-Scenarios.ps1`, Classic-Probe. Patrz 4.6. Utrzymać oryginalne wyniki, dodać udokumentowaną ścieżkę potwierdzania sygnatur. To odrębny defekt walidacji, nie błąd natywnej instalacji ani piąty FAIL w bilansie zintegrowanym.

### 5.1. Kolejka FIX-01–15 (bez zmiany zakresu 42 scenariuszy)

| ID | Zakres | Status / wymaganie |
|---|---|---|
| FIX-01 | Owner-Scenarios.ps1 | V1: odrębne kryteria WUA i instalacji ręcznej sygnatur, niezależna wersja/event 2000, brak pending; historia WUA wymagana dla ścieżki WUA, nie dla EXE; zachować surowe FAIL |
| FIX-02 | LocalDeployment.cs | B3: exact bundle registration, typ Bundle, rodzina i wersja; nie usuwać walidacji wersji |
| FIX-03 | PackageBlockMap.cs | B4: poprawne mapowanie kodowania procentowego ZIP, kolizje, dokładne nazwy w diagnostyce, rozmiary/CRC/hashe bez osłabienia |
| FIX-04 | PayloadOperations / UpdateProgress / TUI | Globalny licznik 1/N, 2/N itd.; niezależny postęp całej operacji i bieżącego elementu; jawnie określić sposób liczenia |
| FIX-05 | PayloadOperations / TUI | Rozróżnić Resolving, Downloading, Installing, Reading metadata, Completed, Canceling, Canceled, Failed; wskazać aktualny UUID/tytuł; zachować native results i status fazy także po anulowaniu |
| FIX-06 | InventoryView / TUI | Wyraźne grupy i pełnej szerokości poziome separatory/nagłówki we wszystkich odpowiednich sekcjach, z liczbą rekordów |
| FIX-07 | InventoryView / TUI | Zgłoszenie właściciela: F3 nie daje widocznego efektu w żadnej sekcji; diagnoza klawisza, sortowanie poprzez kliknięcie nagłówków, wspólny stan F3 i myszy |
| FIX-08 | TUI | Kolumny właściwe dla danej sekcji, szczególnie History: data/czas, typ, wynik, operacja, źródło, klient, HRESULT; pełne dane pod Enter |
| FIX-09 | DISM / Diagnostics / WUA History / CLI / TUI | Zatwierdzone rozszerzenie: Reserved Storage, rollback, system plików, HResult i UnmappedResultCode, zachowanie surowych kodów. |
| FIX-10 | Reply.Error / WUA / DO | 0x80D03805 → network_error; audyt dokładnych kodów DO, zachowanie obu native HRESULT, regression test. |
| FIX-11 | PackageArchive / ExportVolume | **Zawężony i zatwierdzony 02.12:** kontrola dostępnych bajtów, rzeczywista alokacja zamiast 1 B, rozdzielenie faz i cleanup. Natywna klasyfikacja 0x80070070 działa, zachować bez zmian. 0x80070005 odrębnie FIX-15. |
| FIX-12 | BackgroundJobs / entrypoint | Bez widocznego okna terminala przy scheduled job; nie zmieniać zachowania CLI/TUI, kontekstu, kodu wyjścia i zapisów Jobs. |
| FIX-13 | UserNotice / ManagementSession / JobReport | Natywne powiadomienia Windows 11, prawidłowa identyfikacja, jawny wynik zgłoszenia i błędy, nie mylić zgłoszenia z dostarczeniem. |
| FIX-14 | ManualPackages / uruchamianie procesów / diagnostyka | Obsługa ścieżek >260, zachowanie tożsamości i integralności pakietu, NativeErrorCode i HRESULT, regresja na identycznym pliku w krótkiej i długiej ścieżce. Zatwierdzone 02.12; MAX_PATH prawdopodobny, nieudowodniony. |
| FIX-15 | PayloadOperations / CLI / TUI / context guard | Zatwierdzony: wymagane uprawnienia CopyFromCache, preflight i właściwe kody, ścisły SID, nie elewować całej aplikacji ani zwykłych transferów. Regresje ról. |

**Dowody kodowe dla FIX-04–07:** source commit `aee06dd40579a7327262364909faaf4167614559`. `PayloadOperations.Execute/RunSelection` wywołuje One dla pojedynczego klucza, `WuaCallbacks.Report` używa `updates.Count` (1 dla pojedynczego DCAT) i `index+1`. `TerminalUi.Run` pokazuje `p.Index/p.Count` bez nadrzędnego kontekstu; reread po natywnym transferze nie raportuje własnej fazy. `InventoryView.Arrange` grupuje wyłącznie po `r.Update?.Category`, `TerminalUi.Grid` dopisuje kategorię do pierwszego tytułu; nie ma osobnych separatorów. F3 ma ścieżkę kodową `Choose` → `sort/descending` → `Render`, ale wspólne `SortKeys` obejmują pola puste w widoku Applications. To częściowe wyjaśnienie, nie dowód przyczyny zgłoszenia F3 we wszystkich sekcjach. Należy zbadać klawisze, fokus, aktualizację tabeli i faktyczną kolejność ID na Windows.

#### FIX-06 — grupowanie w całym TUI

| Sekcja | Proponowane kryteria (wybór, nie sztywna klasyfikacja) |
|---|---|
| Windows Updates / Installed / Hidden | Typ aktualizacji, klasyfikacja WUA (Definition Updates, Security Updates, Update Rollups, Updates itd.), produkt |
| Drivers | Klasa urządzenia, producent, stan |
| Applications | Rodzina pakietu, rola (Install/Bundle/Content) lub typ (Main/Framework/Resource/Bundle) zależnie od widoku |
| History | Typ Windows Updates / Drivers / Applications / Unknown; opcjonalnie klasyfikacja, data, źródło, operacja lub wynik |
| Policies / Settings | Rodzaj polityki, kategoria ustawień |
| Overview / inne widoki tabelaryczne | Grupy tylko gdy mają sens; nie wymuszać pustych sekcji |

W History nie mieszać WUA QueryHistory z osobnymi journalami polityk i operacjami AppX: dodatkowe źródła tylko jawnie odróżnione, jeżeli kiedyś powstaną. Klasyfikacja wpisów historycznych z dostępnych natywnych metadanych, ewentualne dokładne powiązanie z tym samym UpdateID/revision/source; brak dowodu → Unknown, nie zgadywać z tytułu lub GUID-u źródła. Zachować pełny wielozbiór historii, powtarzające się wpisy i unikalne row IDs. Quality/Preview/Platform to użyteczne etykiety tylko jeśli są wiarygodnie ustalone; nie przedstawiać ich jako nieistniejących natywnych klasyfikacji WUA.

Nagłówek grupy nie może być ofertą ani wpływać na liczbę rzeczywistych rekordów. Pominąć go przy Space/Ctrl+A/Enter i nawigacji po ofertach; zachować selekcję po dokładnym ID podczas zmiany widoku. Ctrl+G wybór grupowania/wyłączenie. F3 sortuje wewnątrz grup. Separatory czytelne także w wąskim terminalu.

#### FIX-07/08 — sort i kolumny

Kliknięcie Title/State/Current/Available/KB/Source i innych dostępnych nagłówków sortuje według właściwego pola; ponowne kliknięcie odwraca kierunek, wskaźnik ↑/↓ i opis stanu zgodne z F3. Klucze zależne od sekcji; wersje porównywać jako wersje, rozmiary numerycznie, daty chronologicznie, brak danych jawny i deterministyczny; w remisie stabilny ID. History wymaga daty/czasu i wyniku, zamiast pustych Current/Available/Rule; czytelne nazwy źródeł, GUID w szczegółach; nie przypisywać SID ani KB bez dowodu. Zachować zaznaczenie i aktywny rekord po sortowaniu, filtrowaniu, grupowaniu; test klawiatury i myszy w WT i conhost.

Dowody wizualne właściciela: `image(20261201-213635).png` (Windows Updates: brak separatorów), `image(20261201-213849).png` (History: 179 zdarzeń, wspólne kolumny), `image(20261201-214615).png` (History: nagłówki / zgłoszenie F3 i prośba o sort myszą). Obserwacje są wymaganiami do implementacji, nie nowymi formalnymi FAIL macierzy. Właściciel jednoznacznie chce kontynuować walidację, a nie zatrzymywać jej z powodu UX.

### 5.2. FIX-09 — Reserved Storage i diagnostyka WUA (zatwierdzone przez właściciela)

**Obserwacja właściciela:** na obecnej instalacji Windows na ReFS wyłączenie Reserved Storage przywróciło pobieranie i instalację aktualizacji przez Windows Update. Jest to potwierdzona przez właściciela skuteczność rozwiązania w tym środowisku, nie jedynie hipoteza. Brak pełnych dowodów sprzed i po zmianie uniemożliwia niezależne odtworzenie pierwotnego błędu i mechanizmu przyczynowego; nie rozszerzać wniosku na wszystkie instalacje ReFS. Właściciel skorygował wcześniejsze przypuszczenie dotyczące 0x80004005.

**Stan bieżący:** DISM 10.0.26100.10068, image 10.0.26300.10075, `DISM.exe /Online /Get-ReservedStorageState` → `Reserved storage is disabled.`; `fsutil storagereserve query C:` → `No storage reserve area(s) found.` C: ReFS. Historia PSReadLine iGom: 94–96 diagnostyka zdarzeń z 20.11 i eksport WindowsUpdate.log, 103 query FSUTIL, 104 wyłączenie DISM, 113 ponowne wyłączenie, 114 odczyt stanu. PSReadLine nie daje dat wykonania ani wyniku tych historycznych poleceń. Eksport na pulpicie nie zachował się. Najstarszy WU EVTX: 20.11.2026 12:17:12, record 1; ReFS EVTX: record 1 z błędnym czasem 04.12.2025 (RTC podczas instalacji, wyjaśnienie właściciela). Nie traktować błędnej daty jako rzeczywistej chronologii; brak event 104 nie dowodzi, że logów nie czyszczono.

**Odzyskana historia WUA:** 69 rekordów `orcFailed` (54 × 0x80240016, 9 × 0x80240034, 6 × 0x8024200B), brak 0x80004005 w obu polach. EVTX WU z 20.11: 106 zdarzeń informacyjnych (47 ID 26, 59 ID 41), brak zapisanych porażek w tym wycinku; nie dowodzi to braku porażek. Cztery niepowodzenia KB5132057 (26300.10075), MoUpdateOrchestrator, Operation=1, outer HRESULT 0x80240034:

| 20.11.2026 (czas raportowany) | UnmappedResultCode |
|---|---|
| 13:20:15 | 0x8024A112 |
| 15:46:16 | 0x8024A112 |
| 19:14:49 | 0x8024A10A |
| 21:02:30 | 0x8024A234 |

CertUtil -error dla 0x8024A112, 0x8024A10A, 0x8024A234 i 0x80242029 zwrócił wyłącznie liczby i ogólny tekst Error, nie opisy symboliczne. Nie przypisywać im na tej podstawie konkretnej przyczyny. WUA nie zachowało wszystkich możliwych niepowodzeń fazy przygotowania/download; nie utożsamiać czterech rekordów z konkretną historyczną próbą Reserved Storage bez dowodu. Błędy CBS dotyczące hashy WinSxS i WinRE analizować odrębnie. Historyczny `10-export` FAIL wystąpił przy wyłączonym Reserved Storage i bez elewacji; 02.12 elewowany eksport PASS na tym samym ReFS i Disabled. Brak dowodu wspólnej przyczyny z Reserved Storage.

**ReFS:** 173 zdarzenia ID 142 w przesłanym wycinku. Reserved clusters (m.in. 3,49 GiB 20.11 12:17, 7,21 GiB 26.11 13:45, 3,53 GiB 01.12 22:26) nie są tym samym odczytem co Windows Reserved Storage. Właściciel polecił wykluczyć z diagnostyki opóźnienie odczytu ISO przez MsMpEng.exe 29.11 (393,981 s; wyłączone skanowanie i MOTW). Zachować surowe logi; nie wyciągać z tego wpisu wniosków o awarii ReFS. Dwa pozostałe zdarzenia wysokiej latencji flush rejestru 26/27.11 (38,674 / 35,102 s) bez nieudanych zapisów/odczytów w odpowiadających podsumowaniach, nie stanowią dowodu przyczyny błędu aktualizacji.

**Zatwierdzony zakres implementacji:**

- Natywne `DismGetReservedStorageState` i `DismSetReservedStorageState`; właściwe zarządzanie sesją DISM i uprawnieniami, odczyt stanu rzeczywistego i błędów, brak cichego fallbacku do edycji rejestru.
- Odczyt i jawna zmiana Reserved Storage z CLI oraz TUI, plan/dry-run, zgoda przed zmianą, journal poprzedniego stanu, niezależny readback i rollback z kontrolą konfliktu. Nie wyłączać automatycznie na ReFS ani przy samym E_FAIL.
- Diagnostics: system plików woluminu systemowego, dostępna przestrzeń i stan Reserved Storage; odróżniać not_supported/access_denied/unknown od Disabled.
- History: zachować i udostępnić oba natywne pola `HResult` i `UnmappedResultCode`, ich hex i (gdy dostępny) opis, w CLI JSON oraz w TUI szczegółach i właściwych kolumnach. Surowe wartości zachować również dla nieznanych kodów; nie zastępować ich ogólnym E_FAIL ani nie przedstawiać UnmappedResultCode=0 jako potwierdzonego sukcesu przy niepowodzeniu.
- Testy portable/regression i późniejszy owner validation dla odczytu, zmian, odmów, konfliktu i restore; sprawdzić zgodność historii bez utraty duplikatów. FIX-09 jest rozszerzeniem funkcjonalności, nie dodatkowym FAIL pierwotnej macierzy. Szczegóły CLI/API i implementacja do opracowania; obecne binaria niezmienione.

### 5.3. Osobny eksperyment Reserved Storage — po zakończeniu walidacji Stage 10

Właściciel zatwierdził przeprowadzenie osobnego kontrolowanego eksperymentu po walidacji. Nie włączać Reserved Storage teraz. Proponowany protokół A/B/A′ (Disabled → Enabled → Disabled), do doprecyzowania przy realizacji; nie jest zaliczonym testem ani dodatkowym obowiązkowym wierszem 42. Zapisać bazowy build, filesystem, wolne miejsce, DISM/FSUTIL, kontekst, czas, stan WUA, oferty i konfigurację usług/polityk. Utrzymać stałe pozostałe zmienne. Używać natywnego WU i porównywalnych ofert, zapisać scan/download/install osobno, oba kody HRESULT, WUA history, EVTX/ETL, CBS/DISM. Nie porównywać niecached transferu z już pobranym jako równoważnego; instalacja zużywa ofertę, więc dobrać porównywalne okazje lub odtwarzalny snapshot/środowisko, gdy dostępne. Jeśli DISM nie pozwala włączyć funkcji, oferta nie jest dostępna albo warunki nie są porównywalne, udokumentować ograniczenie i nie wymuszać PASS. Po każdej zmianie readback, na końcu przywrócić Disabled i potwierdzić DISM/FSUTIL. Nie wnioskować z pojedynczego sukcesu o wszystkich ReFS. Eksperyment wykonuje właściciel, nie agent; uzgodnić dokładne komendy i warunki przed rozpoczęciem.

Źródła dowodowe (pliki z rozmowy): `Pasted text(20261201-222333).txt` (PSReadLine i EVTX), `Pasted text(20261201-222929).txt` (WUA/EVTX/ReFS); bieżące DISM/FSUTIL, CertUtil oraz potwierdzenie i decyzja właściciela z rozmowy. Hashy źródeł nie zastępują dowody przyczynowe. Nie odtwarzano usuniętych plików ani nie modyfikowano Windows.

### 5.4. Nowe próby i zatwierdzenia FIX-10–13 (1 grudnia 2026)

#### 10-network — FAIL / FIX-10 (zatwierdzony)

- ZIP `results-stage10-Failure-20261201-230455-596-da6c08.zip`, XboxTest StandardUser, session 14; dokładny Content .NET Native Framework 2.2 `98e5b059-5337-4e08-aff3-f474421cfba6` r1, źródło `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, CurrentUserOnly, SID -1003.
- Po odłączeniu sieci WUA rozwiązał tożsamość i zwrócił native completion: `overall=orcFailed`, `overallHResult=-2145124318 (0x80240022 WU_E_ALL_UPDATES_FAILED)`, `item=orcFailed`, `itemHResult=-2133837819 (0x80D03805 DO_E_BLOCKED_BY_NO_NETWORK)`, `forced=false`, `installed=true`, `cached=false` (stan przed transferem). Nie ma odrębnego odczytu cachedAfter w tym wyniku.
- Aggregate/item exit 1 `wua_failed`; skrypt FAIL: `Observed wua_failed instead of network_error.` Niezależny `settings get group` wykonany ręcznie po próbie: exit 0, group=0, SID -1003. Sieć przywrócona w przebiegu dalszej walidacji.
- `PayloadOperations.cs` preferuje ujemny ItemHResult przed overall i używa `Reply.Error`; przy ogólnym `error` zwraca `wua_failed`. Nie mapować ogólnego 0x80240022 jako sieciowego. Mapować dokładny kod DO, przejrzeć pozostałe udokumentowane kody sieci/usług/dysku/dostępu; zachować oba native HRESULT, przypadki nieznane nadal jawne. Regression test tej pary i innych przyczyn ogólnego 0x80240022; retest rzeczywistego transferu offline po poprawce.

#### 10-service — PASS

- ZIP `results-stage10-Failure-20261201-231029-335-354102.zip`, ta sama rewizja, StandardUser, session 14. `wuauserv` tymczasowo Disabled/Stopped, PID 0, ExitCode 0. BITS i DoSvc bez zmian.
- Native HRESULT `0x80070422` (ERROR_SERVICE_DISABLED), outer/item exit 4 `service_unavailable`; nie doszło do natywnego download. `independent-settings` exit 0, manual.json i observations.csv PASS. Nie wymaga nowej poprawki klasyfikacji.
- CIM przed / po: BITS Manual/Stopped/1077/PID0 → identyczny; DoSvc Manual/Running/0/PID11104 → identyczny; wuauserv Manual/Running/0/PID9892 → Manual/Running/0/PID21420. Odtworzenie konfiguracji i stanu potwierdzone.

#### 10-disk — historyczny FAIL → PASS / FIX-11 (zawężony i zatwierdzony)

- ZIP `results-stage10-Failure-20261201-231833-705-9963ba.zip`; Gaming Services Content `5a685e7c-03d5-4392-a762-59c44ad17e54` r1, CurrentUserOnly -1003. Cel `T:\WuMgr-Archive`, izolowany NTFS, rozmiar 8 384 512 B, przed wypełnieniem 4 411 392 B wolnych, w próbie 0 B. `GetDiskFreeSpaceEx` w dowodzie również `availableBytes=0`.
- `installedBefore=true`, `cachedBefore=true`, `stagingCreated=true`, `destinationWriteProbe=true`, `cacheFileAccess=not_observable`, `toExtractCabFiles=false`. Provider `IUpdate.CopyFromCache` zwrócił 0x80070005, `access_denied`/3. Skrypt FAIL `Observed access_denied instead of disk_full.` Nie wystąpił natywny 0x80070070/0x80070027 w operacji WuMgr.
- Pierwsza próba: settings exit 0; brak zgłoszonego receipt. Odmowa uprawnień maskowała możliwość sprawdzenia właściwego błędu dyskowego.
- Retest `results-stage10-Failure-20261202-100305-182-7f50ec.zip`, 10:03:05 UTC, iGom ElevatedAdministrator -1001, session 18, Dolby Access r1 `87264ac4-be90-421c-a4b0-d411d764ced0`, T: NTFS, `availableBytes=0`. `installedBefore=true`, `cachedBefore=true`, stagingCreated=true, destinationWriteProbe=true, `phase=IUpdate.CopyFromCache`, HRESULT `0x80070070`, exit 1 `disk_full`, issues=[], settings exit 0. Walidator sprawdził brak opublikowanego receipt; manual.json/observations.csv PASS. Nie jest to ten sam pakiet co w pierwszej próbie, ale uprawnienia rozstrzygnięto osobno na identycznej ofercie Dolby.
- Cleanup właściciela: T: Healthy, SizeRemaining=4407296 B (identyczny odczyt przed wypełnieniem i po cleanup); zachować izolowany wolumin. Brak dodatkowego odczytu pełnej zawartości staging po retest, nie twierdzić że wszystkie pliki tymczasowe niezależnie sprawdzono.

**FIX-11 — zatwierdzony zakres po zawężeniu:**

1. `ExportVolume.Read` / GetDiskFreeSpaceEx: kontrola dostępnych bajtów dla rzeczywistego woluminu docelowego i kontekstu, także mount points i quota; 0 B odrzucić przed CopyFromCache. Nie zgadywać wymaganego rozmiaru na podstawie nieporównywalnego WUA metadata size.
2. Zastąpić jednobajtowy probe rzeczywistą alokacją i zapisem (np. ≥64 KiB niekompresowalnych danych, dostosować do dostępnego miejsca), flush i delete; samo SetLength nie wystarcza. Uwzględnić resident MFT, kompresję i limity, bez arbitralnego odrzucania wystarczającego celu. Obecna hipoteza resident MFT nie została bezpośrednio zmierzona.
3. Zachować rozdzielenie `destination.prepare` / `IUpdate.CopyFromCache`, jawne wartości dostępnych bajtów i wynik preflight. Zachować natywne HRESULT i prawidłowe mapowanie `0x80070070` → `disk_full` bez zmian. Nie mapować `0x80070005` na disk_full (FIX-15). Nie zmieniać działającej klasyfikacji tylko dla retestu.
4. Obsłużyć race: jeśli miejsce wyczerpie się po skutecznym preflight, zachować natywny błąd dostawcy. Zweryfikować cleanup staging, brak częściowej publikacji/receipt, nienaruszone istniejące archiwum i niezależny odczyt ustawień.
5. Odbiór poprawki: pełny T: → preflight disk_full bez CopyFromCache; wystarczający cel → udany eksport; niezależna próba utraty przestrzeni podczas natywnego copy (jeśli kontrolowalna) → poprawna istniejąca klasyfikacja. Historyczny natywny `10-disk` PASS zachować; osobny retest preflight nie zastępuje tego dowodu. Portable tests i manual owner validation na Windows; nie deklarować implementacji ani retestu nowego kodu.

Właściciel zatwierdził zawężenie po przywróceniu T:. FIX-11 nadal obowiązuje; 15 zatwierdzonych FIX, nie nowy numer.

#### 10-notice — FAIL ręczny / FIX-12 i FIX-13 (zatwierdzone)

Workspace ownera: `C:\Users\XboxTest\Downloads\WuMgr-Stage10-win-x64\Stage10\workspace-stage10-notice-20261201-232707`. `notify=1`, `idle-minutes=0`, naturalne zadanie daily, InteractiveToken/LUA. Po każdej próbie `jobs clear` exit 0, `Not scheduled`. Raporty Jobs zapisane przed próbą powiadomienia; nie dowodzą powodzenia wyświetlenia.

| Próba | Trigger / zakończenie skanu (UTC) | Session | WPN | Pending | Obserwacja |
|---|---|---:|---|---:|---|
| A | 23:28:40 / 23:28:51.5840599 | 14 | OFF | 0 | Puste okno terminala; brak okazji do powiadomienia |
| A2 | 23:40:33 / 23:40:45.8055299 | 14 | OFF | 1 | Puste okno; brak ikony i powiadomienia |
| B | 23:47:51 / 23:48:02.2833016 | 18 | ON | 1 | Puste okno; brak powiadomienia; inne aplikacje widoczne w centrum |

Wszystkie trzy skany exit 0, `Succeeded`. Job IDs odpowiednio `20261201T2328515840599-50161afbc68c4e7a9907b91991098d30`, `20261201T2340458055299-8b11cf53014b4af78ad2ee37c31e726c`, `20261201T2348022833016-070c44c60ca240ff906aa57951a6d9fd`. Raporty JSON przytoczono w rozmowie; ich osobne pliki pozostają u właściciela.

Źródło Windows Update GUID `9482f4b4-e343-43b6-b170-9a65bc822c77`. Przy braku pending WU/MU właściciel tymczasowo odkrył Apple USBDevice 552.0.0.0 (`d2090f44-1445-423f-b574-5fb25bee43e6` r1 Default); nie instalowano. Wymagana elewacja (pierwsza próba StandardUser exit 3 elevation_required). Admin SID -1001, journal unhide `27113d3f-23e2-4d6d-9f96-37f89f2930c2`, readback OK. `updates search` nie pokazuje sterowników zgodnie z `InventoryView.Rows`, natomiast `drivers search` potwierdził Pending u XboxTest; `BackgroundScan` liczy wszystkie Pending z Snapshot. Po B ponowny hide admin exit 0, journal `e16ce30b-809b-43a0-a7b8-84894f948735`, niezależne hidden list potwierdza Hidden. Pierwsza nieelewowana próba hide prawidłowo odrzucona. Nie używać ID innego SID do operacji.

WPN baseline: WpnService Start=4, DelayedAutoStart=0, WpnUserService (szablon) Start=4, DelayedAutoStart=0, instancja `WpnUserService_3942911` Start=4, brak DelayedAutoStart. Po włączeniu i ponownym logowaniu: WpnService oraz `WpnUserService_ce9f42a` Automatic/Running. Zrzut próby B potwierdza powiadomienia Windows Security i Intel Graphics Software, lecz brak WuMgr. Nie jest to idealnie izolowane A/B, bo zmieniła się sesja 14→18. Brak wpisu w centrum sam nie dowodzi braku chwilowego balloon; właściciel zgłasza brak powiadomienia, a mechanizm nie raportuje skutku. Końcowy odczyt obu instancji usług: Stopped/Disabled, sterownik Hidden. Nie przedstawiać tego jako dowodu niezależnego ponownego odczytu wszystkich wartości szablonu: potwierdzono stan usług, nie osobny końcowy registry dump.

**FIX-12:** `BackgroundJobs.cs` rejestruje bezpośrednio `Environment.ProcessPath`, argumenty `jobs check --non-interactive --scheduled --workspace ...`; console host otwiera puste okno WT. Potrzebny rzeczywiście bezokienkowy entrypoint/launcher dla scheduled jobs, zachowujący LUA/InteractiveToken, dokładny workspace, kod wyjścia i błędy oraz aktywny pulpit użytkownika. Nie polegać jedynie na ukrywaniu okna po starcie ani na TaskSettings.Hidden (ukrywa zadanie, nie konsolę). Zachować widoczny CLI/TUI przy zwykłym uruchomieniu; test WT/conhost, naturalny trigger, brak flash/kradzieży fokusu, poprawny raport, sprzątanie i ścieżki ze spacjami.

**FIX-13:** `UserNotice.cs` używa `CreateWindowEx` z HWND_MESSAGE, `STATIC`, Shell_NotifyIcon NIM_ADD / NIM_MODIFY NIF_INFO / NIM_DELETE, czeka do 10 s bez jawnej pętli komunikatów. Niepowodzenie utworzenia okna lub rejestracji ikony nie jest raportowane. `ManagementSession.cs` zapisuje job przed `UserNotice.Show`, gdy Scheduled, Pending>0 i notify=1. Przyczyna konkretnego niepowodzenia Win32 nie została ustalona. Wdrożyć natywny Windows 11 notification path z poprawną identyfikacją aplikacji niepakietowanej, obsługą aktywacji/lifecycle i jawną diagnostyką, bez wymogu instalowania Microsoft Store; rozstrzygnąć dokładne API w implementacji. Rejestrować attempted/submitted/failed/skipped z błędem dostawcy, nie obiecywać dostarczenia na podstawie samego sukcesu API. Zachować sukces skanu niezależnie od błędu notice. Test notify=0 i pending=0, pending>0 z WPN ON, brak/wyłączenie systemowych powiadomień, rollback stanu usług i sterownika. Nie zaliczać przy samym exit 0 joba; wymagana obserwacja rzeczywistego powiadomienia. FIX-12 i FIX-13 zatwierdzone po próbie B i przywróceniu środowiska; kod niezmieniony.

Dowody wizualne (pliki dostępne w rozmowie):

- `image(20261201-234114).png` — SHA-256 `b1da99ec6dfebffb42272da802d1086b987e3ac9fa973c3f13afb0999b06b739`
- `image(20261201-234922).png` — SHA-256 `2b5f2fd515ed2b9bc5aeb6c2ffc5c3ca2016466f6ad86ce99912d66990aa4a21`

## 6. Plan dalszych działań — wszystkie 4 PENDING

| Scenariusz | Stan / warunek |
|---|---|
| `10-effect` | Okno A trwa; końcowy A/After po porównywalnym okresie, następnie B/A2. |
| `13-r1-resource-metadata` | Zatwierdzony test regresyjny na rzeczywistych metadanych historycznego r1; fixture gotowy, implementacja i wykonanie w kolejnym buildzie. Live R1 opcjonalny. |
| `10-cancel-completed` | Retest po FIX-04/05; natywny abort drugiego transferu, niezależny cache pierwszego. |
| `10-uninstall` | Brak kwalifikującej się oferty: 11 poprzednio sprawdzonych bez bitu 32; następny możliwy test obecnego builda to świeży odczyt zainstalowanych ofert. |

Cztery bieżące FAIL: `10-deploy`, `10-dep-resolution`, `10-network`, `10-notice`. Retesty po odpowiednich poprawkach; osobne regresje scheduler, Defender, TUI, export permissions i disk preflight oraz native settings po usunięciu legacy. Nie powtarzać zaliczonych scenariuszy bez powodu. R1 live z 02.12 09:16 UTC zachowany jako PENDING historyczny, nowy test czeka na implementację. Właściciel dopuszcza równoległą walidację niezależną od testowanych PFN. Zachować warunki A/B/A2.

## 7. Checkpoint wznowienia — `10-effect`, okno A aktywne

Pakiety: target `Microsoft.GamingServices_8wekyb3d8bbwe`, 39.119.25001.0, product 9MWPM2CQNLHN; control `Microsoft.GamingApp_8wekyb3d8bbwe`, 2701.1001.31.0, product 9MV0B5HZVK9Z. Odczyt 111 rejestracji, 0 issues, oba main x64 i Bundle. Online DCAT 02.12 00:01:31/00:01:47 UTC po 3 direct matches Installed, downloaded true, availableVersion null, brak udowodnionej nowszej oferty. GS content `5a685e7c-03d5-4392-a762-59c44ad17e54` r1; control content `78ad7bbc-b63f-421b-ae22-181a727b1a9c` r1. SYSTEM: oba DoNotUpdate=0 przed A. Admin: AutoDownload=2 LocalGPO/HKLM, RSoP LocalGPO.

**Aktywna transakcja globalna do rollbacku:** `bedbd6ff-ce89-4a16-b489-318767630bea`, iGom -1001, 02.12 08:16:33.9317739Z, updated 08:16:34.0086396Z. `policies plan/apply store allow` exit 0, DWORD 2 → 4, observed 4, projection w journalu jeszcze 2 (async), kolejny get: configured=projectedHKLM=4, matches_local_gpo, RSoP LocalGPO, brak failures. Nie odtwarzać starego journalu `e3e0827b-3f2d-4c6f-866d-26bde2cd508e` zamiast nowego. Po A2 albo przerwaniu przywrócić nowy journal w terminalu admina po dry-run, odczyt 2/2. Przed zmianą PFN w B zachować SYSTEM journal, przed A2 go odtworzyć, odczytać oba PFN. Nie modyfikować innych polityk, Reserved Storage ani usług podczas obserwacji.

| Pomiar | Czas UTC | Wynik |
|---|---|---|
| A/Before | 02.12 08:17:26.8923654 | ZIP `results-stage10-Observe-20261202-081726-858-ee11f9.zip`; brak pasujących zdarzeń WUA/AppX; wersje jak wyżej. |
| A/After — pośredni | 02.12 08:23:29.3230332 | ZIP `results-stage10-Observe-20261202-082329-316-b39630.zip`; brak zmiany wersji; WUA []; AppX event 471, 08:20:44.8738642, record 13538, błąd usunięcia starego installserviceplugin.dll z GS 39.119.20001.0, 0x5. Nie dowodzi aktualizacji. |
| A/After końcowy | plan 03.12 ok. 08:17 | PENDING |
| B/Before, B/After | po końcu A | PENDING |
| A2/Before, A2/After | po B | PENDING |

Odczyty CSP z ZIP-ów StandardUser nie zastępują SYSTEM. `Observe-Auto` celowo zawsze zapisuje PENDING do łącznej oceny. Przyjęto wstępnie 24 h na okno, nie gwarantuje to okazji; rzeczywiste czasy B/A2 według momentu potwierdzenia polityki. A/After z 08:23 to pomiar pośredni, nie zamknięcie A. Zakres eventów A od 08:16:34 (obejmuje odstęp od zastosowania globalnej polityki do Before). W czasie A wykonano niezależny Renew Dolby oraz klasyczną ręczną aktualizację Defendera; nie przypisywać ich do automatycznych aktualizacji GS/Xbox. W dziennikach oznaczyć ręczne operacje i ocenić ewentualne zakłócenie wspólnego WUA/DO. Nie wymuszać operacji na GS/GamingApp ani współdzielonych zależnościach. Brak rzeczywistej porównywalnej okazji w B oznacza PENDING, nie dowód skuteczności.

XboxTest, zakładka Okno A, przy końcu okna:

```powershell
Set-Location 'C:\Users\XboxTest\Downloads\WuMgr-Stage10-win-x64\Stage10'
$family = 'Microsoft.GamingServices_8wekyb3d8bbwe'
$control = 'Microsoft.GamingApp_8wekyb3d8bbwe'
$sinceA = [DateTimeOffset]'2026-12-02T08:16:34.0086396+00:00'
.\Invoke-Validation.ps1 -Phase Observe -Family $family -ControlFamily $control -Window A -Capture After -Since $sinceA
```

Do B dopiero po analizie A/After. B target DoNotUpdate=1, control=0; A2 oba 0; Store=4 we wszystkich trzech oknach. Finalnie Store=2 i oba PFN 0. Wymagane odczyty SYSTEM i udokumentowany automatyczny origin. Zachować wszystkie ZIP-y. Cleanup T: potwierdzony po retest 02.12, Healthy, 4407296 B wolnych; zachować wolumin. Użytkownik preferuje `Format-List` lub `Format-Table -Wrap`, krótkie kolumny najpierw, długie ID/ścieżki na końcu; JSON dla dowodów. Nie używać AutoSize do szerokich kolumn.

### 7.1. Odstępstwo w oknie A — 2 grudnia 2026

Właściciel ręcznie usunął katalog `C:\Program Files\WindowsApps\Deleted\Microsoft.GamingServices_39.119.20001.0_x64__8wekyb3d8bbwe7a215a9e-a2e7-4687-b5a4-9c793d2030d0` po zatrzymaniu InstallService, ponieważ jedna biblioteka pozostawała w użyciu. Jest to spójne z wcześniejszym eventem AppX 471 (installserviceplugin.dll, 0x80070005), ale nie jest niezależnym pomiarem uchwytu konkretnego DLL. Czas zatrzymania/usunięcia i długość przerwy nie zostały dostarczone. Po ingerencji: InstallService Running, Manual, PID 11652, ExitCode 0; Gaming Services 39.119.25001.0 x64, Status Ok. Nie zgłoszono zmiany polityki ani downgrade'u. Okno A zachować, z jawnym oznaczeniem potencjalnego zakłócenia; przy ocenie porównywalności uwzględnić przerwę i cleanup, a w razie potrzeby przedłużyć/powtórzyć obserwację po decyzji właściciela. Nie uznawać cleanup za automatyczny update.

### 7.2. Zatwierdzona zmiana `13-r1-resource-metadata`

02.12 09:16:02 UTC: świeży DCAT CurrentUserOnly XboxTest -1003, includeSuperseded=true, exact `cff62ecb-d462-49e8-b855-731da2cd6b0b` r1: exit 0, directMatchCount=0, issues=[], raw roots/nodes/edges 13/52/39. Lokalny `apps urls` exit 4 `identity_missing`. Zachować oba odczyty jako historyczny wynik live PENDING. Właściciel zatwierdził zastąpienie obowiązkowego testu live deterministyczną regresją na rzeczywistych danych WUA. Nie zmieniać identyfikatora ani mianownika 42; opcjonalny live probe poza bilansem, bez zależności odbioru od powrotu konkretnej oferty.

**Fixture przygotowany:** `gaming-services-r1-captured-resources.json`, SHA-256 `b48a62759ff3db32b3a9c49028c13bf8872e1fb320b8b3db38b4710c04c94ea3`. Źródło: `Pasted text(20261128-140818).txt`, linie 1728–1737, SHA-256 `090172e99ac27e2da61603ef3c21864bccdb3f3cb162d4e521347757a6ea1e19`. Zachowano oryginalne hosty, `/filestreamingservice/files/`, GUID-y zasobów, P1=1795861226, P2=404, P3=2; wyłącznie P4 zastąpiono nieczynnym sentinelem `fixture-signature-not-valid`. Nie zgadywano flagi delta (null). Bez pobierania z CDN.

**Niezależna kontrola materiału referencyjnego w r6:** oryginalny APPXBUNDLE 205431552 B, SHA-256 `ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab`, SHA-1 `8d05d6a2c37ac36f05acdf940b0f15bab281c37c` zgodny z FileId; zewnętrzny BlockMap SHA-256 `cbe302079eccfa9c49227ca30abb0b5c99cf2bc39dcd91b807e6d3856baca1d8`; 6270/6270 bloków SHA-256 po 32768 B (ostatni krótszy), brak nadmiarowych bajtów, ZIP 106 wpisów bez błędów CRC, 102 APPX. Oba XML BlockMap mają identyczny SHA-256. To kontrola bajtów, nie wykonanie kodu WuMgr.

**Nowe kryteria odbioru:** test portable wykorzystuje ten fixture i rzeczywisty produkcyjny kod klasyfikacji/serializacji (wspólny z `apps urls`), nie osobną reimplementację. Dokładna rewizja i oba zasoby: `AppxBundle` oraz `WUBlockMap`, zachowanie hosta, path fingerprint, czasu wygaśnięcia i nieznanej flagi delta; domyślnie brak pełnego URL i brak P4/signed query w JSON/snapshot/logu. Negatywne kontrole: inna rewizja, inny UpdateID i obcy host nie otrzymują zaufanej klasyfikacji R1; brak jednego zasobu nie jest PASS. Weryfikacja oryginalnego pliku/mapy pozostaje udokumentowanym dowodem integralności, nie wymogiem umieszczania 196 MiB w repo/CI. Test bez Windows, bez COM i bez sieci; jawny wynik CI i identyfikacja źródła/fixture. Live R1 pozostaje opcjonalnym testem integracyjnym ownera; alternatywne bieżące oferty mogą testować natywną enumerację, ale nie zastępują historycznej tożsamości w regresji.

Repo posiada już `WuMgr.UnitTests/fixtures/gaming-services-r1.json` oraz testy `ApplicationTests.cs`/`PayloadTests.cs` z uproszczonymi URL-ami. Rozszerzyć te testy rzeczywistym capture, nie duplikować klasyfikatora. Zmiana kryterium zatwierdzona i fixture utworzony; bieżący checkpoint, skrypty i binaria pozostają bez zmian. **PENDING do wdrożenia i rzeczywistego PASS testu produkcyjnego kodu**; nie zaliczać na podstawie samej kontroli SHA. Nie jest to nowy FIX-15; zatwierdzona korekta konstrukcji istniejącego scenariusza.

## 8. Kolejka implementacyjna i zamknięcie Stage 10

1. Dokończyć możliwe próby obecnego checkpointu, bez powtórek ukończonych PASS bez powodu.
2. Wdrożyć zatwierdzoną zmianę R1 (§7.2) oraz FIX-01–15 (FIX-09 jako rozszerzenie, FIX-10–13 zgodnie z §5.4, FIX-11 zawężony, FIX-01/14 zgodnie z §4.12, FIX-15 zgodnie z B1). Zachować historyczne FAIL i natywne kody błędów. Dodać portable unit/regression tests.
3. Zgodnie z decyzją właściciela: **usunąć kompatybilność ze starym WuMgr** (legacy INI/cache/tłumaczenia, migracja i dedykowane fixtures/testy), ale zachować nowe natywne ustawienia, reguły KB, tłumaczenia, Tools i lifecycle hooks. Zachować historyczny PASS legacy; formalnie zaktualizować zakres macierzy dopiero przy zmianie kodu, nie usuwać teraz wiersza ani nie zmieniać mianownika 42.
4. Nowy source commit i artefakt CI, nowy hash; ponowić testy dotkniętych komponentów, w szczególności Deploy, Resolution, Cancel-completed, sortowanie/grupowanie i History (bez utraty zdarzeń), oraz Network, Disk preflight/cleanup, Export uprawnienia (FIX-15), Notice, ręczny i WUA Defender, długie ścieżki instalatorów, naturalny scheduler bez widocznego terminala i zachowane natywne funkcje po usunięciu legacy. Zmiana wersji bundle/main i procentowe kodowanie mają mieć testy regresyjne.
5. Scalić dowody, rozdzielić wyniki bieżące od historycznych, opisać pozostałe blokady. Właściciel zatwierdza odbiór i dopiero wtedy Stage 11.

### Zachowane materiały do retestu

| Plik | Lokalizacja / rola |
|---|---|
| `TerminalPreview.msixbundle` | `deployment-fixtures`, B3 |
| `Microsoft.UI.Xaml.2.8.x64.appx` | `deployment-fixtures`, jawna zależność B3 |
| `DevHome.msixbundle`, `DevHome-x64.msix` | `deployment-fixtures`, B4; zachować niezmienione |
| `Microsoft.VCLibs.x64.14.00.Desktop.appx` | `deployment-fixtures`, zweryfikowany, lecz nie bezpośrednia zależność Terminala |
| `b2b26bce-e375-489a-81dd-76bfd58c0357.appxbundle` | `Desktop\GamingServices-39.119.20001.0\WUCache`, oryginalny R1, historyczny SHA-256 `ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab` |

## 9. Ograniczenia raportu

Rewizja 7 aktualizuje pełną r6 (SHA-256 `1c918c13711b73bf37ba37a87a8ea46efc657a58bc606ef7109be1df0d9041e0`), zachowując historię. Zweryfikowano CRC i manual.json wszystkich 41 ZIP-ów, source oraz SHA-256 indeksu. Ręczne COM, eventy Defendera, odczyty woluminu i polityk pochodzą od właściciela; nie dla wszystkich istnieją osobne ZIP-y. Nie uruchamiano Windows/WuMgr ani nie zmieniano repozytorium lub oryginalnych dowodów. FIX-01–15 zatwierdzone, niewdrożone. MAX_PATH nieudowodniony na identycznym pliku; Authenticode ręcznego EXE niepotwierdzony. Historyczny Renew VCLibs i przyczyna UserNotice nadal nieustalone. CopyFromCache działa z elewacją; inne role uprawnione dokumentacją nieprzetestowane. Natywny disk_full potwierdzony, preflight nadal wadliwy, cleanup woluminu potwierdzony (nie pełny niezależny listing staging). Okno A nadal otwarte, wymagany rollback globalnej polityki; nie ma potwierdzonej porównywalnej okazji auto-update obu PFN. Stage 11 niezatwierdzony.

## Dodatek A. Indeks 41 dostępnych archiwów dowodowych

CRC wszystkich 594 wpisów, manual.json oraz source sprawdzono w r7; SHA-256 przeliczono. Surowe statusy zachowano (PENDING = PENDING_MANUAL_VALIDATION).

- `results-stage10-Plan-20261201-152340-109-6dfa13.zip` — arkusz przygotowawczy; CRC 5/5.
  SHA-256: `2ee3f55c735da27b37e4ffa1f0f26179425579034076947793b650286692ec97`
- `results-stage10-PolicyFault-20261201-152416-142-de8c72.zip` — `10-kill-apply-intent` PASS; `10-kill-apply-provider` PASS; `10-kill-apply-readback` PASS; `10-kill-restore-intent` PASS; `10-kill-restore-provider` PASS; `10-kill-restore-readback` PASS; `10-busy` PASS; `10-sharing` PASS; CRC 49/49.
  SHA-256: `f77ba9319579f213b49b0bfda8e49f2fe92f9d049b2bc22e0d82acd34d3d62f1`
- `results-stage10-PolicyFault-20261201-153052-108-142ed7.zip` — `10-recover-marker` PASS; CRC 7/7.
  SHA-256: `afc4840efcd835526b4f8636f9ccecf98c29739bd1f6986bcc4a0db3fa0b409c`
- `results-stage10-Contracts-20261201-153251-036-a662ff.zip` — `10-cli` PASS; `10-account` PASS; CRC 23/23.
  SHA-256: `37267c576c232b8b32285fbbcc8d5b3382816f289f990ad440024c08dcabe2c8`
- `results-stage10-History-20261201-153254-429-89e953.zip` — `10-history` PASS; CRC 9/9.
  SHA-256: `55ce6fc059b3bbd35da191144f74842e528fb480a8163b6649299a831b21e367`
- `results-stage10-Contracts-20261201-153354-017-423a69.zip` — `10-cli` PASS; `10-account` PASS; CRC 23/23.
  SHA-256: `8f3eebeb971040e1f402595271722294b213eaf68ae0dc527d8542748b11622e`
- `results-stage10-Contracts-20261201-153404-222-d07ca6.zip` — `10-cli` PASS; `10-account` PASS; CRC 23/23.
  SHA-256: `038ccb66819e92d4d2b218a75a82df97678ce936242c412342ade5a48dde50b6`
- `results-stage10-Contracts-20261201-153548-514-0daad2.zip` — `10-cli` PASS; `10-account` PASS; CRC 23/23.
  SHA-256: `f253ac33442d7f97f6e01ee442f3896e053872f72c6c554e97fdd707e7b3cb74`
- `results-stage10-Legacy-20261201-153848-120-96179b.zip` — `10-legacy` PASS; `10-tools` PASS; CRC 26/26.
  SHA-256: `8352ddf3d56ceab763a0089d2206943efa156b57608e3b306890c7e5b28f6d56`
- `results-stage10-Interactive-20261201-154222-148-1c8248.zip` — arkusz przygotowawczy; CRC 5/5.
  SHA-256: `75f8cb031f608c66fb04b2d3aab242d74c50bb36d6e00efdf63986b422cb997e`
- `results-stage10-Sources-20261201-154925-525-36fcb0.zip` — `10-source` PASS; CRC 14/14.
  SHA-256: `263ac2512f5868dd759041ca6adb1bc295244022f8dca5ae04c97286d5f0c47e`
- `results-stage10-Cab-20261201-155829-413-18d8ff.zip` — `10-cab` PASS; CRC 13/13.
  SHA-256: `ee3946c1ad0001504e1b76ef7d81a455d8b8d526c038b9fc2f83d6c9aee26bbe`
- `results-stage10-Scheduler-20261201-175242-295-1c3b9e.zip` — `10-schedule` PASS; CRC 19/19.
  SHA-256: `6bee4d65b5475924a481f4aa6b8284bae7d6368e80b55830befba2f878e8d377`
- `results-stage10-R1-20261201-182218-896-9f346a.zip` — `13-r1-resource-metadata` PENDING; CRC 8/8.
  SHA-256: `cdc9699f4eb40b208022136e6045303fd400f13a5bd2b3a34a7264cc6fff4a1f`
- `results-stage10-Transfer-20261201-182545-357-df99c7.zip` — `10-ordinary` PENDING; CRC 8/8.
  SHA-256: `7d6d08d9ae00543af0a02c62b81add775d6df8a3109f5db01fa992e308fe14ef`
- `results-stage10-Renew-20261201-182616-953-af1d82.zip` — `10-renew` PENDING; `10-expired` PENDING; CRC 8/8.
  SHA-256: `371d35cedc3d2d6fa1cdb1133e5c78206d9c9015ddac50c76d7134a487461500`
- `results-stage10-Export-20261201-182709-334-19e0ae.zip` — `10-cache-probe` PASS; `10-export` FAIL; CRC 8/8.
  SHA-256: `ce0f8d00406825462ee5fdd54cfee5014e96dc642c56d0112f5da7ee1d213ddf`
- `results-stage10-Export-20261201-183407-194-7250a5.zip` — `10-cache-probe` PASS; `10-export` FAIL; CRC 8/8.
  SHA-256: `dd4ad17bdcf23f279834a03e0cfb62942b9b0b039b2161271612ffe3bf4cc8fe`
- `results-stage10-Transfer-20261201-184446-443-1677ec.zip` — `10-ordinary` PASS; CRC 8/8.
  SHA-256: `4da7818de5bd858690ffa0e7b16d819deffb4bcc2e0132745500d702bdf511bc`
- `results-stage10-Export-20261201-184525-162-97aa86.zip` — `10-cache-probe` PASS; `10-export` FAIL; CRC 8/8.
  SHA-256: `82d4952beb04037176f55b1e2132f25cf18c65737e282d3e4a6fbbba51b86be6`
- `results-stage10-Transfer-20261201-184601-392-d7e4e4.zip` — `10-ordinary` PASS; CRC 8/8.
  SHA-256: `e93586008a5eb5d05d1ff593596ad58d7bd4412c2d5a44ad3a6a0ca8f54b887f`
- `results-stage10-Export-20261201-184641-667-ab062a.zip` — `10-cache-probe` PASS; `10-export` FAIL; CRC 8/8.
  SHA-256: `c72daf672624f0d78da0c3d68eb8576f69e0806b02b4966c21a9e9c5c61ada19`
- `results-stage10-Renew-20261201-193111-894-9a747d.zip` — `10-renew` PENDING; `10-expired` FAIL; CRC 8/8.
  SHA-256: `03f79eb82f6d16b285114ac70458db13bd7dcdb3f2143bcd71184e2d75f24858`
- `results-stage10-Install-20261201-195645-929-93c0a6.zip` — `10-wua-install` PASS; CRC 15/15.
  SHA-256: `c9689f4d588c493ef19dc4e6b513f7873b2d7e92441402abf2b0bdf90ee70316`
- `results-stage10-Install-20261201-195701-955-a7cc25.zip` — `10-wua-install` PASS; CRC 15/15.
  SHA-256: `499fa288c5db4122716ffb11502502a06c355e7f62a543ffe97da932e0a88896`
- `results-stage10-Classic-20261201-200240-101-fb4123.zip` — `10-classic-install` FAIL; CRC 24/24.
  SHA-256: `2570e655ffa5e87d277a3734aaf9efe10b1d205f21a95d3e7f5622f624d40d47`
- `results-stage10-Dependency-20261201-202737-013-25e42b.zip` — `10-dep-file` PASS; CRC 17/17.
  SHA-256: `56dfc2b0fc55babba79a8ef9cc1552c1cfe25d95bb292605067b5e49d861011b`
- `results-stage10-Deploy-20261201-203501-624-c7a1fe.zip` — `10-deploy` FAIL; CRC 17/17.
  SHA-256: `0353d9cd628dc75fea45de3ff5f85c8adf245be236d9b08dc6f43ca7e1adbf9c`
- `results-stage10-Resolution-20261201-204114-735-201f91.zip` — `10-dep-resolution` FAIL; CRC 8/8.
  SHA-256: `d31598885d3dac65c201fca1a0ca9262d7bf81c119f9dd3423b6d5bf29038930`
- `results-stage10-Failure-20261201-230455-596-da6c08.zip` — `10-network` FAIL; CRC 8/8.
  SHA-256: `ffc901016310406b77ae0024500805137862643f7e8f9040c5e77de062a9e889`
- `results-stage10-Failure-20261201-231029-335-354102.zip` — `10-service` PASS; CRC 11/11.
  SHA-256: `1a164bad142b7e06a012ceea9450ee4bc16609068f98c745925642720175db91`
- `results-stage10-Failure-20261201-231833-705-9963ba.zip` — `10-disk` FAIL; CRC 8/8.
  SHA-256: `dabfc2cd14f9efe8591ef3849ce6344a2a7e298917dea44ecab08d5353d1bef0`
- `results-stage10-Observe-20261202-081726-858-ee11f9.zip` — `10-effect` PENDING; CRC 30/30.
  SHA-256: `c2b3748503d8f19a8bcbb91e2ce2e67996582e312ed73989487726dce34f2f32`
- `results-stage10-Observe-20261202-082329-316-b39630.zip` — `10-effect` PENDING; CRC 29/29.
  SHA-256: `042e7bd4a65c003073c690f46d689d3a523299cc9acc96aa2094da04c4b0a522`
- `results-stage10-Renew-20261202-083106-002-550799.zip` — `10-renew` PASS; `10-expired` PASS; CRC 8/8.
  SHA-256: `dc21ef1f3d777686bcee5fb171696a6899070e624eb412d46d93aac248e2933f`
- `results-stage10-ManualClassic-20261202-085434-843-8f9415.zip` — `10-classic-manual` FAIL; CRC 17/17.
  SHA-256: `60f2aca6d811706edf8fa513502e36345b1ec072d6cd8c1a82f7fa9d465b3cf2`
- `results-stage10-ManualClassic-20261202-090024-218-1d3bfa.zip` — `10-classic-manual` FAIL; CRC 14/14.
  SHA-256: `90489bc38098864c81192a71b301ce4486af9340131845cdd0cc13a15b98f215`
- `results-stage10-ManualClassic-20261202-090523-335-6f0549.zip` — `10-classic-manual` FAIL; CRC 24/24.
  SHA-256: `e46eea67d172264a1d3bd1cdc013de681c941ebf235741a3bcf9b3cc5ee73535`

- `results-stage10-Export-20261202-095541-767-3bdd9c.zip` — `10-cache-probe` PASS; `10-export` PASS; CRC 8/8.
  SHA-256: `2ae10fc3621b99722b02a04e51bee146a707a4d2bf644c364321ba0ddde790de`
- `results-stage10-Archive-20261202-095852-228-82dffd.zip` — `10-reuse` PASS; `10-content-conflict` PASS; CRC 11/11.
  SHA-256: `3dd0fdc5b3ccef16effe3963b3daef093b3a8b0d12f3389b35a96493e7dc95b7`
- `results-stage10-Failure-20261202-100305-182-7f50ec.zip` — `10-disk` PASS; CRC 11/11.
  SHA-256: `384587a5e73143b2eb80974d3e3d67aa20ecc10aa23ca49aaf00a54f6d79347f`

**Koniec raportu — resume: 34 PASS / 4 FAIL / 4 PENDING; FIX-01–15 zatwierdzone (FIX-11 zawężony), R1 oczekuje nowej regresji; A aktywne; następny krok `10-uninstall` — świeży odczyt kwalifikujących się ofert.**
