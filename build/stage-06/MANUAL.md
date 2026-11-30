# Stage 06 · zbiorcza walidacja właściciela

**Status początkowy każdej próby Windows i każdej obserwacji TUI: `PENDING_MANUAL_VALIDATION`.** Zakres obejmuje nowy inwentarz zarejestrowanych pakietów AppX/MSIX i wyszukiwanie metadanych DCAT. Wystarczy jedna sesja na głównym zmodyfikowanym Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, z systemowym C: na ReFS, bez Microsoft Store i Store Purchase App. Użyj zwykłego tokenu konta, dla którego chcesz odczytać oferty. Historyczna oferta R1 była widoczna na XboxTest. Inne konto lub nowszy stan katalogu może zwrócić inny zbiór.

## Jedno uruchomienie

Rozpakuj cały ZIP. W terminalu Windows z PowerShell 7.2 lub nowszym, w katalogu zawierającym `build.json`, wykonaj:

```powershell
.\Invoke-ManualValidation.ps1 -Online -WithTui
```

Skrypt sprawdza pliki względem manifestu wydania, rejestruje commit binariów, build, token i system plików. Tworzy oddzielne katalogi `workspace-*` i `results-*`. Domyślny limit jednego polecenia wynosi 600 sekund. Można podać `-ScanTimeoutSeconds 1200`. Pominięcie `-Online` pozostawia próby online otwarte. Zakres zapisu obejmuje pliki WuMgr i normalne działanie pamięci metadanych WUA. Wybór „online” dotyczy metadanych. Wszystkie polecenia aplikacji są odczytowe.

| Próba | Warunek i oczekiwana obserwacja |
|---|---|
| 01–04 · aktualne konto | `apps list` zwraca zarejestrowane pakiety z PFN, bieżącą wersją i SID. Szczegóły pokazują również tożsamość, typ, wydawcę, architekturę i zależności. Odczyt `--cached` zachowuje czas obserwacji. Jeśli dostępne jest `Get-AppxPackage`, porównywane są pełne nazwy dla tego samego użytkownika i maski typów. Różnice trafiają do osobnego JSON. |
| 05–06 · dobór zapytania | Plan ma podany GUID usługi, zakres CurrentUserOnly i kategorię z R1. Nieznany Product ID zwraca kod 4 i `product_mapping_unknown`. |
| 07–10 · WUA lokalnie i online | WUA odczytuje tę samą kategorię Gaming Services po znanym Product ID i PFN. Każdy graf ma swoje źródło, czas i tryb. Krawędzie wskazują istniejące węzły z pełnymi ID. Zero ofert przy sukcesie WUA potwierdza jedynie wykonanie zapytania. |
| 11–13 · historyczna rewizja R1 | Jeżeli dostępny jest Install r1, sprawdź przejście Install → Bundle → Content dla 39.119.20001.0 i trzy frameworki. Jeżeli WUA udostępnia zasoby rewizji, skrypt porównuje identyfikatory archiwum APPXBUNDLE i zewnętrznej mapy. Brak ofert R1 pozostawia te obserwacje otwarte. Wynik identyfikacji metadanych dotyczy wyłącznie tej rewizji. |
| 14–15 · dokładna tożsamość | Odczyt wybranego korzenia pokazuje jego relacje. Osobne zapytanie po UpdateID i RevisionNumber sprawdza obecność dokładnie tej rewizji w tym samym trybie i kontekście. |
| Błąd częściowy | Kod 5 zachowuje dostępne rekordy. Prześlij `applications.issues`, HRESULT i stderr razem z wynikiem. Błąd uprawnień ma kod 3. Brak usługi lub migawki ma kod 4. Zmiana rejestracji usługi lub konta nie jest elementem tej procedury. |

## Cztery obserwacje TUI

Po zakończeniu poleceń CLI skrypt otwiera TUI w tym samym katalogu danych. Arkusz `results-*/tui.csv` czeka na wpisy właściciela.

| Przypadek w CSV | Czynność i oczekiwany wynik |
|---|---|
| registered-package-details | F2 → Applications. Wybierz zarejestrowany pakiet, Enter. Porównaj PFN, wersję, architekturę i zależności ze szczegółami z CLI. |
| local-dcat-filter | F4 → Local WUA metadata → Store Product ID → `9MWPM2CQNLHN`. Odczytaj liczbę ofert lub komunikat WUA. Sprawdź filtr w Ctrl+F i czas/zakres w wyniku (F8). |
| bundle-graph | F6 → Browse last DCAT graph. Wybierz korzeń i przejdź do dziecka, wróć o poziom. Jeśli są widoczne węzły R1, odnotuj konkretne role. Bez dostępnego powiązania pozostaw obserwację przejścia otwartą. |
| catalog-node-details | Otwórz Node details lub wybierz ofertę z tabeli i naciśnij Enter. Porównaj UpdateID, RevisionNumber, SID i krawędzie z wynikiem `apps graph` lub `apps show` tej samej obserwacji. |

Wyjdź przez F10. W `tui.csv` wpisz `PASS`, `FAIL` albo `PENDING_MANUAL_VALIDATION` i krótko opisz to, co było widoczne. Skrypt nie przypisuje PASS na podstawie samego kodu wyjścia TUI.

## Pliki do zwrotu

Spakuj katalog `results-*` po uzupełnieniu CSV. Zawiera `manual.json`, `tui.csv`, stdout i stderr poszczególnych poleceń oraz dostępne porównanie pakietów. Wyniki zawierają SID i nazwy lokalnych aplikacji. Przy udostępnieniu publicznym możesz spójnie zastąpić SID i ścieżki, pozostawiając ID ofert, rewizje oraz hashe binariów. Zachowaj workspace lokalnie do ewentualnego odczytu zapisanej migawki. Polecenia do samodzielnego powtórzenia pojedynczej obserwacji podaje [CLI.md](CLI.md).
