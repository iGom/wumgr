# Stage 06 · walidacja poprawionych mechanizmów DCAT

Pakiet dotyczy trzech przypadków na głównym LTSC/ReFS. Historyczny wynik z binariów `2f342db` to 13/15 PASS, jeden FAIL, jeden `PENDING_MANUAL_VALIDATION` i 4/4 PASS w TUI. Porównanie PackageManager z Get-AppxPackage wykazało 107/107 i zero różnic.

## Uruchomienie

Rozpakuj ZIP, otwórz PowerShell 7.2+ na zwykłym koncie użytym podczas poprzedniej walidacji. Z katalogu zawierającego `build.json` wykonaj:

```powershell
.\Invoke-TargetedValidation.ps1 -Online
```

Jeżeli masz rozpakowany poprzedni `workspace-20261130-100537-390`, możesz wykorzystać rzeczywistą obserwację lokalną do pierwszej próby. Podaj ścieżkę do katalogu zawierającego `Applications`. Skrypt skopiuje dwa pliki danego SID do nowego workspace i zapisze ich hashe:

```powershell
.\Invoke-TargetedValidation.ps1 -Online -PreviousWorkspace 'C:\ścieżka\workspace-20261130-100537-390'
```

Wybierz jedno z tych poleceń. Bez poprzedniego workspace skrypt wykonuje jeden odczyt z lokalnych metadanych DCAT. Przełącznik `-Online` włącza dwa celowane zapytania sieciowe. Limit jednego procesu można zmienić przez `-TimeoutSeconds 1200`.

| Próba | Warunek PASS |
|---|---|
| R1-registered-frameworks | Z dokładnego Bundle r1 prowadzą trzy krawędzie Dependency do właściwych frameworków. Każda zawiera pełną nazwę rejestracji rodzica Main x64 i tożsamość zależności zgodną z PackageManager, w tym wersję, PFN i architekturę. Pola tożsamości pakietu oferowanego pozostają puste przy samym tytule ProductID-PackageName. Jeśli katalog nie zawiera już tego Bundle, wynik pozostaje otwarty. |
| PFN-product-focus | Jedno wyszukanie online po PFN Gaming Services. Lista zawiera bezpośrednie dopasowania. Graf po PFN i widok po Product ID z tej samej migawki zawierają właściwe korzenie i wszystkie osiągalne dzieci. Skrypt porównuje metadane, zbiory węzłów, korzenie i krawędzie widoku `--raw` z zapisaną odpowiedzią WUA. |
| exact-revision-isolation | Zapytanie dotyczy `0ff1150e-2bfc-44b8-b792-0140d0f503c8`, r1. Jeśli WUA udostępni tę rewizję, lista zawiera dokładnie jeden wpis. Widok grafu zachowuje potomków, a `--raw` wszystkie oferty z tej obserwacji. Na tym samym wyniku test sprawdza niezależny produkt VCLibs.110.00.UWPDesktop, typ Framework i role Install/Bundle/Content. Gdy rewizja jest nieobecna, wyciek obcej oferty jest błędem, a brak pozytywnego dopasowania pozostaje `PENDING_MANUAL_VALIDATION`. |

Raport podaje faktyczne liczby dla bieżącego katalogu. W poprzednim wyniku zapytanie o tę rewizję zwróciło 52 węzły z 13 produktów. Dostępność dodatkowych ofert zależy od obserwacji WUA.

Do zwrotu wystarczy katalog `results-fix-*` zawierający `manual.json`, stdout JSON oraz stderr z poszczególnych odczytów. Workspace i poprzednie archiwum pozostają lokalnie. W danych występuje rzeczywisty SID. W kopii publicznej można zastąpić go spójnym identyfikatorem testowym.

Odczyty klawiatury TUI są już odebrane. Do obejrzenia różnicy w nowym interfejsie służą pozycje F6 **Browse selected DCAT graph** i **Browse all WUA roots (raw graph)**. Obserwację zasobów liścia R1 z próby 13 przypisano do Stage 08, gdzie zaplanowano wymuszone pobieranie. Ten pakiet wykonuje wyłącznie odczyty metadanych.
