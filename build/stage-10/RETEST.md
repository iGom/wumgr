# Stage 10 · retest FIX-21, FIX-22, QA i TUI

Pakiet jest przeznaczony dla właściciela. Każdy wiersz macierzy zapisuje źródło binariów, build Windows, konto, wolumin, oczekiwany wynik, obserwację i pliki dowodowe. Użyj wspólnego workspace dla danego konta. Zachowaj wynik każdego pomiaru, również gdy oferta wygasła lub dane są niepełne. [Wyniki na e64263f](https://github.com/iGom/wumgr/blob/39ad5187d92b446dec0bf0551256d9291560eadc/validation/stage-10/remediation/owner-e64263f-20261208.md)

```powershell
$ws = Join-Path $PWD 'workspace-fix21-22'
./Invoke-Validation.ps1 -Phase Plan -Workspace $ws
```

## FIX-21 i QA-03

Na koncie z zarejestrowanym Main wybierz bieżącą ofertę i niezależną referencję dla tego samego liścia. JSON musi zawierać tablicę `MatchedPackages` oraz dokładny `UpdateId`, `Revision`, `Identity`, `Size`, `Sha256` i `MainPackages`. Do `-ExpectedMain` przekaż pełną nazwę przewidzianą przez niezależną referencję. Skrypt sprawdza pochodzenie tożsamości, zgodność rewizji, architekturę i wersję, SHA-256 payloadu, źródło preferencji Full/Stub, stan cache oraz trzy plany. Użyj `exact_fe3` dla oferty dostępnej poprzez dokładne FE3 i `exact_display_and_fe3` przy zgodnej publikacji. Wybierz wyłącznie dostępne przypadki.

```powershell
./Invoke-Validation.ps1 -Phase CatalogVariants -Workspace $ws -CatalogFamily $pfn -Reference $matchedPackagesJson -ExpectedMain $expectedFullName -IdentitySource exact_fe3
```

Zachowaj `raw/variant-projection.json` sprzed transferu. Jeżeli chcesz przygotować aktualnie oferowany korzeń, faza `CatalogPrepare` przyjmuje pełny `appUpdate.installOfferId` oraz osobną zgodę `-Apply`. Po zaobserwowaniu stagingu lub rejestracji wykonaj `VariantAfter`. Skrypt sprawdza przewidziany pełny Main w aktualnej rejestracji lub w niezależnym odczycie stanu Staged. Sam ten odczyt ustala obecność pakietu. Moment i przyczynę stagingu trzeba powiązać z zapisem operacji. Brak uprawnień do odczytu wszystkich użytkowników pozostawia pomiar otwarty.

```powershell
./Invoke-Validation.ps1 -Phase VariantAfter -Workspace $ws -Reference $projectionReceipt
```

## FIX-22

Na tym samym koncie i w tym samym workspace użyj pełnego klucza **korzenia instalacyjnego**. Polecenie działa także po zniknięciu wiersza z listy aktualizacji. W TUI odczyt jest dostępny w menu korzenia oraz przez F6 w Applications. Oczekiwany zapis obejmuje ostatnie i historyczne wyniki WUA, stan oferty, stary i docelowy Main, zgodność obu wywołań pending i rozpoznane procesy bieżącego użytkownika. Brak zidentyfikowanego blokera przy częściowym dostępie jest raportowany jako `unavailable`. Niedostępność API pending lub rozbieżne odczyty dają `null`.

```powershell
./Invoke-Validation.ps1 -Phase DeferredStatus -Workspace $ws -OfferId $installRoot
```

Jeśli wystąpi naturalna okazja i chcesz zainstalować ten pakiet, przygotuj jego dokładny korzeń i wykonaj instalację jawnie. Każda operacja wymaga osobnej zgody. Dodaj `-AcceptEula` wyłącznie po decyzji o zaakceptowaniu wymaganych warunków. `CatalogInstallRoot` pozostawia rzeczywisty FAIL instalacji w wynikach również wtedy, gdy późniejsza aktywacja doprowadzi do rejestracji.

```powershell
./Invoke-Validation.ps1 -Phase CatalogPrepare -Workspace $ws -OfferId $installRoot -Apply
./Invoke-Validation.ps1 -Phase CatalogInstallRoot -Workspace $ws -OfferId $installRoot -Apply
```

Przy item `0x80073D02` zachowaj pierwszy `DeferredStatus`. Po normalnym zamknięciu, użyciu aplikacji lub następnym logowaniu powtórz wyłącznie odczyt tego samego korzenia. `installed_deferred` wymaga zapisanego FAIL, zgodnego grafu, docelowego Main, WUA installed oraz potwierdzonego false dla obu pending. Samo zamknięcie procesu może pozostawić `registration_pending`. Brak odpowiedniej oferty lub brak historycznego błędu pozostawia ten przypadek jako `PENDING_MANUAL_VALIDATION`. Przy błędzie katalogu `0x8024802A` dostępny jest zwykły jawny skan online i ponowny odczyt lokalny.

## QA-04 i interfejs

W conhost wykonaj tylko próbę klawiatury. Kontrolki to F2, F3 i Ctrl+F3. Na głównej tabeli otwórz sekcje przez F2, wróć Esc, zmień kierunek F3 co najmniej dwa razy dla tej samej kolumny, otwórz wybór kolumny przez Ctrl+F3 i wróć. Kolektor odróżnia wejście z konsoli, otwarcie sekcji i rzeczywiste przełączenia sortowania.

```powershell
./Invoke-Validation.ps1 -Phase HostInput -Workspace $ws -HostLabel conhost
./Invoke-Validation.ps1 -Phase Interaction -Workspace $ws -HostLabel conhost
```

W `Interaction` oceń wiersz poleceń nad tabelą, akcje wybranego rekordu aplikacji, komunikat Reserved Storage przy DISM 740 i czytelność przycisków. Dla porównania wyglądu uruchom samą fazę `Interaction` w zwykłym Windows Terminal. Oznacz jako pending wiersze, których tam nie sprawdzałeś. Zwróć wygenerowane archiwa `results-stage10-*`. Odbiór CBS i Xbox TCUI zachowuje dotychczasową ważność. Canary pozostaje odroczone, a 10-effect ma OWNER HOLD.
