# Stage 10 · retesty po checkpoincie r4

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

## Po wdrożeniu nowego pakietu

| Przypadek | Wykonanie | Warunek odbioru |
|---|---|---|
| FIX-07 · F3 | W Windows Terminal i conhost otwórz `app\wumgr.exe`. W widoku z co najmniej trzema różnymi wartościami wybierz nagłówek, ustaw fokus na środkowym rekordzie i naciśnij F3 dwukrotnie. Ctrl+F3 wybiera inny klucz. | Przy każdym F3 odwraca się kolejność w aktualnej grupie oraz strzałka nagłówka. Wskaźnik klucza i aktywny ID są zgodne z sortowaniem nagłówkiem. |
| FIX-17 · mysz | Kliknij A, następnie z wciśniętym Shift kliknij D. Zmień kotwicę zwykłym kliknięciem E, następnie kliknij G z Ctrl+Shift. Powtórz na przefiltrowanej i pogrupowanej tabeli. | Po pierwszym geście zaznaczone A–D, po drugim również E–G. Nagłówki grup są pomijane. Porównaj ID przez F7. Zapisz host i obserwację, jeśli modyfikator uruchomi zaznaczanie tekstu samego terminala. |
| FIX-13 · widoczność i aktywacja | Na interaktywnym koncie ze znaną oczekującą aktualizacją, przy braku istniejącego zadania tej nazwy, uruchom `.\Invoke-Validation.ps1 -Phase Scheduler -ObserveNotice -Notify on -Apply -TimeoutSeconds 900`. Zamknij TUI przed wyzwoleniem. Odpowiedz na pytania kolektora przed usunięciem rejestracji. | Wymagane są pending > 0, `submitted`, faktycznie widoczny toast i kliknięcie otwierające Jobs we właściwym workspace. Skrypt koreluje identyfikator z `Jobs/Activations`. Zachowuje przebieg faz, stan WPN i HRESULT także przy odmowie. Nie wymaga zmiany usług ani ponownego odbioru FIX-12. |
| FIX-01 · WUA | Dla nowej, kwalifikującej się KB2267602 podaj pełny ID z konta właściciela oferty. Uruchom `.\Invoke-Validation.ps1 -Phase Classic -OfferId $id -Apply -AcceptEula`. | Dokładny item WUA i historia instalacji od WuMgr z HRESULT 0. Niezależne AV i AS osiągają wersję z tytułu, dwa eventy 2000 mieszczą się w oknie operacji, dokładna oferta opuściła Pending. |
| FIX-01 · manualny EXE | Przy kolejnej kwalifikującej się rewizji uruchom `.\Invoke-Validation.ps1 -Phase ManualClassic -OfferId $id -Apply -AcceptEula`. | Dokładny item ręcznego instalatora, kod EXE 0 oraz ta sama niezależna kontrola AV/AS, eventów i Pending. Przy braku kandydata pozostaw przypadek otwarty. |

Dla gestów uruchom `.\Invoke-Validation.ps1 -Phase Interactive`. Wygenerowany `observations.csv` zawiera identyfikatory prób. Wpisz host, klucz, porządek i wybrane ID, wynik i dowód. Zwróć zaktualizowany CSV wraz z małymi ZIP-ami wyników. Dla powiadomienia wystarcza jedna naturalna próba po zmianie. Ustawienia, role, eksport, anulowanie, R1 i odczyt/plan DISM mają już dowody właściciela.

## Po oknach A/B/A2 i przywróceniu ustawień

- **10-network**. W kontrolowanym scenariuszu braku sieci użyj niezależnego liścia z lokalnych metadanych, który wymaga transferu. Uruchom `.\Invoke-Validation.ps1 -Phase Failure -Failure network -OfferId $id -Apply`. Porównaj `0x80240022` całej operacji i `0x80D03805` pozycji z `network_error`. Kolejna komenda powinna działać. Przywróć połączenie. Inna awaria ma własny wynik.
- **Diagnostyka DCAT**. Na koncie faktycznego właściciela wcześniej zmierzonego niezależnego liścia uruchom `.\Invoke-Validation.ps1 -Phase CatalogCompare -OfferId $id -TimeoutSeconds 1800`. Podaj pięcioczęściowy ID z zakresem CurrentUserOnly. Osiem komórek kontroluje online/local, dokładny selektor i supersedence. `raw/selector-cells.json` zachowuje plan, surowe korzenie, rewizje, krawędzie, dopasowania i flagi cache. Skrypt wykonuje wyszukiwania bez pobierania pakietów. Różnica między dwoma odczytami pozostaje obserwacją do analizy.
- **Reserved Storage**. Odrębna, warunkowa próba po właściwej walidacji Stage 10 i decyzji właściciela. Zachowaj niezależny odczyt DISM i początkową wartość. W podniesionym kontekście wykonaj `policies plan reserved-storage enabled --json` dla uprzednio potwierdzonego `disabled`, potem `policies apply reserved-storage enabled --yes --json`. Zachowaj journal, readback WuMgr oraz `DISM.exe /English /Online /Get-ReservedStorageState`. Wykonaj `policies restore ID --dry-run --json`, `policies restore ID --yes --json` i oba końcowe odczyty. Odmowa ma własną fazę i rzeczywisty HRESULT.
- **10-uninstall**. Dopiero gdy pojawi się zatwierdzona rewizja z flagą Uninstallable, wykonaj `.\Invoke-Validation.ps1 -Phase Uninstall -OfferId $id -Apply` i zachowaj wynik ponownego skanu. Ostatnie pomiary wynoszą WU 0/12 oraz MU 0/17.

Pełne polecenia dla historycznych scenariuszy i format dowodów pozostają w [MANUAL.md](MANUAL.md).
