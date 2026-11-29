# WuMgr Stage 04 · pakiet właściciela

Pakiet zawiera aplikację WinForms z nowym backendem, jego diagnostykę i manifest SHA-256. Każdy pomiar dotyczy rewizji z `build.json`, pełnego numeru Windows oraz tokenu wskazanego w `manual.json`. Do czasu otrzymania logów wszystkie próby Stage 04 na Windows mają status `PENDING_MANUAL_VALIDATION`. Głównym klientem jest zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2 i systemowym C: na ReFS, bez Microsoft Store i Store Purchase App. Przypadki F01–F15 dotyczą tego backendu. Porównanie na NTFS lub bez eKB można wykorzystać przy diagnozie konkretnej rozbieżności. Wyniki wcześniejszych etapów są w repozytorium.

## Jeden przebieg

Na Windows 11 x64 otwórz x64 PowerShell w katalogu zawierającym pobrany ZIP. Użyj zapisywalnego katalogu. Plik `SHA256SUMS.txt` jest dołączony do artefaktu dystrybucyjnego. Do uruchomienia formularza z rejestracją jego logu użyj podniesionej sesji tego samego konta i zamknij wcześniejszą instancję WuMgr. Sama diagnostyka działa w tokenie, w którym ją uruchomisz.

```powershell
$zip = '.\WuMgr-Stage04-win-x64.zip'
(Get-FileHash -Algorithm SHA256 $zip).Hash
Get-Content .\SHA256SUMS.txt
Expand-Archive -LiteralPath $zip -DestinationPath .\WuMgr-Stage04
Set-Location .\WuMgr-Stage04
.\Invoke-ManualValidation.ps1 -WithGui
```

Sprawdź zgodność sumy przed rozpakowaniem. Przełącznik `-WithGui` dodaje do tego samego przebiegu uruchomienie formularza. Dla samej diagnostyki pomiń przełącznik. Skrypt najpierw weryfikuje skróty aplikacji, diagnostyki, obu kopii Core i instrukcji, następnie uruchamia nową ścieżkę `WuMgr.Tests.exe --stage04`. Można wywołać ją oddzielnie poleceniem poniżej, jeżeli konkretny krok wymaga diagnostyki.

```powershell
.\diagnostics\WuMgr.Tests.exe --stage04 "$PWD\backend.json"
$LASTEXITCODE
```

Diagnostyka odczytuje usługi, historię i lokalne metadane WUA przez `UpdateManager` z `Online=false`. Zapisuje inwentarz w osobnym katalogu tymczasowym, otwiera go w nowej sesji backendu, porównuje identyfikatory, zamyka sesje i usuwa swój katalog. Oczekiwany kod to 0. Wpisy `backend.json` mają wówczas `PASS`. Zero ofert jest poprawnym wynikiem, jeśli WUA zakończyło skan pomyślnie. W tym przypadku porównanie wierszy ma pokrycie dla pustej listy. Kod 1, `Partial` lub HRESULT wymaga zachowania logu. Limit skryptu dla procesu diagnostycznego wynosi 10 minut.

## Próby regresyjne formularza

Wykonaj dostępne w swoim środowisku przypadki. Zakończ aplikację z menu zasobnika. W `results-*/observations.csv` zapisz dla każdej rzeczywiście sprawdzonej czynności stan, źródło, KB lub identyfikator, obserwację i ewentualny HRESULT albo kod instalatora. Przy częściowym pokryciu zapisz obserwowany podprzypadek i oznacz pozostałe jako `PENDING_MANUAL_VALIDATION`. Zmiany pakietów, polityk, harmonogramu i usług są oddzielnymi, dobrowolnymi próbami właściciela. Do próby zapisu wybierz ustawienie lub pakiet, którego stan początkowy znasz i możesz odtworzyć. Skrypt wykonuje wyłącznie diagnostykę odczytową i opcjonalnie otwiera formularz.

| ID | Czynność właściciela | Oczekiwany wynik i dowód |
|---|---|---|
| F01 | Wybierz zarejestrowane źródło Windows Update lub Microsoft Update i uruchom skan. Opcjonalną rejestrację MU sprawdź osobno, zapisując stan przed i po. | Zgodność nazwy/GUID z raportem źródeł. Wynik skanu lub jawny błąd WUA. Po próbie rejestracji przywróć stan źródła. |
| F02 | Po skanie obejrzyj oczekujące, zainstalowane i ukryte. Przełącz uwzględnianie zastąpionych i porównaj na tym samym źródle. | Liczności dla konkretnego źródła. Zapisz przykładowy tytuł sterownika, jeśli wystąpi. Liczba aktualizacji może być zerowa. |
| F03 | W trybie offline użyj posiadanego CAB lub włącz jego jednorazowe pobranie. Poczekaj na koniec skanu. Wróć do źródła online. | Osobno odnotuj pobranie, skan zakończony z wynikiem, usunięcie tymczasowej usługi po przełączeniu i możliwość kolejnego skanu. Przerwanie próby pozostawia jej dalsze kroki otwarte. |
| F04 | Wybierz History i szczegóły co najmniej jednej pozycji, jeśli występuje. Porównaj liczbę z odczytem historii wykonanym w podobnym czasie. | Tytuł, czas, klient, status, ewentualny HRESULT. Historia może zawierać wiele zdarzeń tej samej rewizji. |
| F05 | Dla wybranego pakietu wybierz samo Download. Osobno sprawdź anulowanie. Instalację wykonuj tylko po wybraniu Install. | Pobranie kończy się bez instalacji. Log pokazuje status każdej wysłanej rewizji, częściowe wyniki i ewentualny wymagany restart. Anulowanie zachowuje już zakończone wyniki. |
| F06 | W trybie manualnym wybierz pozycję z udostępnionym URL. Sprawdź plik i przeprowadź osobną próbę błędu transferu, jeśli występuje. | Kompletne pliki w `Updates/packages`. Błąd transferu zapisany w logu. Po błędzie poprzedni plik nie uzyskuje uprawnienia do instalacji. Przy świadomej próbie instalacji zapisz format i kod procesu. |
| F07 | Na przeznaczonym do tego pakiecie przetestuj WUSA Uninstall, a przy braku takiego pakietu pozostaw przypadek oczekujący. | Wybór wymaga flagi odinstalowania i numerycznego KB. Zapisz kod procesu i status po nowym skanie. |
| F08 | Ukryj wybraną ofertę, przeskanuj to samo źródło, pokaż ją ponownie i sprawdź stan po ponownym skanie. Porównaj regułę z roboczego `Updates.ini`, jeśli jej używasz. | Ukrycie/przywrócenie odpowiada zaznaczonej rewizji. Reguły wyglądu i zaznaczania działają niezależnie. |
| F09 | Użyj filtra, sortowania i grupowania, zaznacz dwie pozycje, skopiuj szczegóły lub URL. Sprawdź Alt+Spacja i menu zasobnika. | Wybrane pozycje odpowiadają widocznym wierszom po sortowaniu. Opisz oba menu osobno. |
| F10 | Odczytaj bieżącą politykę aktualizacji, sterowników i Store. Opcjonalnie zmień jedną posiadaną lokalną wartość, odczytaj ją ponownie i przywróć stan, w tym wcześniejszy brak wartości. | Zapisz nazwę, typ i wartość przed/po/przywróceniu. Sam stan kontrolki potwierdza wyłącznie prezentację. Test CSP należy do Stage 09. |
| F11 | Porównaj stan usługi z `Get-Service wuauserv` i typ startu z `sc.exe qc wuauserv`. Zmianę stanu lub typu startu wykonaj tylko jako świadomą, osobną próbę. | Obserwacja SCM, kod błędu w przypadku odmowy oraz odtworzony stan początkowy. Historyczne zmiany UsoSvc/WaaSMedicSvc pozostają oddzielnym przypadkiem. |
| F12 | Schowaj okno, przywróć je z zasobnika. Przetestuj ustawiony harmonogram pracy w tle tylko wtedy, gdy możesz zaobserwować jego wyzwolenie. | Jedna instancja i ten sam widok. Start w tle, kontrola po bezczynności i przypomnienia otrzymują wynik według osobnych obserwacji. |
| F13 | Sprawdź aktualnie skonfigurowane uruchamianie/elewację na tym samym koncie. Dla istniejącego zadania użyj `Get-ScheduledTask -TaskName WuMgrNoUAC`. | Zapisz token wejściowy, rzeczywisty sposób uruchomienia i wynik. Sama obecność zadania nie potwierdza jego wykonania. |
| F14 | W kopii katalogu roboczego użyj dotychczasowego języka, reguł i cache INI z `LoadLists=1`. Porównaj `Get-FileHash .\Updates\updates.ini` przed i po skanie. | Ustawienia i reguły pozostają dostępne. Cache legacy zachowuje hash. Nowy zapis to `Updates/inventory.v1.json`. Zmiana ofert wymaga aktualnego skanu. |
| F15 | W katalogu roboczym użyj swojego prostego wpisu Tools lub hooka, którego wykonanie możesz rozpoznać. Sprawdź oddzielnie akcję menu i skonfigurowane wywołanie przy zamknięciu. | Nazwa/grupa pojawia się w menu, działanie występuje raz w oczekiwanym momencie. Odnotuj użyty wpis i obserwowalny skutek. |

Odeślij cały katalog `results-*` z `manual.json`, `backend.json`, wypełnionym `observations.csv` i, jeśli wybrano formularz, logami `app.stdout.txt` i `app.stderr.txt`. Formularz z dodatkowymi procesami lub przekierowaniem może wymagać skopiowania wpisów z panelu logu. Usuń prywatne ścieżki lub podpisane URL z kopii logu przeznaczonej do publikacji. Do raportu wystarczą dane z katalogu wyników.
