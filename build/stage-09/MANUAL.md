# Stage 09 · zestaw właściciela dla Windows x64

Wewnętrzny ZIP zawiera katalog `app`, manifest z commitem, skrypt PowerShell 7 i tę instrukcję. Wypakuj do katalogu z prawem zapisu. Każda faza tworzy osobny katalog i ZIP wyników ze źródłem, czterema SHA-256, buildem, systemem plików, wersją PowerShell, SID, stdout JSON i stderr. Zachowaj pliki lokalnie, gdy próbę przerwie zamknięcie procesu. Uruchamiaj fazy w podanym kontekście na LTSC/ReFS. Dla operacji per-user użyj sesji właściciela rejestracji. Dla device CSP użyj własnej sesji SYSTEM. Dziennik maszynowy jest wspólny dla tych sesji.

## Odczyt, plan i przywracanie

~~~powershell
$wu = '.\app\wumgr.exe'
$family = 'Microsoft.GamingServices_8wekyb3d8bbwe'
.\Invoke-PolicyValidation.ps1 -Phase Inspect -Family $family
& $wu policies list --json
& $wu policies get store --json
& $wu policies get pfn --pfn $family --json
& $wu policies plan pfn block --pfn $family --json
& $wu policies plan au scheduled/7/23 --json
& $wu policies history --json
~~~

Wykonaj Inspect na zwykłym koncie i pod SYSTEM. Własny odczyt rodziny zwykłego użytkownika zwraca 3 i system_required. Pod SYSTEM skrypt zestawia skonfigurowany węzeł z niezależnym Get-CimInstance. Brak klasy lub instancji ma odrębny status. Dla GPO wynik zawiera konfigurację lokalnego obiektu, projekcję HKLM, relację między nimi, dostępny zwycięski GPO z RSoP i osobny odczyt MDM Result dla polityki Store. Błędy opcjonalnych źródeł są widoczne. Exit 5 przy odczycie oznacza częściową dostępność wymaganych źródeł. Odczyt po zapisie dotyczy dostawcy. Odświeżenie zasad systemowych jest asynchroniczne.

| Nazwa CLI | Wartości |
|---|---|
| store | default, allow, disable |
| au | default, disabled, notify, download, scheduled, scheduled/DAY/HOUR, managed |
| drivers | default, allow, exclude |
| wsus | default lub pełny adres HTTP(S) serwera |
| block-ms | default, block. Plan ujawnia także legacy wartości źródeł WSUS |
| hide-page | default, hide. Edycja zachowuje pozostałe identyfikatory stron |
| wu-service | enable, disable. Odpowiada poleceniom service enable oraz service disable |
| disable-au-services | enable, disable. Konfiguracja UsoSvc i WaaSMedicSvc przez SCM |
| pfn | block, allow z parametrem --pfn i pełną nazwą rodziny |

Zapis wymaga polecenia apply oraz potwierdzenia. JSON i tryb nieinteraktywny przyjmują potwierdzenie przez --yes. Plan oraz --dry-run odczytują stan bez zapisu. Odpowiedź o zmianie zawiera data.id. Brak zmiany zwraca journalId=null. Odtworzenie zapisuje poprzedni typ, wartość lub brak. Przechowuj GUID, także przy błędzie lub przerwaniu.

~~~powershell
# Osobna krótka próba globalnego GPO, w sesji podniesionego administratora
.\Invoke-PolicyValidation.ps1 -Phase GlobalRoundTrip -Apply
# Próby odczytu SCM i WSUS bez zmiany usług lub serwera
& $wu policies get wu-service --json
& $wu policies get disable-au-services --json
& $wu policies get wsus --json
& $wu policies plan disable-au-services disable --json
~~~

GlobalRoundTrip zapisuje lokalne AutoDownload, odczytuje obiekt GPO i bieżącą projekcję, następnie w finally odtwarza pierwotną konfigurację. Jeżeli zewnętrzny GPO wygrywa albo odświeżenie jeszcze trwa, ocena projekcji pozostaje PENDING_MANUAL_VALIDATION. Dla ochrony SCM odmowa dotyczy faktycznej usługi i czynności. W dzienniku widać wykonane zmiany, które można cofnąć. Osobny test SCM przeprowadź tylko w wybranym oknie utrzymania, poleceniem policies apply po odczycie planu, następnie restore z GUID. Zapisz konfigurację wszystkich objętych usług przed i po.

## Próba skuteczności A/B/A′ dla rodziny

Raport R1 dokumentuje automatyczną zmianę Gaming Services przez natywny mechanizm aktualizacji na komputerze bez Store. W tym eksperymencie śledź rodzinę badaną i odrębną rodzinę kontrolną z rzeczywiście oferowaną, nowszą i stosowalną wersją. Zanotuj konkretne rewizje, aktualne i oferowane wersje, globalny stan, godziny UTC, sesję i rodzaj źródła. Wybierz rzeczywisty PFN kontrolny z apps registered. Brak rodziny, brak kolejnej oferty, zmiana ustawień globalnych lub nieaktywny kanał automatyczny pozostawiają pomiar skuteczności otwarty.

1. **A.** W sesji SYSTEM wykonaj Inspect na rodzinie badanej i kontrolnej. Potwierdź wyjściowe DoNotUpdate=0 lub brak właściwości na istniejącej rodzinie. Sprawdź globalny stan auto-update i zapisz go. W sesji użytkownika wykonaj Observe Before, a po zwykłym cyklu automatycznym Observe After. Potwierdź zdarzenia automatycznej aktualizacji i wzrost wersji badanej rodziny. Zapisz dostępne oferty i stan kontroli.
2. **B.** Przy kolejnej porównywalnej okazji uruchom Block pod SYSTEM. Zapisuje wyłącznie regułę badanej rodziny i zachowuje jej GUID. Kontrolna ma mieć identyczny stan CSP przed i po. Zbierz Observe Before i After dla tego samego użytkownika. Zapisz, że nowsza oferta badanego PFN była stosowalna przez obserwowany cykl, badany PFN pozostał przy starej wersji, a kontrolny rzeczywiście zaktualizował się automatycznie. Sam upływ czasu nie rozstrzyga wyniku.
3. **A′.** Pod SYSTEM wykonaj Restore z GUID fazy B. Skrypt porówna poprzedni typ/wartość lub brak z odczytem CIM. Zbierz obserwacje użytkownika przed i po porównywalnej okazji aktualizacji. Potwierdź, że automatyczna aktualizacja badanego PFN wznowiła się. Udokumentuj kontrolę i ciągłość ustawień globalnych. Uzupełnij observations.csv z każdej fazy numerami zdarzeń, wersjami i wyjaśnieniem pochodzenia. Zachowaj oczekujące scenariusze w razie braku tych dowodów.

~~~powershell
$control = Read-Host 'PFN aplikacji kontrolnej'
# Sprawdź warianty Before i After dla każdego Window w sesji użytkownika
.\Invoke-PolicyValidation.ps1 -Phase Observe -Window A -Capture Before -Family $family -ControlFamily $control -OnlineCatalog
.\Invoke-PolicyValidation.ps1 -Phase Observe -Window A -Capture After  -Family $family -ControlFamily $control -OnlineCatalog
# SYSTEM
.\Invoke-PolicyValidation.ps1 -Phase Block -Family $family -ControlFamily $control -Apply
# Użytkownik, następnie powtórz z -Capture After po cyklu
.\Invoke-PolicyValidation.ps1 -Phase Observe -Window B -Capture Before -Family $family -ControlFamily $control -OnlineCatalog
# SYSTEM, po zakończeniu B
$id = Read-Host 'GUID z block-apply.json'
.\Invoke-PolicyValidation.ps1 -Phase Restore -JournalId $id -Apply
# Użytkownik, następnie powtórz z -Capture After po cyklu
.\Invoke-PolicyValidation.ps1 -Phase Observe -Window A2 -Capture Before -Family $family -ControlFamily $control -OnlineCatalog
~~~

Observe domyślnie czyta lokalne metadane DCAT. Parametr -OnlineCatalog włącza skan źródła. -Since pozwala zmienić początek przedziału zbierania zdarzeń. Uwzględnij aktywność MoUpdateOrchestrator/WUA oraz AppXDeploymentServer i ActivityId, jeżeli zapisano je w systemie. Dla rozstrzygnięcia przypisz zmianę do automatycznej operacji na podstawie logów. Ręczny transfer, reinstalacja i wymuszona aktualizacja stanowią osobne obserwacje. Wariant z globalną blokadą przetestuj w odrębnym oknie z docelową i kontrolną rodziną bez reguł per-PFN. W fazie B użyj policies apply store disable --yes, a przed A′ przywróć zapis po GUID. Brak dostępnej porównywalnej aktualizacji pozostawia wynik behawioralny PENDING_MANUAL_VALIDATION.

## Rewizja WUA, konflikt i przerwanie

Wybierz widoczną, nieobowiązkową ofertę w kontekście, z którego pochodzi pełne ID. W sesji uprawnionej wykonaj poniższy round trip. Wynik obejmuje IsHidden dla dokładnie jednej rewizji oraz odtworzenie z dziennika. Dla zapisanego identyfikatora CAB podaj skryptowi -Workspace z oryginalnym wsusscn2.cab. Sam podgląd rollbacku CAB sygnalizuje potrzebę rejestracji. Skrypt przywraca taki wpis przez właściwe potwierdzone restore.

~~~powershell
$offer = Read-Host 'Pełne ID widocznej rewizji WUA lub DCAT w tej sesji'
.\Invoke-PolicyValidation.ps1 -Phase RevisionRoundTrip -OfferId $offer -Apply
~~~

Dla N6 wybierz wyłącznie zakres i adresy zaakceptowane dla rzeczywistego klienta. Zapisz policies get wsus i plan z pierwszym adresem, potem policies apply wsus ADRES_A --yes. Zachowaj GUID pierwotnej zmiany. Wprowadź inną wartość tego samego parametru w lokalnym GPO, np. drugą jawną, dziennikowaną zmianą do ADRES_B. Zachowaj jej GUID. Pierwsze restore --dry-run oraz potwierdzone restore pierwszego GUID powinny zwrócić 5 policy_conflict i zachować ADRES_B. Cofnij drugi GUID, ponów cofnięcie pierwszego, zapisz końcowy stan i porównanie z początkowym. Uzgodnij z innym administratorem ewentualne zmiany niezależne od próby. Dziennik jest pod HKLM\SOFTWARE\WuMgr\PolicyJournal\v1. Po przerwaniu odczytaj history, status i każdy krok writing/restoring, a następnie plan i restore tego samego GUID. Stan sprzed zapisu, stan zastosowany i obce zmiany mają osobne ścieżki obsługi.

## Ukierunkowane próby Stage 08 i TUI

~~~powershell
# XboxTest, bez elewacji. Sam odczyt poprzednio niedostępnej rewizji.
.\Invoke-PolicyValidation.ps1 -Phase Focus08
# Opcjonalnie jeden eksport aktualnie dostępnego, zbuforowanego liścia
$content = Read-Host 'Pełne ID dostępnego liścia Content z bieżącym SID'
.\Invoke-PolicyValidation.ps1 -Phase Focus08 -ExportId $content -ArchiveDirectory "$env:LOCALAPPDATA\WuMgr\cache-diagnostic" -Apply
~~~

Brak dokładnej rewizji daje exit 4 identity_missing przed transferem oraz PENDING_MANUAL_VALIDATION próby. Niepełne wyszukiwanie lub awaria dostawcy zachowują własny błąd. Odmowa przy kopiowaniu daje osobno FAIL eksportu oraz wynik sprawdzenia fazy, HRESULT, SID, cache, utworzonego stagingu i listy zasobów z ukrytymi adresami. Sukces eksportu ma własny wpis i nie potwierdza scenariusza odmowy. Skrypt nie zmienia ACL ani użytkownika.

W Windows Terminal i w conhost otwórz Applications → F6 → Search DCAT by scope → Package family name. Sprawdź widoczność pustego pola, fokusu, kursora, wpisanych i wklejonych znaków oraz tekstu po Tab i zmianie rozmiaru terminala. Esc ma odrzucić edycję. Potwierdź tę samą właściwość w drugim dialogu ze wstępnie wypełnionym tekstem. W sekcji Policies wykonaj odczyt, otwórz plan i anuluj go, następnie sprawdź historię. Zapisz status i obserwację dla każdego hosta. Po uzupełnieniu CSV prześlij je obok gotowego ZIP albo ponownie spakuj katalog wyników.

Poza bieżącym pakietem pozostają otwarte metadane 13-r1-resource-metadata, zwykły download, klasyfikacja extended_expiry w Renew, sukces/ponowienie/konflikt eksportu, instalacja WUA i deployment lokalny z zależnościami, zachowanie zakończonych transferów przy anulowaniu, awarie usług i brak miejsca. Status każdej nowej próby Windows przed logiem właściciela to PENDING_MANUAL_VALIDATION.
