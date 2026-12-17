# Stage 10 · App Installer po próbie 07D

**Dokument historyczny.** Rozliczenie z 17 grudnia obejmuje retesty na LTSC i Enterprise N. Pozostały dwa przypadki zależne od dostępności oferty. [Końcowy wynik Stage 10](../../validation/stage-10/FINAL.md)

Zacznij od kontroli dziennika Full i bieżącej oferty Stub na tym samym koncie LTSC/ReFS. Następnie, jeśli oferta jest nadal dostępna, użyj kopii z historią do jednej próby instalacji. Raport 981c27d zawiera odebrane już scenariusze Dolby, Terminal i conhost. [Wyniki właściciela](https://github.com/iGom/wumgr/blob/4f2ffa2322bc5022012a56dd82eae14e1d7444c3/validation/stage-10/remediation/owner-981c27d-ltsc-r2.md)

## 1. Porównanie workspace bez instalacji

W PS7 x64, jako ten sam StandardUser, z katalogu nowego kitu ustaw ścieżkę do zachowanego starego workspace. Poniższy root i Main pochodzą z 07D. Utrata oferty kończy tę próbę jako `PENDING_MANUAL_VALIDATION`.

```powershell
$prior = Read-Host 'Pełna ścieżka do workspace-retest-LTSC-981c27d ze starego kitu'
$ws = Join-Path $PWD 'workspace-ltsc-stub-control'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$pfn = 'Microsoft.DesktopAppInstaller_8wekyb3d8bbwe'
$root = "855e8a7c-ecb4-4ca3-b045-1dfa50104289/2ac7cd4c-fa05-422e-9811-da1b3f9457df/1/CurrentUserOnly/$sid"
$target = 'Microsoft.DesktopAppInstaller_1.30.319.0_x64__8wekyb3d8bbwe'
./Invoke-Validation.ps1 -Phase BindingControl -Workspace $ws -PriorWorkspace $prior -OfferId $root -CatalogFamily $pfn -ExpectedMain $target
```

Kolektor kopiuje tylko dziennik dokładnego korzenia do nowego katalogu `with-history`. W nim i w nowym katalogu `clean` wykonuje świeży skan, odczyt statusu i porównanie z `Get-AppxPackage`. Sprawdza SHA-256 oryginału, tożsamość korzenia, SID, graf, liść oraz aktualny i przewidywany Main. Oczekiwany wynik to ta sama para Stub w obu katalogach, zero prób bieżącej generacji i dwie zachowane próby Full w poprzedniej generacji kopii. Wpisy ze starszego formatu mogą mieć `postconditionState=legacy_unknown`.

Po PASS wskaż plik z tego konkretnego pomiaru. W kolejnych poleceniach używaj `$work`. Oryginał zachowaj do porównania.

```powershell
$controlFile = Read-Host 'Ścieżka do raw/binding-control.json z zakończonej próby'
$control = Get-Content -LiteralPath $controlFile -Raw | ConvertFrom-Json
$work = $control.workspaceWithHistory
```

## 2. Projekcja, referencja WinRT i menu dokładnego korzenia

Do `CatalogVariants` przekaż niezależny JSON zawierający `MatchedPackages` dla aktualnego liścia. Potrzebne pola to `UpdateId`, `Revision`, `Identity`, `Size`, `Sha256` oraz `MainPackages` dla pakietu zbiorczego. Dla App Installer z 07D właściwe pochodzenie to `exact_display_and_fe3`. Kolektor PS7 pobiera `IsStub` i preferencję z systemowego x64 Windows PowerShell 5.1 i wiąże obie wartości z tym samym SID i zarejestrowanym Main. Zapisuje stdout, stderr i exit tego procesu.

```powershell
$matched = Read-Host 'Ścieżka do niezależnego JSON MatchedPackages dla bieżącej oferty'
./Invoke-Validation.ps1 -Phase CatalogVariants -Workspace $work -CatalogFamily $pfn -ExpectedMain $target -IdentitySource exact_display_and_fe3 -Reference $matched
./Invoke-Validation.ps1 -Phase Interaction -Workspace $work
```

Oczekiwane są zgodne rewizja, SHA, rozmiar i docelowy Main, trzy bezpieczne plany oraz `raw/variant-projection.json`. W TUI wybierz ofertę Pending w Applications i sprawdź menu dokładnego korzenia Install. Odczyt statusu ma wystąpić raz i wskazać ten sam root/SID. Przy niepobranym korzeniu dostępne są przygotowanie i podgląd instalacji. Przy pobranym korzeniu menu pozwala przejść do potwierdzenia instalacji. Zapisz ID oraz stan cache i anuluj przed zatwierdzeniem. Ta faza zawiera jedną obserwację.

## 3. Instalacja Stub i zapis stanu po operacji

Jeśli decydujesz się zainstalować wskazany Stub, zachowaj `raw/variant-projection.json` z poprzedniej fazy. Pobrany korzeń pozwala przejść bezpośrednio do jawnej instalacji. Przy niepobranym korzeniu użyj `CatalogPrepare -Apply`. Jeżeli wystąpi rozbieżność cache i stagingu, możesz osobno wybrać wymuszone przygotowanie. Każda operacja wymaga własnego `-Apply` i, gdy WUA tego wymaga, jawnej akceptacji licencji przez `-AcceptEula`.

```powershell
# Opcjonalne, w razie rozbieżności i po decyzji właściciela
./Invoke-Validation.ps1 -Phase CatalogPrepare -Workspace $work -OfferId $root -ForcePrepare -Apply

# Jawna próba instalacji, po niej dwa niezależne odczyty
./Invoke-Validation.ps1 -Phase CatalogInstallRoot -Workspace $work -OfferId $root -Apply
./Invoke-Validation.ps1 -Phase AttemptHistory -Workspace $work -OfferId $root
$projection = Read-Host 'Ścieżka do raw/variant-projection.json dla tego Stub i tych binariów'
./Invoke-Validation.ps1 -Phase VariantAfter -Workspace $work -Reference $projection
```

Dla potwierdzonej instalacji oczekiwane są natywny sukces, `WUA installed=true`, dokładny zarejestrowany Main Stub oraz `postcondition.state=confirmed`, z odczytem pending false dla starego i docelowego Main. Jeśli WUA zwróci sukces ze starym Main, zachowaj kod 5 i zapis `unconfirmed`. Późniejsza próba powinna mieć własny wynik. Samo `Staged` w odczycie wszystkich kont określa obecność na komputerze. Przy rozbieżności czasu skanów odśwież online `apps updates` w tym samym workspace, kraju, języku i na tym samym SID. Zapisz pierwotną odmowę po czterogodzinnym TTL.

## 4. Dokładne FE3 i zakończenie

Na aktualnej ofercie, dla której dokładne FE3 rozpoznaje Main i brakuje zgodnej publikacji DisplayCatalog, użyj `CatalogVariants` z własnymi danymi tej oferty. Oczekiwany wynik obejmuje `identitySource=exact_fe3`, dokładny Main, SHA i rozmiar liścia oraz niezależny odczyt. Bez rzeczywistej oferty pozostaw `PENDING_MANUAL_VALIDATION`.

```powershell
./Invoke-Validation.ps1 -Phase CatalogVariants -Workspace $work -CatalogFamily $fe3Family -ExpectedMain $fe3Main -IdentitySource exact_fe3 -Reference $fe3Reference
```

Po pomiarach przywróć App Installer Full znaną procedurą właściciela ze zweryfikowanego pakietu. Zachowaj odczyt pełnej nazwy, wersji, `IsStub=false` i `preference=Full` dla własnego SID. Poniższe polecenia wyłącznie odczytują wynik przywrócenia.

```powershell
$main = Get-AppxPackage -PackageTypeFilter Main | Where-Object PackageFamilyName -eq $pfn
$ps51 = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
& $ps51 -NoProfile -NonInteractive -File ./Read-StubPreference51.ps1 -Family $pfn -FullName $main.PackageFullName
```

Do kolejnego odbioru służą archiwa `results-stage10-*` z wykonanych faz oraz końcowy odczyt Full. Każda faza wiąże źródło aplikacji, build Windows, rolę, wolumin, oczekiwany wynik i dowody z `manual.json`. Próby pozostałe po 07D można wykonać niezależnie, jeśli brak jednej z ofert lub referencji.
