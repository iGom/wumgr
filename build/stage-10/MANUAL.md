# Stage 10 · walidacja właściciela

## Aktualny retest po 07D

Zacznij od porównania zachowanego dziennika Full i nowej generacji Stub na tym samym koncie LTSC. Polecenia dla BindingControl, izolowanej referencji PS5.1, aktualnej oferty FE3, instalacji i przywrócenia pierwotnego Full zawiera [instrukcja odbioru](RETEST.md). Poniżej jest historyczny katalog faz. Zakres nowych prób i wyniki wykonanych wcześniej są w [macierzy](MATRIX.md).

## Retest po a04e166

Zakres tamtego pakietu obejmował FIX-19, FIX-20, UI-01–08 i QA-01–02. Polecenia, wymagania dotyczące referencji i oczekiwane wyniki zawiera [RETEST.md](RETEST.md). Przy próbie po restarcie zachowaj oba pliki receipt WuMgr. Wcześniejsze wyniki dla obu środowisk i granice ich odbioru zawiera `owner-a04e166-r5.md` w pakiecie. 10-effect ma OWNER HOLD.

Poniższe sekcje dokumentują pozostałe fazy dla indywidualnie wybranych przypadków.

Pierwotnym punktem odniesienia był LTSC 2024 x64 z eKB 26H2, build 26300.10075, systemowy ReFS, bez Microsoft Store i Store Purchase App. Zacznij od pakietu Actions `WuMgr-Stage10-remediation-win-x64`. Po wypakowaniu zewnętrznego artefaktu sprawdź wewnętrzny ZIP przed uruchomieniem z niego plików.

~~~powershell
$expected = (Get-Content .\SHA256SUMS.txt).Split(' ')[0]
if ((Get-FileHash .\WuMgr-Stage10-remediation-win-x64.zip).Hash -ne $expected) { throw 'SHA-256' }
Expand-Archive .\WuMgr-Stage10-remediation-win-x64.zip .\Stage10
Set-Location .\Stage10
(Get-Content .\build.json -Raw | ConvertFrom-Json).source
.\Invoke-Validation.ps1 -Phase Plan
~~~

Każda faza prowadzi dziennik `manual.json`, osobne stdout/stderr i kody procesów w `raw`, a na końcu tworzy ZIP oraz `observations.csv`. Zwróć małe ZIP-y wyników i uzupełniony CSV dla obserwacji interaktywnych. Przy uzupełnianiu podaj faktyczny wynik, nazwę pliku dowodowego, rolę i host terminala. Po edycji CSV dołącz go oddzielnie lub przepakuj katalog wyników. Manifest definiuje źródło binariów, skrypt odczytuje build, SID i wolumin z komputera. Wynik niewykonanej próby to `PENDING_MANUAL_VALIDATION`. Pomiary Windows dla nowego źródła zaczynają z tym statusem. Wyniki wcześniejszych etapów mają własne źródła i daty. [Macierz](MATRIX.md) · [Definicje wszystkich scenariuszy](scenarios.json)

## Dziennik polityk i przerwanie procesu

W terminalu podniesionego administratora wykonaj raz:

~~~powershell
.\Invoke-Validation.ps1 -Phase PolicyFault -Apply
~~~

Kontroler tworzy osobny GUID dla każdej próby. Dedykowany host diagnostyczny ładuje ten sam Core i zapisuje wyłącznie obojętną wartość `Marker` pod `Software\Policies\WuMgr\Stage10Diagnostics\<GUID>`. Osobny dziennik HKLM pod `SOFTWARE\WuMgr\Stage10Diagnostics\Journal\<GUID>` zachowuje wynik. Kontroler kończy proces po otrzymaniu znacznika z potwierdzonym PID i GUID. Sześć prób obejmuje apply i restore po utrwaleniu intencji, po wywołaniu dostawcy oraz po odczycie wartości przed zatwierdzeniem dziennika. W intencji apply konfiguracja jest początkowa, w dwóch późniejszych punktach jest już zmieniona. Dla restore kolejność jest odwrotna. Kontroler sprawdza stan z nowego procesu, dwukrotnie wywołuje restore i wymaga końcowego Absent oraz restored. Osobno mierzy exit 6 drugiego procesu i kontrolowane błędy współdzielenia przed zapisem i po zapisie. Pole `failures` zachowuje wcześniejsze kody, `lastOutcome` i `hResult` opisują ostatni wynik kroku.

Jeśli zamkniesz sam kontroler, zachowaj GUID z `raw`. Do odtworzenia niedokończonego markera użyj `-Phase PolicyFault -RecoverJournal <GUID> -Apply`. Odzyskiwanie korzysta z osobnego dziennika sondy.

## CLI, źródła, historia, CAB i zgodność terminala

~~~powershell
.\Invoke-Validation.ps1 -Phase Contracts
.\Invoke-Validation.ps1 -Phase History
$ws = Join-Path $env:LOCALAPPDATA ('WuMgr-native-' + [guid]::NewGuid())
.\Invoke-Validation.ps1 -Phase NativeSettings -Workspace $ws
$env:WUMGR_WORKSPACE = $ws
.\app\wumgr.exe
Remove-Item Env:WUMGR_WORKSPACE
.\Invoke-Validation.ps1 -Phase Interactive -Workspace $ws
~~~

`Contracts` można rozdzielić na StandardUser, FilteredAdministrator, ElevatedAdministrator i SYSTEM. Każdy pomiar przypisuje wynik do faktycznego tokenu. W `History` skrypt porównuje z COM pełny wielozbiór rewizji i wyników. W fazie `NativeSettings` utwórz nowy workspace na niepodniesionym koncie. W TUI sprawdź nazwy „Stage10 Updates” i „Stage10 History”, szczegóły pozycji z cache oraz Enter/F8. Po otwarciu powinien istnieć `Tools\start.marker`. Zamknij F10 i sprawdź `Tools\close.marker`. Zapisz daty i zawartość obu plików oraz wynik porównania z `cached-rules.stdout.json`. Właściwy identyfikator hosta i czytelność porównuj tylko dla zmienionego widoku.

~~~powershell
# Podniesiony administrator. GUID dotąd niezarejestrowanej usługi wybranej przez właściciela.
$source = Read-Host 'GUID dopuszczonego źródła WUA'
.\Invoke-Validation.ps1 -Phase Sources -SourceId $source -Apply
$cab = Read-Host 'Ścieżka do posiadanego pełnego wsusscn2.cab'
.\Invoke-Validation.ps1 -Phase Cab -Cab $cab -Apply -TimeoutSeconds 3600
# Zwykłe konto, zamknięte TUI. Poczekaj na rzeczywisty wyzwalacz.
.\Invoke-Validation.ps1 -Phase Scheduler -Apply -TimeoutSeconds 1800
~~~

`Sources` zachowuje zastane rejestracje, po usunięciu porównuje również domyślną usługę AU. W `Cab` zapisz SHA, pojawienie i usunięcie tymczasowej usługi oraz wynik późniejszego skanu zwykłego źródła. Skrypt kopiuje istniejący CAB do nowego workspace. Harmonogram dotyczy obecnego SID. Istniejące zadanie właściciela pozostaje zachowane. Faza tworzy dzienne zadanie z triggerem za około minutę i oczekuje faktycznego pliku Jobs. Obserwację powiadomienia wpisz osobno do arkusza po zamknięciu TUI, gdy liczba oczekujących aktualizacji jest dodatnia. Przy zerowej liczbie zachowaj brak okazji do pomiaru.

## Download, Renew i oryginalne pliki

~~~powershell
$wu = '.\app\wumgr.exe'
& $wu apps search --pfn Microsoft.GamingServices_8wekyb3d8bbwe --scope current --local --json
$content = Read-Host 'Pełny identyfikator dostępnego liścia Content ze scope i SID'
$archive = Join-Path $env:LOCALAPPDATA 'WuMgr-Stage10-archive'
.\Invoke-Validation.ps1 -Phase Transfer -OfferId $content -Apply
.\Invoke-Validation.ps1 -Phase Renew -OfferId $content -Apply
.\Invoke-Validation.ps1 -Phase Export -OfferId $content -ArchiveDirectory $archive -Apply
# Po pierwszym poprawnym eksporcie wywołaj na tym samym katalogu.
.\Invoke-Validation.ps1 -Phase Archive -OfferId $content -ArchiveDirectory $archive -Apply
.\Invoke-Validation.ps1 -Phase R1
~~~

W razie wymaganej licencji skrypt zwróci `eula_required`. Dodaj `-AcceptEula` po jej zaakceptowaniu. Zwykły download najlepiej sprawdzić na niezbuforowanym liściu. Renew mierzy rzeczywiste P1 tego samego zasobu. Nowy zasób, niezmieniony termin lub brak wcześniejszego URL pozostawiają klasyfikację `extended_expiry` otwartą. W scenariuszu R1 używany jest wyłącznie `cff62ecb-d462-49e8-b855-731da2cd6b0b` r1 w sesji XboxTest. Przy powrocie tej oferty i braku metadanych można zachować odczyt przed, jawny `apps download <ID> --force --yes` i odczyt po. Zapisz również ślady natywnego Stage w AppXDeploymentServer. Rejestrację i jawną instalację dokumentuje się osobno.

**Porównanie CopyFromCache.** R1 39.119.20001.0 na XboxTest dał oryginalny plik 205431552 B, SHA-256 `ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab`; zewnętrzny BlockMap pokrył 6270 bloków. Dotyczy wyłącznie tej rewizji. Rewizje Content `60ee67f2-faab-473b-bf40-a8ce7b136c43` r1 i `5a685e7c-03d5-4392-a762-59c44ad17e54` r1 zwróciły 0x80070005. Dla starszej odmowę odtworzono też w bezpośrednim COM. W nowym pomiarze osobny create/write/flush/delete sprawdza dokładny katalog stagingowy; `destination.prepare` wskazuje problem z tą operacją. `IUpdate.CopyFromCache` oznacza, że próbę katalogu ukończono i zawiódł natywny dostawca. `IsDownloaded`, token, oferta i metadane opisują dostępne obserwacje. Dostęp procesu WUA do wszystkich oryginalnych bajtów pozostaje nieznany. Zapisz dokładną usługę, ofertę, wersję z właściwej metadanej, SID, token, mapę nazwy woluminu i FS. Tylko przy istniejącym drugim woluminie i konkretnym pytaniu porównaj ten sam liść, cache, token i nowy katalog. Wznowienie eksportu następuje przez powtórzenie `Export`. Próba konfliktu pracuje na nowej prywatnej kopii z dwiema celowo odmiennymi bajtami. [Kontrakt IUpdate.CopyFromCache](https://learn.microsoft.com/windows/win32/api/wuapi/nf-wuapi-iupdate-copyfromcache)

## Instalacja, anulowanie i błędy

~~~powershell
$install = Read-Host 'Pełny identyfikator zbuforowanej oferty Install przeznaczonej do instalacji'
.\Invoke-Validation.ps1 -Phase Install -OfferId $install -Apply
$update = Read-Host 'Pełny identyfikator kwalifikującej się aktualizacji WU lub sterownika'
.\Invoke-Validation.ps1 -Phase Classic -OfferId $update -Apply
$removable = Read-Host 'Pełny identyfikator zainstalowanej, odinstalowywalnej rewizji'
.\Invoke-Validation.ps1 -Phase Uninstall -OfferId $removable -Apply
$main = Read-Host 'Ścieżka do podpisanego pakietu'
$framework = Read-Host 'Ścieżka do podpisanej zależności dobranej do pakietu'
.\Invoke-Validation.ps1 -Phase Dependency -Package $main -Apply
# Odrębny podpisany main z rzeczywiście niespełnioną zależnością z manifestu
$negative = Read-Host 'Main APPX/MSIX z brakującym frameworkiem'
.\Invoke-Validation.ps1 -Phase Resolution -Package $negative -Apply
.\Invoke-Validation.ps1 -Phase Deploy -Package $main -Dependency @($framework) -Apply
~~~

Dla lokalnego wdrożenia porównaj rejestrację przed/po oraz pole `observed`. `0x80073CF3` obejmuje kilka przyczyn. Brakująca zależność wymaga niezaspokojonego wymagania manifestu i natywnego komunikatu lub `Get-AppxLog -ActivityId <GUID>` wskazującego konkretny framework. Jeśli instalacja wymaga restartu, przypisz końcowy pomiar do tego samego ID po restarcie właściciela. Dla manualnej ścieżki klasycznej F06 zobacz macierz poniżej.

Aby zbadać anulowanie w TUI wybierz dwie dostępne, rozróżnialne rewizje. Poczekaj na zakończenie pierwszej i rozpoczęcie drugiej, użyj F9, następnie F8. Dołącz wynik obu pozycji, exit 130 i niezależny odczyt cache pierwszej. Brak takiego okna pozostawia próbę otwartą. W fazach awarii użyj istniejącego ograniczonego pustego katalogu docelowego lub już obserwowanego problemu sieci/usługi. Wpis `Failure` oczekuje właściwego natywnego błędu i czytelnego stanu niezależnej sekcji. Skrypt nie wypełnia dysku i nie rekonfiguruje usług.

~~~powershell
.\Invoke-Validation.ps1 -Phase Failure -Failure disk -OfferId $content -ArchiveDirectory (Read-Host 'Pusty katalog z rzeczywistym ograniczeniem miejsca') -Apply
.\Invoke-Validation.ps1 -Phase Failure -Failure network -OfferId $content -Apply
.\Invoke-Validation.ps1 -Phase Failure -Failure service -OfferId $content -Apply
~~~

## CSP i rzeczywisty efekt automatycznej aktualizacji

A, B i A2 oznaczają okna przed zmianą, przy DoNotUpdate=1 i po odtworzeniu wartości początkowej. Wybierz docelową i kontrolną rodzinę z porównywalnymi ofertami, sprawdź globalny GPO i aktualne wartości. Na koncie posiadającym pakiety zapisuj na początku i końcu każdego okna:

~~~powershell
$family = 'Microsoft.GamingServices_8wekyb3d8bbwe'
$control = Read-Host 'Kontrolny PFN z dostępną porównywalną ofertą'
.\Invoke-Validation.ps1 -Phase Observe -Family $family -ControlFamily $control -Window A -Capture Before
~~~

Powtórz z `-Capture After`, potem dla B i A2, wskazując `-Since` od początku okna. W osobnej sesji SYSTEM zapisz `policies get pfn --pfn <PFN> --json` dla obu rodzin i `policies get store --json`. W B wykonaj plan oraz potwierdzone `policies apply pfn block --pfn <cel> --yes --json`, zachowaj GUID. Przed A2 wykonaj `policies restore <GUID> --dry-run --json` i `policies restore <GUID> --yes --json`. Zestaw źródła, ID/rewizje, wersje, XML zdarzeń oraz aktywność obu rodzin. Stage 09 potwierdza cykl po rollbacku. Brak porównywalnej oferty w B pozostawia efekt przyczynowy otwarty.
