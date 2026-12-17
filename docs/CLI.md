# WuMgr · CLI Reference

`wumgr.exe POLECENIE [ARGUMENTY] [OPCJE]`. Poniższe formy podawaj po nazwie programu. `--help` wyświetla skróconą składnię. Przykłady używają PowerShell.

```powershell
$wu = '.\app\wumgr.exe'
& $wu context --json
& $wu updates search --local --scope both --json --non-interactive 2>progress.log >result.json
$exit = $LASTEXITCODE
$result = Get-Content -Raw result.json | ConvertFrom-Json
$result.searches
```

## Automatyzacja

`--json` wysyła pojedynczą odpowiedź na stdout. `--verbose` włącza dodatkowe informacje o postępie na stderr. Zachowaj kod procesu zaraz po wywołaniu. Sprawdzaj `schemaVersion`, `exitCode`, `code`, `message`, `data`, `rebootRequired` oraz zależnie od komendy `context`, `searches`, `applications`, `metadataIssues` i `operation`. Kod 5 może towarzyszyć użytecznym danym.

| Exit | Znaczenie |
|---|---|
| 0 | Powodzenie żądanej operacji, w tym samego planu |
| 1 | Błąd wykonania |
| 2 | Niepoprawne żądanie lub brak wymaganego potwierdzenia |
| 3 | Uprawnienia lub niedozwolony kontekst |
| 4 | Brak pasującego obiektu, usługi lub obsługi zakresu |
| 5 | Częściowe wykonanie albo konflikt |
| 6 | Zajętość |
| 130 | Anulowanie |

`--non-interactive` oraz `--json` wyłączają pytania. `--dry-run` zwraca plan zmiany. `--yes` potwierdza zmianę, `--accept-eula` akceptuje licencję WUA. `--expect-user SID` sprawdza token wykonujący, `--workspace PATH` wybiera katalog danych. Używaj pełnego ID z wyniku (źródło, UpdateID, rewizja, zakres i SID). Kopiuj je w całości. W poleceniach zbiorczych podaj kolejne ID lub powtórz `--id ID`.

## Windows Update, sterowniki i CBS

| Polecenie | Zakres |
|---|---|
| `context`, `overview`, `diagnostics` | Token, podsumowanie i stan środowiska |
| `sources list`, `sources register GUID`, `sources remove GUID` | Dostawcy WUA |
| `updates search`, `drivers search` | `--source NAZWA_LUB_GUID`, `--scope machine\|current\|both`, `--local`, `--cab`, `--refresh-cab` lub `--superseded` według rodzaju zapytania |
| `updates list`, `drivers list`, `installed list`, `hidden list`, `history list` | Wykazy. Zamiast `list` użyj `show ID` dla szczegółów |
| `download ID…`, `install ID…`, `uninstall ID…`, `hide ID…`, `unhide ID…` | Operacje na wskazanych ofertach. `--manual` wybiera obsługiwaną ścieżkę ręczną |
| `cbs list`, `cbs show PAKIET`, `cbs remove PAKIET` | Pełna tożsamość pakietu serwisowego z CBS. Sprawdź kwalifikację, plan i wymaganie restartu |

Opcje widoku obejmują `--cached`, `--filter TEKST`, `--desc`, `--group` i `--sort` z wartością `title`, `date`, `size`, `kb`, `state`, `kind`, `source`, `current`, `available` albo `category`. Odczyt lokalnych metadanych WUA przez `--local` różni się od odczytu migawki WuMgr przez `--cached`.

## AppX, MSIX i DCAT

```powershell
& $wu apps registered --json
& $wu apps updates --market GB --locale en-GB --json
& $wu apps search --local --product-id 9MWPM2CQNLHN --scope current --json
& $wu apps graph --raw --json
```

- `apps list` i `apps show ID [--raw]` pokazują pakiety i szczegóły. `apps registered [--user SID]`, `apps users [--user SID]` oraz `apps provisioned` opisują rejestrację, stany użytkowników i provisioning.
- `apps updates` zestawia wersje. Dostępne są `--local`, `--cached` oraz `--no-catalog`. W `apps search` użyj jednego selektora, np. `--pfn PFN`, `--product-id ID`, `--category GUID` (też `--app-category`, można powtórzyć), `--update-id GUID [--revision N]`. Możesz wybrać `--superseded` lub `--no-superseded`. `apps graph` przyjmuje zakres `machine` albo `current`. `--raw` pozwala obejrzeć dodatkowe oferty WUA.
- `apps urls LIŚĆ…` odczytuje zasoby. `apps download LIŚĆ… [--force]` pobiera je. `apps renew LIŚĆ…` odnawia zasoby. `--show-urls` ujawnia podpisane URL przy odczycie lub odnowieniu. Limity pobierania i odnowienia to `--no-progress-seconds N` i `--download-timeout-seconds N` (1–86400).
- `apps export LIŚĆ… --out KATALOG` korzysta z cache. `apps verify --file PLIK` sprawdza lokalny pakiet. Podaj znane `--sha256 HEX`, `--size BAJTY`, `--block-map XML`. `--no-network` pozwala ograniczyć weryfikację do danych lokalnych.
- `apps download KORZEŃ --install-root` przygotowuje dokładny korzeń z zależnościami. `apps install KORZEŃ` zleca instalację. `apps install-status KORZEŃ [--no-network]` sprawdza wynik i rejestrację. Zachowaj ID, SID oraz workspace.
- `apps deploy --file PLIK [--dependency PLIK …]` wdraża pakiet lokalny. Powtórz opcję dla kolejnych zależności. Zweryfikuj pliki i przejrzyj plan przed zatwierdzeniem.

## Polityki, usługi, zadania i narzędzia

```powershell
& $wu policies list --json
& $wu policies plan store disable --json
& $wu policies history --json
& $wu jobs list --json
```

`policies get NAZWA` odczytuje stan. `policies plan NAZWA WARTOŚĆ` pokazuje zmiany. `policies apply NAZWA WARTOŚĆ` wykonuje je po potwierdzeniu. `policies restore GUID --dry-run` pozwala przed odtworzeniem sprawdzić konflikty. Do właściwego odtworzenia służy `policies restore GUID --yes`. Przy błędzie częściowym zachowaj GUID oraz historię kroków.

| Nazwa | Wartości |
|---|---|
| `au` | default, disabled, notify, download, scheduled, scheduled/DZIEŃ/GODZINA (0–7 i 0–23), managed |
| `drivers` | default, allow, exclude |
| `store` | default, allow, disable |
| `hide-page`, `block-ms` | odpowiednio default / hide oraz default / block |
| `wsus` | default albo adres HTTP(S) |
| `wu-service`, `disable-au-services` | enable, disable |
| `reserved-storage` | enabled, disabled |
| `pfn` | allow, block. Podaj też `--pfn RODZINA`. Dostawca urządzenia wymaga SYSTEM |

`service status`, `service enable` i `service disable` dotyczą usługi Windows Update. `session elevate` prosi o odrębną sesję administratora w terminalu interaktywnym. `settings get [NAZWA]` i `settings set NAZWA WARTOŚĆ` obsługują ustawienia. `jobs check` wykonuje sprawdzenie, `jobs schedule` przyjmuje daily, weekly, monthly albo logon, `jobs clear` usuwa harmonogram. Do obsługi narzędzi służą `tools list`, `tools run ID`, `tools hook OnStart` i `tools hook OnClose`.

[Przewodnik użytkownika](USER.md)
