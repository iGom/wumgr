# Odbiór CLI i TUI przez właściciela

Punkt odniesienia dla tego pakietu określa `build.json` z pełnym SHA źródeł i hashami binariów. Wszystkie poniższe próby mają początkowy status `PENDING_MANUAL_VALIDATION`. Platformą jest dotychczasowy zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z systemowym C: na ReFS i bez obu aplikacji Store. Zapisz rzeczywisty build, także po kolejnej aktualizacji. Wystarczy jedno wykonanie na głównym systemie.

## Jedna sesja PowerShell 7

Rozpakuj ZIP. Otwórz zwykły Windows Terminal w katalogu obok `build.json`. Uruchom poniższe polecenie.

```powershell
.\Invoke-ManualValidation.ps1 -WithTui
```

Skrypt weryfikuje hashe, tworzy osobny roboczy katalog danych, przeprowadza 15 prób CLI i na końcu otwiera właściwe TUI w tym samym terminalu. Opcja bez `-WithTui` umożliwia wykonanie części CLI i późniejsze dokończenie TUI z tym samym katalogiem danych. Dla przykładu, wybierz ścieżkę podaną dla tego przebiegu.

```powershell
$env:WUMGR_WORKSPACE = (Resolve-Path '.\workspace-<znacznik-z-tego-przebiegu>').Path
.\app\wumgr.exe
Remove-Item Env:WUMGR_WORKSPACE
```

| Próby CLI | Oczekiwana obserwacja |
|---|---|
| 01–03 | Pomoc daje jeden dokument JSON i kod 0. Nieprawidłowe polecenie daje kod 2. Start z pustymi argumentami i przekierowanym terminalem kończy się kodem 2. |
| 04–07 | Plan AU opisuje wymaganą elewację. Zmiana ustawienia bez zgody zwraca 2 i pierwotna wartość pozostaje dostępna. Applications podaje kod 4 z identyfikatorem Stage 06. |
| 08–10 | Zarejestrowane źródła zawierają Windows Update. Skan lokalnych metadanych zwraca tablicę i log na stderr. Kolejny proces odczytuje zapisane sterowniki. Liczba ofert zależy od aktualnego stanu WUA. |
| 11–15 | Przekierowana lista ma nagłówek TSV. Cache historii daje tablicę. Odczyt polityk obejmuje Store, odczyt SCM ma stan/typ startu, Overview identyfikuje kontekst. |

## Klawiatura i ekran

Uzupełnij sześć wierszy `results-*/tui.csv` wpisem PASS/FAIL i krótkim opisem obserwacji. W razie braku odpowiednich danych pozostaw konkretną próbę jako `PENDING_MANUAL_VALIDATION`.

| Wiersz | Kroki i oczekiwany wynik |
|---|---|
| navigation-resize | F2 przełącza wszystkie dziewięć sekcji. Zmień szerokość poniżej 88 kolumn i ponownie ją zwiększ. Aktywna sekcja jest dostępna w obu rozmiarach. Applications opisuje etap 06. |
| filter-sort-select | Wybierz dwie dostępne oferty spacją. Ctrl+F zawęża tabelę, F3 zmienia kolejność, Ctrl+G grupuje. Po usunięciu filtra te same ID nadal są wybrane. Ctrl+D czyści wybór. |
| details-copy | W History lub Drivers naciśnij Enter. Porównaj tytuł, ID, stan i wersje z CLI. Ctrl+C w tabeli kopiuje ID. Przy braku wersji odnotuj puste pole. |
| confirmation-cancel | W Settings wybierz `notify`, F6 → edycja, wpisz drugą wartość i wybierz Cancel w potwierdzeniu. Ponownie odczytaj `settings get notify` w tym samym katalogu. Wartość jest pierwotna. |
| refresh-progress | Windows Updates → F6 → skan lokalnych metadanych, obserwuj status i wynik. F8 pokazuje ostatni wynik i log. Jeżeli skan trwa dostatecznie długo, F9 żąda anulowania. Zapisz faktyczny wynik. |
| exit-terminal | F10 kończy TUI i zwraca do tej samej sesji PowerShell. Zanotuj ewentualne problemy z buforem, klawiaturą lub powrotem. |

Zwróć katalog `results-*` obejmujący `manual.json`, strumienie CLI i wypełniony `tui.csv`. Katalog roboczy `workspace-*` zawiera pełny cache i może zawierać podpisane URL. Przed publikacją można zanonimizować lokalne ścieżki lub SID w kopii wyników. Skan wykorzystuje lokalne metadane systemu, bez pobierania pakietów. Skrypt wykonuje odczyty i plany. Zapis polityk, trwały harmonogram, ukrywanie, instalacja i inne przypadki zmieniające system mają osobne próby przypisane w roadmapie do odpowiednich etapów i końcowej regresji Stage 10.

Pełna składnia CLI i skróty klawiatury są w dołączonym [CLI.md](CLI.md).
