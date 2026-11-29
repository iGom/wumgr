# WuMgr w terminalu

Uruchom `app\wumgr.exe` w terminalu Windows. Bez argumentów program otwiera TUI. Każda niepusta lista argumentów wybiera CLI. Pojedynczy plik ZIP zawiera aplikację self-contained i zależności dla x64. Rozpakuj całość do jednego katalogu.

## Polecenia CLI

W przykładach PowerShell bieżącym katalogiem jest rozpakowany pakiet.

```powershell
$wu = '.\app\wumgr.exe'
& $wu --help
& $wu sources list --json
& $wu updates search --source 'Windows Update' --local --verbose --json
& $wu drivers list --cached --sort available --desc --json
& $wu history list --cached --filter Defender
$reply = & $wu hidden list --cached --json | ConvertFrom-Json
if ($reply.data.Count) {
    $id = $reply.data[0].id
    & $wu hidden show $id --cached --json
    & $wu unhide $id --dry-run --json
}
```

| Polecenie | Działanie |
|---|---|
| `overview`, `diagnostics` | Build, architektura, token i SID, katalog danych, liczność ofert, źródła, stan restartu oraz zadanie. `--cached` pomija połączenie z WUA. |
| `sources list`, `sources register GUID`, `sources remove GUID` | Lista zarejestrowanych usług i ich identyfikatorów. Zapis rejestracji wymaga potwierdzenia i uprawnień. |
| `updates`, `drivers`, `installed`, `hidden` + `list`, `search` lub `show ID` | `list` odczytuje widok ofert, `search` skanuje i zapisuje nowy inwentarz, `show` zwraca metadane i znane URL. Windows Updates obejmuje oferty oprogramowania, Drivers obejmuje sterowniki, Installed i Hidden obejmują oba typy. |
| `history list`, `history show ID` | Odczyt zdarzeń WUA lub ostatniego cache przy `--cached`. Wiele zdarzeń może dotyczyć tej samej rewizji. |
| `download`, `install`, `uninstall`, `hide`, `unhide` + pełne ID | Wybór kilku ID jako argumentów lub przez powtarzany `--id`. Każde ID zawiera źródło, GUID aktualizacji, rewizję, zakres i SID. Jedna operacja dotyczy jednego źródła i kontekstu. |
| `policies list`, `policies plan NAZWA WARTOŚĆ`, `policies apply NAZWA WARTOŚĆ` | Odczyt i plan/zapis istniejących polityk. Dostępne wartości pokazuje pole `kind`. Dla `au` można podać `scheduled/DZIEŃ/GODZINA` (0–7, 0–23). |
| `service status`, `service enable`, `service disable` | Stan i tryb startu `wuauserv` oraz jawne zmiany przez SCM. |
| `settings get [NAZWA]`, `settings set NAZWA WARTOŚĆ`, `settings import ŚCIEŻKA` | Lokalna konfiguracja. Import przenosi rozpoznane wartości sekcji Options z dotychczasowego `wumgr.ini`. Reguły i tłumaczenia są odczytywane z osobnych plików. |
| `jobs list`, `jobs check`, `jobs schedule daily\|weekly\|monthly\|logon`, `jobs clear` | Wykonanie pojedynczego skanu, ostatnie wyniki, konfiguracja i usunięcie zadania bieżącego użytkownika. Zadanie działa na zwykłym tokenie podczas zalogowania i uwzględnia `idle-minutes` oraz `notify`. Po przeniesieniu EXE zapisz harmonogram ponownie. |
| `tools list`, `tools run ID`, `tools hook OnStart\|OnClose` | Rozpoznane narzędzia właściciela z katalogu Tools, zapisane polecenia i hooki uruchamiane na zwykłym tokenie. Ustawienie `hooks=1` włącza skonfigurowane hooki przy otwarciu i zamknięciu TUI. |
| `session elevate` | Na życzenie użytkownika otwiera osobną sesję TUI z normalnym monitem UAC. Dla automatyzacji wybierz odpowiedni token przed startem procesu. |
| `apps list\|search\|show`, `export`, `renew`, `policies restore` | Zwracają status dostępności z numerem etapu. Natywny graf aplikacji przypisano do 06, eksport/odnowienie do 08 i dokładne odtworzenie polityki do 09. |

### Wybór danych i sposobu wykonania

- `--source NAZWA_LUB_GUID` wybiera zarejestrowaną usługę. `--local` przeszukuje lokalne metadane WUA. `--cab` używa katalogu `Updates\wsusscn2.cab`. `--refresh-cab` pobiera ten katalog przed skanem. Rejestracja usługi CAB wymaga administratora. `--superseded` obejmuje zastąpione pozycje.
- `--cached` wybiera zapisany inwentarz. `--filter TEKST` wymaga dopasowania wszystkich słów w danych wiersza. `--sort` przyjmuje `title,date,size,kb,state,kind,source,current,available,category`. `--desc` odwraca kierunek, `--group` grupuje kategorie po sortowaniu.
- `--dry-run` zwraca plan przed połączeniem z WUA i przed zapisem. `--yes` potwierdza wybraną operację, `--accept-eula` osobno zezwala WUA na przyjęcie wymaganej licencji. `--manual` wybiera istniejącą ścieżkę ręcznego transferu/instalacji. Instalacja rozpoczyna się po pomyślnym pobraniu całego wyboru.
- `--json` daje jeden dokument UTF-8 na stdout również przy błędzie. Pola główne to `schemaVersion`, `exitCode`, `code`, `message`, `data`, `rebootRequired` i opcjonalny wynik operacji `operation`. `--verbose` kieruje log i postęp na stderr. Przekierowana zwykła lista ma nagłówek TSV. `--non-interactive` wyłącza pytania, a brak potwierdzenia zapisu kończy wywołanie kodem 2. Także przy przekierowaniu lub JSON instalator WUA otrzymuje ustawienie cichej instalacji i wyłączenie pytań o źródło. WUSA otrzymuje `/quiet`; kod nieobsługiwanej kombinacji przełączników zwraca system. Narzędzia oznaczone jako interaktywne wymagają interaktywnego wywołania. Ctrl+C anuluje bieżącą operację.
- `--workspace ŚCIEŻKA` wybiera dane jednego wywołania CLI. Zmienna `WUMGR_WORKSPACE` działa także z TUI. Domyślna kolejność wyboru obejmuje dane przy aplikacji, istniejący katalog `Downloads\WuMgr`, następnie `%LOCALAPPDATA%\WuMgr`. Reguły KB są w `Updates.ini`, cache w `Updates\inventory.v1.json`, a historia starszej instalacji może pochodzić z `Updates\updates.ini`.
- W polach wersji wartość `null` oznacza brak danych. Dla sterownika pojedyncza czteroczłonowa wersja w tytule WUA ma oznaczenie źródła. Bieżąca wersja pochodzi z pasującego urządzenia PnP przy jednoznacznym odczycie. Numer rewizji WUA jest osobną częścią ID.

| Kod procesu | Znaczenie |
|---|---|
| 0 | Wynik, skuteczne wykonanie lub plan |
| 1 | Błąd wykonania, szczegóły w odpowiedzi |
| 2 | Argumenty, brak terminala, potwierdzenia lub wymagana zgoda EULA |
| 3 | Uprawnienia, niewłaściwy kontekst lub niedostępna interaktywna elewacja |
| 4 | Niedostępne źródło, usługa, możliwość lub tożsamość |
| 5 | Wynik częściowy, sprawdź poszczególne pozycje i HRESULT |
| 6 | Inna operacja zajmuje backend |
| 130 | Anulowanie |

### Migracja skrótów oryginalnej aplikacji

`-update`, `-online [źródło]` i `-offline download|no_download` wybierają odpowiedni skan; odświeżenie CAB wymaga potwierdzenia. `-tray` odpowiada pojedynczemu sprawdzeniu w tle. Stały harmonogram ustawia się przez `jobs schedule`. `-onclose` bez wartości wybiera skonfigurowany hook OnClose, który wymaga potwierdzenia. Komendę znaną z historycznego `-onclose [cmd]` można zapisać w tym hooku albo wykonać w skrypcie po zakończeniu procesu WuMgr. Rozruch jako administrator korzysta z jawnego `session elevate` lub terminala z odpowiednim tokenem.

### Klawiatura TUI

| Klawisz | Działanie |
|---|---|
| F1, F2, Tab / Shift+Tab | Pomoc, wybór sekcji, przejście między kontrolkami. Przy wąskim terminalu F2 udostępnia wszystkie sekcje. |
| Ctrl+F, F3, Ctrl+G | Filtr, sortowanie/odwrócenie kierunku, grupowanie według kategorii. |
| Spacja, Ctrl+A, Ctrl+D | Przełącz bieżącą ofertę, zaznacz widoczne, wyczyść wybór. Zmiana filtra zachowuje wcześniej zaznaczone ID. |
| Enter, Ctrl+C | Szczegóły pod kursorem i skopiowanie ID. W menu działań dostępne jest kopiowanie URL. |
| F4, F5, F6 | Wybór usługi, odświeżenie bieżącej sekcji, działania na wyborze i ustawieniach. |
| F8, F9, F10 | Ostatni wynik i log, anulowanie bieżącego zadania, zamknięcie. |

Podczas skanu F9 wysyła żądanie anulowania. TUI pokazuje postęp całej partii i aktualnej pozycji, jeśli backend go udostępnia. Wróć do tej samej sesji przez okno terminala. Zakończenie TUI pozostawia niezależne zaplanowane sprawdzanie i jego zapisane wyniki dostępne z `jobs list`.
