# Stage 08 · zestaw walidacyjny win-x64

Rozpakuj wewnętrzny `WuMgr-Stage08-win-x64.zip` do jednego katalogu na głównym LTSC/ReFS. W PowerShell 7 x64 przejdź do tego katalogu. Zestaw działa z dołączonym runtime. Każde wywołanie skryptu zakłada osobny workspace i katalog `results-stage08-*`. Odbiór nowych przypadków ma status `PENDING_MANUAL_VALIDATION`.

## Jedna sesja z Gaming Services

Poniższe wywołanie w kontekście użytkownika obejmuje odczyt lokalny, porównanie przed/po, wymuszony transfer już zainstalowanej rewizji przez operację odnowienia, eksport i weryfikację. `-Renew` może pobrać cały pakiet. Skrypt wymaga osobnej decyzji o instalacji. Podaj `-AcceptEula` wyłącznie po decyzji o akceptacji wymaganej licencji WUA.

```powershell
.\Invoke-Validation.ps1 -Renew -Export -ArchiveDirectory C:\WuMgrArchive
```

Wariant z zewnętrzną mapą z R1, jeśli posiadasz ten plik, dodaje porównanie 6270 bloków. Możesz od razu użyć tego wariantu zamiast pierwszego.

```powershell
.\Invoke-Validation.ps1 -Renew -Export -ArchiveDirectory C:\WuMgrArchive -BlockMap C:\WuMgrReference\BlockMap.xml
```

Sam skrypt bez przełączników zmiany stanu odczytuje dostępne metadane i sprawdza plany. `-Download` wybiera zwykły download, `-ForceDownload` wymusza transfer bez osobnej próby odnowienia. Do sprawdzenia już wyeksportowanego pliku wystarczy `-VerifyFile C:\...\pakiet.msixbundle -Sha256 <hex> -Size <bajty>`. Przekazany hash, rozmiar i mapa muszą dotyczyć wskazanego pliku. Dla opcji eksportu i weryfikacji tego samego pliku wszystkie te wartości są wspólne.

### Wybór dokładnej rewizji

```powershell
$wu = '.\app\wumgr.exe'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$svc = '855e8a7c-ecb4-4ca3-b045-1dfa50104289'
$r1 = "$svc/cff62ecb-d462-49e8-b855-731da2cd6b0b/1/CurrentUserOnly/$sid"
& $wu apps urls $r1 --no-network --json
& $wu apps download $r1 --force --dry-run --json
& $wu apps export $r1 --out C:\WuMgrArchive --no-network --dry-run --json
```

Domyślny liść należy do Gaming Services 39.119.20001.0. Gdy WUA usunął go z lokalnych metadanych, zapisz `identity_missing` i pozostaw próbę R1 otwartą. Dla innych ofert użyj `apps search --local --pfn <PFN>` oraz `apps graph --json` w tej samej przestrzeni roboczej albo ścieżki **Applications → F6 → Browse selected DCAT graph**. Wybierz pełny identyfikator liścia i przekaż go skryptowi przez `-ContentId`. ID zawiera usługę, UpdateID, rewizję, zakres i SID. W grafie TUI można zaznaczyć kilka liści, także jawnie wybrane zależności.

| Operacja | Polecenie i oczekiwany wynik |
|---|---|
| Metadane przed transferem | `apps urls ID --no-network --json` zwraca zasoby bieżącego węzła. Pusta kolekcja jest możliwa. `--show-urls` ujawnia pełne adresy na jawne żądanie. Zwykłe logi do zwrotu zawierają wyłącznie identyfikator, host i termin. |
| Selektywne pobieranie | `apps download ID [ID ...] --yes --json`. Każda wybrana rewizja ma oddzielny wynik operacji WUA i wynik pozycji. Przy sukcesie oba zwracają `orcSucceeded`. `--force` ustawia IsForced również dla zainstalowanego liścia. |
| Odnowienie | `apps renew ID --yes --json` wykonuje jeden wymuszony download, po czym powtarza to samo lokalne wyszukanie. `extended_expiry` oznacza późniejszy termin tego samego zasobu. Nowo ujawniony zasób, niezmieniony termin i brak danych mają oddzielne wyniki. `--show-urls` ogranicz do prywatnej sesji. |
| Obserwacja 13-r1-resource-metadata | Po udanym transferze dokładnego R1 oczekujemy zasobu `b2b26bce-e375-489a-81dd-76bfd58c0357` i mapy `98a10cef-19fe-4791-b9d0-55a7b3937903`. Porównujemy odczyty z tej sesji. Wcześniejszy raport R1 jest wzorcem. |
| Eksport z cache | `apps export ID --out C:\WuMgrArchive --yes --no-network --json`. Odnotuj pliki z CopyFromCache, katalog końcowy, manifest pakietu, rozmiar, SHA-256 i wynik zaufania. Sam BlockMap, fragment lub zaszyfrowany kontener nie kwalifikuje się jako zweryfikowany oryginał. Zewnętrzna mapa XML, ZIP albo CAB może zostać podana przez `--block-map`. |
| Weryfikacja | `apps verify --file PAKIET --sha256 HEX --size BAJTY --json`. Oczekiwany wynik obejmuje zerowy kod WinVerifyTrust, obecność podpisu i mapy, kontrolę CRC, wewnętrznych bloków, manifestu i podanych pomiarów. Niezależnie porównaj `Get-FileHash -Algorithm SHA256 -LiteralPath $plik` oraz `signtool verify /pa /v "$plik"`, jeśli masz SignTool. Zachowaj szczegóły polityki zaufania. |
| Instalacja przez WUA | Wybierz buforowaną **ofertę instalacyjną** z tego samego zakresu. `apps install ID --dry-run --json`, następnie po decyzji `apps install ID --yes --json` lub `-InstallOffer ID` w skrypcie. Oczekiwany jest wynik instalatora WUA i ponowny odczyt stanu, ewentualnie wymagany restart. |
| Wdrożenie lokalne | `apps deploy --file MAIN --dependency FRAMEWORK1 --dependency FRAMEWORK2 --dry-run --json` i po decyzji to samo z `--yes` zamiast `--dry-run`. Alternatywnie `.\Invoke-Validation.ps1 -DeployFile $main -Dependencies @($framework1,$framework2)`. Osobny wynik dla zaufania każdego pliku, wynik DeploymentResult, ActivityId, extended HRESULT i stan rejestracji. Dla błędu z identyfikatorem użyj `Get-AppxLog -ActivityId $activity`. |
| WU i sterowniki | `drivers search --json` lub `updates search --json`, następnie `download ID --force --dry-run --json`. Po wybraniu bezpiecznej oferty wykonaj download i osobno zdecyduj o instalacji z cache przez `install ID --yes --json`. Zapisz ID, wersje i powiązanie z urządzeniem. |

Dla znanego R1 porównaj **205431552 B**, SHA-256 `ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab`, rodzinę `Microsoft.GamingServices_8wekyb3d8bbwe`, wersję `39.119.20001.0` oraz 102 wpisy w manifeście bundle. Dla innych rewizji pozostaw ich własne tożsamości i źródła oczekiwanych hashy. Wpisy `archive.v1.json` identyfikują bajty oraz zakres i konto.

## Przerwanie, konflikt i UI

Wypełnij `observations.csv` wyłącznie dla dostępnych przypadków.

- W TUI zaznacz liść i wybraną zależność w grafie. Otwórz F6, sprawdź ID w planie i anuluj pierwsze potwierdzenie. Wykonaj wybraną operację. F8 pokazuje wyniki pozycji, F9 zgłasza anulowanie.
- Przerwij nowy transfer przez Ctrl+C lub F9. Sprawdź status 130 i zachowane wyniki ukończonych pozycji. Ponów brakującą pozycję. Zweryfikowane archiwum powinno pojawić się dopiero po ukończeniu eksportu. Systemowy cache może zawierać części pobrane przez WUA.
- Powtórz sam `apps export` dla tych samych bajtów. Oczekuj tej samej ścieżki i `reused=true`. Inna wersja lub hash ma osobną ścieżkę. Próbę konfliktu zawartości wykonuj na kopii katalogu eksportu. Zmiana bajtu istniejącego pliku ma wywołać błąd bez nadpisania tej kopii.
- W jednym `apps download` podaj istniejący i nieistniejący ID z tym samym SID i zakresem. Oczekuj dwóch identyfikowalnych wyników i exit 5. Gdy pierwsza instancja WuMgr transferuje lub instaluje, druga wykonująca mutację powinna zwrócić exit 6. Awarię usługi lub brak miejsca mierz, jeśli taka konfiguracja jest dostępna. Zapisz natywny błąd i stan archiwum.
- Dla wybranego bezpiecznego pakietu, który rzeczywiście wymaga niezarejestrowanej zależności, sprawdź odmowę osobnej instalacji i zarejestruj ActivityId, jeśli zwrócony. Powtórz z właściwą zależnością. Odczytaj rejestrację właściwego konta. Zapisz woluminy systemu, zainstalowanej aplikacji i eksportu oraz rzeczywiście sprawdzone formaty.

## Wyłącznie otwarte próby Stage 07

W podniesionej sesji administratora i w dostępnej sesji SYSTEM uruchom:

```powershell
.\Invoke-Validation.ps1 -Focus07
```

Skrypt pod SYSTEM sprawdza zwrot `unsupported_search_scope` dla obu zapytań CurrentUserOnly, null dla liczności i zachowany sukces MachineOnly w wyniku łącznym z exit 5. Na obu tokenach porównuje wszystkie pary SID i pełna nazwa dla Staged, zachowuje surowe reprezentacje referencji, przypadki braku wpisu i różnice w obu kierunkach. Wyłącznie dla administratora sprawdza ponownie narzędzie referencyjne provisioningu. Gdy pierwszy dostawca się nie uruchomi lub daje różnice, drugi odczyt używa Windows PowerShell 5.1. Dwa błędy dostawcy pozostają otwartym porównaniem.

Z pierwotnego TUI wybierz **F6 → Open administrator session** na komputerze z Windows Terminal. Zapisz użyty host oraz czytelność nawigacji, tabeli, zaznaczenia, filtrów, paska skrótów i dialogu po zmianie rozmiaru. Do porównania awaryjnego hosta, w dostępnej podniesionej konsoli wykonaj:

```powershell
& "$env:SystemRoot\System32\conhost.exe" (Resolve-Path .\app\wumgr.exe).Path
```

Uzupełnij dwa wiersze czytelności w CSV. Wyniki wcześniej odebranych ról i ochrony SID są zapisane w Stage 07.

Do analizy przekaż katalogi `results-stage08-*` zawierające `manual.json`, stdout/stderr, pomiary referencyjne i wypełniony CSV. Zachowaj archiwa binarne oraz pełne podpisane URL lokalnie. Kody zakończenia obejmują 0 sukces, 1 błąd operacji, 2 dane lub potwierdzenie, 3 uprawnienia/kontekst, 4 niedostępność, 5 wynik częściowy, 6 zajętość i 130 anulowanie.
