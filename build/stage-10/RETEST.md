# Stage 10 · próby po wynikach r5

Na głównym LTSC/ReFS 26300.10075 właściciel uzyskał **38 PASS, 2 FAIL, 2 PENDING**. Osobny retest konfiguracji natywnej ma wynik 9/9. W pakiecie `owner-r4.csv` przypisuje historyczne pomiary do właściwych binariów. Każdy nowy pomiar ma własny source w `build.json`. Próby Windows poniżej mają status `PENDING_MANUAL_VALIDATION`.

## Przygotowanie

Po pobraniu i rozpakowaniu zewnętrznego artefaktu Windows x64 uruchom w PowerShell 7.7:

~~~powershell
$zip = Get-Item .\WuMgr-Stage10-remediation-win-x64.zip
$expected = ((Get-Content .\SHA256SUMS.txt -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash $zip.FullName).Hash -ne $expected) { throw 'SHA-256 pakietu' }
$kit = Join-Path $env:LOCALAPPDATA ('WuMgr Stage10 ' + [guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip.FullName -DestinationPath $kit
Set-Location $kit
(Get-Content .\build.json -Raw | ConvertFrom-Json).source
.\Invoke-Validation.ps1 -Phase Plan
~~~

Jedyną trwającą próbą pozostaje `10-effect` na poprzednim pakiecie. Właściciel odłożył zamknięcie A 3 grudnia. Zmianę okna wyznacza jego decyzja oraz odczyt rzeczywistych polityk. Target, kontrola, wspólne zależności, usługi, sieć oraz aktywne transakcje zachowują warunki tego eksperymentu. Przed B sprawdź stan WpnService oraz polityk. Po A2 lub przerwaniu stosuj ustaloną procedurę odtworzenia globalnego dziennika `bedbd6ff-ce89-4a16-b489-318767630bea` do 2 i obu PFN do 0.

## FIX-07 · jedna sesja w Windows Terminal Canary

W PowerShell uruchom `./Invoke-Validation.ps1 -Phase HostInput` i podaj wersję Canary z okna **About**. Użyj konsoli na pierwszym planie i zwykłego konta. Przez trzy sześciusekundowe okna naciśnij raz klawisz wskazany w bieżącym komunikacie: F2, F3, Ctrl+F3. Zaczekaj na otwarcie właściwego ekranu WuMgr Overview w nowym workspace. Na tabeli użyj kolejno F2, Esc, dwukrotnie F3, następnie Ctrl+F3. Zamknij selektor przez Esc, jeżeli się pojawił. F10 kończy sesję. Potwierdź wykonanie gestów w skrypcie. Do analizy wystarczy wygenerowany ZIP wyników.

| Dowód | Interpretacja |
|---|---|
| `raw/host-input.jsonl` · console-vk / console-vt | Odrębna próba klawiszy w tym samym terminalu. Skrypt zapisuje rozpoznane rekordy F2/F3 albo nazwy dozwolonych sekwencji VT. Sekwencja CSI 1;5R może również oznaczać raport pozycji kursora. Okno i gest właściciela pomagają w interpretacji. |
| driver-key, app-key i manager-table / manager-main / manager-modal | Pokazują, które warstwy zobaczyły klawisz w drugiej próbie. Modalne okno może opóźnić dostarczenie kolejnego callbacku obserwatora. Analizuj obecność zdarzeń i aktywny widok. |
| f3-rendered i sort-chooser w `raw/host-input-summary.json` oraz śladzie | Dwa przeciwne kierunki dla tego samego pola i jedno otwarcie selektora potwierdzają wykonanie poleceń. F2 jest kontrolą. Brak klawisza w jednym z pomiarów pozostaje obserwacją na tej granicy. |

W r5 F3 i Ctrl+F3 działały w conhost. Gesty z Shift w Canary pozostają osobną obserwacją FIX-17. Debug WPN prowadzi właściciel na podstawie `owner-fix13-wpn.md`. Ostatni zmierzony etap to odczyt `ToastNotifier.Setting`, HRESULT `0x80070490`.

## FIX-01 · kolejne kwalifikujące się oferty

Na właściwym koncie użyj pełnego pięcioczęściowego ID nowej oczekującej oferty KB2267602. Rewizja 200 ma już potwierdzoną instalację WUA. Każda z poniższych prób wymaga osobnej dostępnej rewizji. `-AcceptEula` oznacza świadomą zgodę na wymaganą przez ofertę licencję.

~~~powershell
./Invoke-Validation.ps1 -Phase Classic -OfferId $idWua -Apply -AcceptEula
# Przy następnej kwalifikującej się ofercie
./Invoke-Validation.ps1 -Phase ManualClassic -OfferId $idExe -Apply -AcceptEula
~~~

Skrypt zapisuje wynik pozycji, oba odczyty AV/AS, historię WUA, reskan, listę Pending i próbki logu. Dla ścieżki WUA wymagane są HRESULT 0 i zgodny niezależny wpis historii WuMgr. Dla lokalnego EXE wymagany jest kod instalatora 0. W obu przypadkach obie sygnatury mają przejść z konkretnych wersji początkowych do wersji oferty, a dokładna rewizja opuścić Pending po udanym reskanie.

Kolektor czeka na dostępność zdarzeń do 30 sekund po powrocie instalatora, najwyżej 16 odczytów. Zachowuje godzinę utworzenia zdarzenia i godzinę pierwszego odczytu. Para z okresu operacji może zostać odczytana później. Dodatkowe pięć sekund czasu utworzenia służy wyłącznie diagnozie. Stan `post_exit_only`, brak pary oraz odmowa odczytu mają własne wyniki. Zwróć ZIP wyników także po FAIL.

## Po oknach A/B/A2 i przywróceniu ustawień

- **10-network**. W kontrolowanym scenariuszu braku sieci użyj niezależnego liścia z lokalnych metadanych, który wymaga transferu. Uruchom `.\Invoke-Validation.ps1 -Phase Failure -Failure network -OfferId $id -Apply`. Porównaj `0x80240022` całej operacji i `0x80D03805` pozycji z `network_error`. Kolejna komenda powinna działać. Przywróć połączenie. Inna awaria ma własny wynik.
- **Diagnostyka DCAT**. Na koncie faktycznego właściciela wcześniej zmierzonego niezależnego liścia uruchom `.\Invoke-Validation.ps1 -Phase CatalogCompare -OfferId $id -TimeoutSeconds 1800`. Podaj pięcioczęściowy ID z zakresem CurrentUserOnly. Osiem komórek kontroluje online/local, dokładny selektor i supersedence. `raw/selector-cells.json` zachowuje plan, surowe korzenie, rewizje, krawędzie, dopasowania i flagi cache. Skrypt wykonuje wyszukiwania bez pobierania pakietów. Różnica między dwoma odczytami pozostaje obserwacją do analizy.
- **Reserved Storage**. Odrębna, warunkowa próba po właściwej walidacji Stage 10 i decyzji właściciela. Zachowaj niezależny odczyt DISM i początkową wartość. W podniesionym kontekście wykonaj `policies plan reserved-storage enabled --json` dla uprzednio potwierdzonego `disabled`, potem `policies apply reserved-storage enabled --yes --json`. Zachowaj journal, readback WuMgr oraz `DISM.exe /English /Online /Get-ReservedStorageState`. Wykonaj `policies restore ID --dry-run --json`, `policies restore ID --yes --json` i oba końcowe odczyty. Odmowa ma własną fazę i rzeczywisty HRESULT.
- **10-uninstall**. Dopiero gdy pojawi się zatwierdzona rewizja z flagą Uninstallable, wykonaj `.\Invoke-Validation.ps1 -Phase Uninstall -OfferId $id -Apply` i zachowaj wynik ponownego skanu. Ostatnie pomiary wynoszą WU 0/12 oraz MU 0/17.

Pełne polecenia dla historycznych scenariuszy i format dowodów pozostają w [MANUAL.md](MANUAL.md).

## Checkpoint CI — 06.12.2026

Build po częściowym handoffie Enterprise N: FIX-18 (`29b8456`), FIX-01 (`68f2a8f`) i FIX-13 (`553976b`). Uruchomienie CI na życzenie właściciela; nie oznacza zakończenia Stage 10 ani zaliczenia testów natywnych. FIX-10, FIX-07/FIX-17 pozostają do dalszych prac; `10-effect` pozostaje OWNER HOLD.
