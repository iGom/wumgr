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
| `apps list`, `apps search`, `apps graph`, `apps show` | Inwentarz pakietów, wyszukiwanie DCAT, graf i szczegóły dla bieżącego konta. |
| `export`, `renew`, `policies restore` | Transfer i odnawianie URL przypisano do Stage 08, odtwarzanie polityk do Stage 09. |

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

## Applications · natywne AppX/MSIX i DCAT

`apps list` odczytuje bieżące rejestracje z systemowego PackageManager na koncie procesu. `apps search` wykonuje zapytanie WUA w `CurrentUserOnly`. Bez przełącznika korzysta z DCAT online. `--local` ustawia WUA Online=false i odczytuje lokalne metadane DCAT. `--cached` otwiera ostatnią zapisaną przez WuMgr obserwację danego SID. Oddzielne znaczniki czasu opisują źródło wersji zainstalowanej i oferowanej. Każde wyszukiwanie zastępuje ostatni graf tego użytkownika po otrzymaniu wyniku.

```powershell
$wu = '.\app\wumgr.exe'
& $wu apps list --json
& $wu apps list --cached --filter 'Microsoft.GamingServices' --json
& $wu apps search --local --product-id 9MWPM2CQNLHN --verbose --json
& $wu apps search --app-category f2ea4abe-4e1e-48ff-9022-a8a758303181 --dry-run --json
& $wu apps graph --cached --raw --json
& $wu apps graph --cached --product-id 9NBLGGH4SVJT --json
$g = & $wu apps graph --cached --json | ConvertFrom-Json
if ($g.data.roots.Count) { & $wu apps show $g.data.roots[0] --cached --json }
& $wu apps search --local --update-id 2d428cd9-07b5-427c-9d5b-1afc7f932fa5 --revision 1 --json
```

| Polecenie lub pole JSON | Znaczenie |
|---|---|
| `apps search [--local] [--superseded]` | Bez selektora skan obejmuje oferty zainstalowane i dostępne. Jeden selektor może wskazać `--product-id`, `--pfn`, `--update-id` z opcjonalnym `--revision` lub grupę do 32 opcji `--category` / `--app-category`. Kategorie są łączone przez OR. Zapytanie celowane uwzględnia potencjalnie zastąpione aktualizacje. |
| `apps search --pfn PFN` | Dla Gaming Services znane powiązanie wybiera kategorię R1. Dla innych rodzin Core filtruje pełny skan po potwierdzonej rodzinie. Lista zawiera bezpośrednie dopasowania. Graf pokazuje ich gałęzie zależności, współdzielone dzieci i ewentualną ścieżkę przez niezidentyfikowany kontener. |
| `apps search --product-id ID` | Dla Gaming Services znana kategoria pozwala zawęzić zapytanie WUA. Dla innego 12-znakowego Product ID Core wyszukuje szerzej i porównuje dokładny identyfikator z metadanymi. Brak dopasowania w udanym natywnym skanie tego produktu daje kod 4. Zmiana selektora zapisanego grafu może zwrócić pusty widok. |
| `apps graph`, `apps show ID` | Graf i szczegóły ostatniej obserwacji zawierają źródło, zakres, rewizje, korzenie, krawędzie oraz dowód klasyfikacji. ID rejestracji ma postać `appx/SID/PackageFullName`. Oferta ma pełne ID `service/update/revision/scope/SID`. |
| `apps search --update-id GUID --revision N` | Lista zawiera tylko dokładne dopasowanie. Przy pominięciu rewizji może zawierać kilka rewizji tego GUID. |
| `apps graph --cached [selektor]` | Projekcja zapisanej odpowiedzi według PFN, Product ID, kategorii lub ID/rewizji. `directMatches` identyfikuje dopasowania, a `nodes` i `edges` opisują graf z kontekstem. `plan` opisuje pierwotne zapytanie WUA, `selector` bieżący widok. |
| `apps graph --raw`, `apps show ID --raw` | Pełny zbiór odczytany z WUA, w tym dodatkowe produkty zwrócone mimo selektora. Dostępne także przez F6 w Applications. Odczyt migawki nie zmienia jej zawartości. |
| `registeredDependencies` na krawędzi Dependency | Pełna nazwa zarejestrowanego rodzica i konkretne tożsamości jego zależności z PackageManager. Wersja i architektura rejestracji dotyczą bieżącego użytkownika. Pole oferowanej wersji wymaga własnego dowodu WUA lub dokładnej rewizji R1. |
| `applications` | `rawCounts`, `focusedCounts` i `directMatchCount` pokazują rozmiar odpowiedzi WUA i projekcji. Provider, rzeczywisty SID, zakres, źródło odczytu, czasy obserwacji, liczba wierszy, zapytanie i szczegółowe problemy. W wyniku częściowym kod 5. |
| `metadata.contents` | Host, identyfikator zasobu, zaobserwowane informacje o kompresji i czasie wygaśnięcia. Historyczne archiwum i mapa bloków mają oddzielne role. Pozostałe zasoby mogą mieć klasyfikację Unknown. |
| Applications w TUI | F4 ustawia selektor i tryb skanu, F5 odświeża aktualny widok. F6 przełącza inwentarz bieżący/zapisany i otwiera drzewo grafu. Enter otwiera szczegóły, Space zaznacza według pełnego ID. |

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
