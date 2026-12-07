# Stage 10 · retest FIX-19, FIX-20 i interfejsu

Pakiet przeznaczony dla właściciela. Rozpakuj wewnętrzny ZIP i uruchom PowerShell 7 w katalogu zawierającym `Invoke-Validation.ps1` oraz `build.json`. Każda faza zapisuje osobny ZIP z macierzą, surowymi odpowiedziami, kodami procesów, buildem Windows, kontem i systemem plików. Wspólny workspace zachowuje migawki dla tego samego konta. Skrypt weryfikuje tożsamość plików względem manifestu.

```powershell
(Get-Content ./build.json -Raw | ConvertFrom-Json).source
$ws = Join-Path $PWD 'workspace-fix19'
./Invoke-Validation.ps1 -Phase Plan -Workspace $ws
```

## Katalog i korzeń instalacyjny

1. Na koncie posiadającym rejestrację Main wybierz aktualną ofertę WUA. Użyj niezależnego JSON tego samego pomiaru z tablicą `MatchedPackages` i polami `UpdateId`, `Revision`, `Identity`, `Size`, `Sha256` (hex lub Base64), `MainPackages`. Parametry `-Market` i `-Locale` powinny odpowiadać pomiarowi. Samo wywołanie fazy bez PFN i referencji zachowa bieżące obserwacje. Brak oferty może pozostawić próbę otwartą.
2. Zestaw bieżącą wersję z PackageManager i porównaj dokładną rewizję WUA, pełną tożsamość FE3, rozmiar, SHA-256 oraz architekturę i wersję Main. Porównanie dotyczy metadanych. Własność `fe3Queries` zawiera liczniki odpowiedzi dla użytych kategorii i profili. Oczekiwany wynik obejmuje niepobrany liść, stan pamięci podręcznej bez zmian po skanie i zgodny odczyt `--cached`.
3. Z właściwości `appUpdate.installOfferId` tego samego wiersza skopiuj pełny klucz korzenia. Faza przygotowania używa natywnego mechanizmu pobierania WUA. Faza instalacji wykonuje osobne wywołanie instalatora i porównuje zarejestrowany Main. Obie wymagają osobnej decyzji `-Apply`. Bez tego przełącznika skrypt zapisuje plan. Przekaż `-AcceptEula` tylko przy zgodzie na wymagane licencje.

```powershell
./Invoke-Validation.ps1 -Phase CatalogUpdates -Workspace $ws -CatalogFamily $pfn -Reference $matchedPackagesJson
./Invoke-Validation.ps1 -Phase CatalogPrepare -Workspace $ws -OfferId $installRoot -Apply
./Invoke-Validation.ps1 -Phase CatalogInstallRoot -Workspace $ws -OfferId $installRoot -Apply
```

TUI pozwala też zamknąć przez Cancel oba plany. Pobranie wskazuje dokładny liść, instalacja wskazuje korzeń. Przy niepobranym korzeniu w menu wiersza dostępny jest podgląd planu.

## CBS i rzeczywisty restart

W sesji administratora wybierz aktualny pakiet LCU na podstawie rzeczywiście zainstalowanego buildu. Ostatni właścicielski odczyt Enterprise N po rollbacku wskazywał 26300.9974. `-CbsKb` wymaga jednego zainstalowanego pakietu. Parametr `-CbsIdentity` wybiera pełną tożsamość, a podanie obu wymaga zgodności. Najpierw odczytaj plan i źródła KB, format manifestu, klienta oraz przyczynę kwalifikacji. Gdy pakiet jest chroniony, próba pozostawia jego stan.

```powershell
$cbsWs = Join-Path $PWD 'workspace-fix20'
./Invoke-Validation.ps1 -Phase Uninstall -Workspace $cbsWs -CbsKb $kb
./Invoke-Validation.ps1 -Phase Uninstall -Workspace $cbsWs -CbsIdentity $identity -CbsKb $kb -Apply
```

Gdy WuMgr zwróci żądanie restartu, zachowaj razem `raw/cbs-remove.stdout.json` i `raw/cbs-remove-binding.json`. Po rzeczywistym restarcie uruchom poniższy odczyt. Parametr `-Reference` wskazuje pierwszy z tych plików. Skrypt sprawdza SHA-256, źródło binariów, dokładną tożsamość, kod serwisowania i czas uruchomienia systemu. Zapisuje stan pokrewnych pakietów, operacji oczekujących i niezależny odczyt DISM. Receipt samodzielnego DISM z 7 grudnia pozostaje historyczną referencją.

```powershell
./Invoke-Validation.ps1 -Phase CbsAfter -Workspace $cbsWs -Reference $receipt
```

## Interakcja i identyfikacja hosta

```powershell
./Invoke-Validation.ps1 -Phase Interaction -Workspace $ws -HostLabel 'conhost'
./Invoke-Validation.ps1 -Phase HostInput -Workspace $ws -HostLabel 'conhost'
```

Użyj `interaction.csv` w trakcie sesji. Sprawdź pasek Menu po zmianie rozmiaru, bezpośredni skan Applications, prawy klik przy istniejącym zaznaczeniu, dwuklik, Applied i proponowaną wartość AU, odczyt powodów CBS oraz powrót po Cancel. Pytania po sesji zapisują rzeczywiście widziane zachowanie. W celu porównania można podać numer wersji hosta. Walidator zapisuje oddzielnie widoczność okna konsoli, obecność WT_SESSION i etykietę właściciela. Canary pozostaje odroczone. Ponowne wykonanie zaliczonego zakresu myszy w conhost włącza przełącznik `-MouseRange`.

Zamknięty zakres FIX-10, usunięcie .NET oraz niezależny rollback LCU zachowują wcześniejsze wyniki. `10-effect` ma OWNER HOLD. Stan historyczny oraz rozgraniczenie pomiarów zawiera dołączony `owner-a04e166-r5.md`. Przed publicznym udostępnieniem dowodów zanonimizuj SID i lokalne ścieżki. Pełny pakiet dystrybuuje GitHub Actions.
