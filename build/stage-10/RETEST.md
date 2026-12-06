# Stage 10 · zbiorczy odbiór po r6

Pakiet obejmuje zmiany od odebranych źródeł 3ea4810. FIX-01, FIX-13 i FIX-18 są zamknięte. Wcześniejsze próby Reserved Storage i CatalogCompare mają odpowiednio 7/7 i 8/8 PASS. Historyczne 38 PASS, 2 FAIL i 2 PENDING na 42 pozycje pozostają w macierzy. Aktualne próby poniżej mają status `PENDING_MANUAL_VALIDATION`. Eksperyment polityk `10-effect` ma status **OWNER HOLD**.

## Przygotowanie

Rozpakuj zewnętrzny artefakt Actions do nowego katalogu i otwórz tam PowerShell 7.7. Wprowadź poniższe polecenia.

~~~powershell
$zip = Get-Item .\WuMgr-Stage10-remediation-win-x64.zip
$expected = ((Get-Content .\SHA256SUMS.txt -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash $zip.FullName).Hash -ne $expected) { throw 'SHA-256 pakietu' }
$kit = Join-Path $env:LOCALAPPDATA ('WuMgr Stage10 ' + [guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip.FullName -DestinationPath $kit
Set-Location $kit
$wu = Join-Path $kit 'app\wumgr.exe'
$workspace = Join-Path $kit 'observations'
(Get-Content .\build.json -Raw | ConvertFrom-Json).source
.\Invoke-Validation.ps1 -Phase Plan
~~~

Każda faza zapisuje osobny `results-stage10-*`, plik manual.json z platformą i źródłem oraz archiwum dowodowe. Do przekazania wystarczy archiwum wyników. Wykorzystaj LTSC/ReFS i Enterprise N/NTFS według dostępności konkretnych ofert. Wynik dotyczy dokładnego konta, buildu, woluminu i hosta zapisanego w pomiarze.

| Faza | Kontekst i czynność | Warunek odbioru |
|---|---|---|
| HostInput | Zwykłe konto w Windows Terminal, w tym Canary, oraz conhost. Siedem krótkich okien Win32. Potem na Overview wykonaj F2, Esc, F3 dwa razy, Ctrl+F3, Esc, klik, Shift+klik i Ctrl+Shift+klik różnych pozycji. F10 kończy sesję. | Dwa przeciwne kierunki tego samego sortu i jeden wybór kolumny. Dla myszy osobny wynik na podstawie śladu i widocznej zmiany zakresu. |
| Interaction | To samo konto. Przed startem otwórz interaction.csv z macierzą czynności. W każdej sekcji wykonaj zaznaczone akcje, także po zmniejszeniu okna. Plany polityk zamykaj przez Cancel. | Wskaż wynik i krótką obserwację dla każdej pozycji. Menu poleceń pozostaje dostępne w wąskim oknie. |
| CatalogUpdates | Bieżące konto i obecnie dostępna niepobrana oferta. Przekaż PFN i własny mały JSON niezależnego probe zawierający MatchedPackages z UpdateId, Revision, Identity, Size, Sha256 oraz MainPackages. | Jedna pozycja rodziny, dokładny liść, architektura i wersja Main zgodne z niezależnym pomiarem. Po samym skanie liść nadal jest bez cache. Brak oferty oznacza odroczenie. |
| Failure / stall | Wskaż bieżący pełny identyfikator liścia DCAT i zapewnij kontrolowany brak postępu w oknie właściciela. Limit bez przyrostu bajtów 45 s, całkowity 120 s, oczekiwanie na wygaszenie zadania 20 s. | Log zawiera lokalną przyczynę, pojedynczy RequestAbort, EndDownload i stan CleanUp. Niezależny odczyt ustawień działa. Watchdog skryptu daje osobny FAIL. |
| Failure / network | Ta sama komenda z -Failure network służy do odrębnej obserwacji natywnej pary HRESULT, jeśli dostawca zwróci ją przed limitem. | Historyczna para 0x80240022 / 0x80D03805 ma własne kryterium. Bez odtwarzania poprzedniego 54-minutowego oczekiwania. |
| Uninstall | ElevatedAdministrator, pakiet wybrany spośród bieżących kandydatów CBS. Pierwszeństwo ma dokładna tożsamość z cbs list. | Niezależny odczyt Get-WindowsPackage przed i po, HRESULT i wymóg restartu. CBS może odmówić wybranego pakietu. |
| CbsAfter | Po wymaganym restarcie, oryginalny plik z poprzedniej fazy i ta sama tożsamość. | Odczyt WuMgr i niezależna enumeracja potwierdzają końcowy stan. Zapisane są też wersje tej samej rodziny. |

~~~powershell
.\Invoke-Validation.ps1 -Phase HostInput
.\Invoke-Validation.ps1 -Phase Interaction
& $wu apps updates --market GB --locale en-GB --workspace $workspace --json
# $pfn, $reference i $id pochodzą z aktualnej obserwacji właściciela
.\Invoke-Validation.ps1 -Phase CatalogUpdates -CatalogFamily $pfn -Reference $reference -Workspace $workspace
.\Invoke-Validation.ps1 -Phase Failure -Failure stall -OfferId $id -Apply -TimeoutSeconds 240
.\Invoke-Validation.ps1 -Phase Failure -Failure network -OfferId $id -Apply -TimeoutSeconds 240
& $wu cbs list --json
& $wu cbs show $identity --json
& $wu cbs remove $identity --dry-run --json
.\Invoke-Validation.ps1 -Phase Uninstall -CbsIdentity $identity -Apply
# $receipt wskazuje raw\cbs-remove.stdout.json z oryginalnego katalogu wyników
.\Invoke-Validation.ps1 -Phase CbsAfter -CbsIdentity $identity -Reference $receipt
~~~

Domyślny limit transferu bez przyrostu bajtów wynosi 300 s, a całkowity 1800 s. Można je zmienić w Settings lub przez `settings set download-no-progress-seconds N` i `settings set download-timeout-seconds N`. Flagi pojedynczego polecenia mają pierwszeństwo.

Lista aplikacji korzysta z jawnego rynku i języka. `apps updates --cached` czyta migawki. `--local` używa lokalnych metadanych WUA i cache katalogów, `--no-catalog` pomija DisplayCatalog i FE3. Szczegóły zawierają dokładne rewizje zależności, źródło, terminy pomiaru, wersję Main i Bundle. Opis wydania dotyczy preferowanego SKU. Błąd dostawcy, konflikt i utrata świeżości pozostają widoczne w wyniku. W widoku Applications porównaj identyfikator w planie download z liściem Content i identyfikator w planie install z powiązanym korzeniem instalacyjnym. Zamknij oba plany przyciskiem Cancel. Dane szczegółowe zawierają kategorie FE3. Pobieranie pakietu, odnowienie URL i CopyFromCache są oddzielnymi operacjami.

Terminalowe obserwacje warm/disabled w zamkniętym FIX-13 korzystały z workspace First zapisanego w `(Get-ItemProperty 'HKCU:\Software\Classes\wumgr-jobs').Workspace`. Scheduler korzystał z osobnego pustego workspace.

[Macierz interakcji](interaction.csv) · [Odbiór r6](owner-20261206-r6.md) · [Referencja Xbox Identity](owner-xboxidentity-20261206.md)
