# Stage 07 · kontekst i zakresy wyszukiwania

Właściciel wykonuje poniższe próby na swoim LTSC/ReFS. Wszystkie zaczynają ze statusem `PENDING_MANUAL_VALIDATION`. Identyfikatorem zestawu jest `source` w pliku `build.json`. CI publikuje SHA-256 wewnętrznego ZIP w `SHA256SUMS.txt` i podsumowaniu joba. Po rozpakowaniu artefaktu Actions rozpakuj również `WuMgr-Stage07-token-fix-win-x64.zip`. Użyj osobnego katalogu dla poprawki. Jej `validationProfile` to `stage07-token-access`. Skrypt porównuje SHA-256 plików `wumgr.exe`, `wumgr.dll` i `WuMgr.Core.dll` z manifestem tej publikacji.

## Jeden przebieg na rzeczywisty token

Z katalogu zestawu, w PowerShell 7 x64, w istniejącej sesji użytkownika wykonaj:

```powershell
pwsh -NoProfile -File .\Invoke-ContextValidation.ps1
```

Dla próby między kontami na jednym komputerze odczytaj SID poleceniem `whoami /user` w sesji XboxTest. Przekaż tę wartość w sesji innego użytkownika:

```powershell
pwsh -NoProfile -File .\Invoke-ContextValidation.ps1 -OtherSid 'S-1-5-21-...'
```

Każdy przebieg rozpoczyna się od `context`. W poprawionych binariach oczekiwany jest kod 0 oraz zgodność SID, sesji, aktywnej grupy administratorów, typu elewacji i flagi elewacji z procesem PowerShell właściciela. Pole `referenceElevation` zapisuje niezależny odczyt dwóch pól tokenu przez Win32. Powtórz zbiorczy przebieg w tych samych trzech kontekstach, z parametrem `-OtherSid` tam, gdzie był podany. Skrypt zakłada odrębny katalog wyników i roboczy dla każdej próby. Dwa lokalne skany zbiorcze (WUA i DCAT) wykonują po jednej operacji na zakres. Wymagaj osobnego statusu nawet przy zerze ofert. Kod 5 zachowuje częściowy wynik oraz błąd konkretnego zakresu. Jest materiałem do analizy. Scenariusz pełnego sukcesu wymaga kodu 0 dla obu odczytów. Nie zmieniaj rejestracji pakietów, aby uzyskać przypadek staged.

| Istniejący token | Oczekiwanie |
|---|---|
| Standardowy użytkownik, np. XboxTest | Własny SID i sesja. Prawdziwie standardowe konto ma rolę StandardUser. Widoki całego urządzenia i odczyt obcego SID zwracają 3. |
| Administrator przed UAC | Dla tokenu filtrowanego typ Limited, Elevated=false, Administrator=false, rola FilteredAdministrator. |
| Administrator po UAC na tym samym koncie | Ten sam SID, typ Full, Elevated=true przy tokenie dzielonym. Widok użytkowników ma odrębne rekordy SID + pełna nazwa. Odczyt provisioned ma podmiot machine. |
| UAC z innymi poświadczeniami | Dwie różne tożsamości w nowym TUI. Skan jawnie maszynowy jest dostępny. Zapytanie per-user i widok łączny kończą się kodem 3 przed utworzeniem searchera. |
| SYSTEM, jeśli właściciel ma taką sesję | ActorSid S-1-5-18, rola SYSTEM. CurrentUserOnly wskazuje ten SID. Numer sesji pochodzi z tokenu. |

Dla brakującej sesji zachowaj `PENDING_MANUAL_VALIDATION`. Nie trzeba przygotowywać nowego systemu ani uruchamiać zadania jako SYSTEM. Odczyt po SID z konta administracyjnego dotyczy inwentarza AppX. Skan WUA użytkownika wykonuje się w jego zalogowanej sesji.

## Polecenia pomocnicze i interpretacja

| Polecenie z katalogu `app` | Oczekiwane dane |
|---|---|
| `.\wumgr.exe context --json` | SID procesu, źródłowy SID przy elewacji z WuMgr, numer sesji, typ elewacji, flaga elewacji i aktywna grupa administratorów. Bezpośrednie uruchomienie z zewnętrznej powłoki ma initiatingSid=null. |
| `.\wumgr.exe updates search --local --scope both --json` | Dwa wpisy searches. Każdy zawiera zakres, SID wykonujący, podmiot, kod i liczbę ofert WUA przed filtrem widoku. |
| `.\wumgr.exe apps search --local --scope both --json` | Dwa odczyty DCAT z osobnymi obserwacjami oraz migawkami. Liczby odnoszą się do wierszy wybranych przez selektor i filtr. |
| `.\wumgr.exe apps graph --scope machine --raw --json` | Cały graf ostatniej maszynowej obserwacji w tym workspace i na tym koncie. Dla drugiego grafu użyj `--scope current`. |
| `.\wumgr.exe apps registered --user SID --json` | Pełne tożsamości rejestracji wskazanego użytkownika lub jawna odmowa. Pominięcie `--user` wybiera SID wykonujący. |
| `.\wumgr.exe apps users --json` | `FindUsers` dla pakietów urządzenia. Installed jest wyświetlane jako Registered. Staged, Paused i NotInstalled zachowują swoje znaczenie. Pole nativeInstallState zawiera wartość Windows. `--user SID` ogranicza wynik. |
| `.\wumgr.exe apps provisioned --json` | Odrębny odczyt machine z `FindProvisionedPackages`. Skrypt porównuje rodziny z `Get-AppxProvisionedPackage -Online`, a dla staged wymaga zgodnego SID i pełnej nazwy z `Get-AppxPackage -AllUsers`. |
| `.\wumgr.exe apps search --local --expect-user SID --json` | Jeśli SID procesu różni się od oczekiwanego, kod 3 i context_mismatch. |
| `.\wumgr.exe apps search --scope both --dry-run --json` | Dwa plany natywne. Brak zapytania katalogowego. |

Oczekiwana odmowa na zwykłym koncie potwierdza wyłącznie ochronę dostępu. Pusta lista z udanego odczytu potwierdza enumerację. Przypadek pozytywny staged wymaga konkretnego pakietu. Dla porównania dwóch kont zestaw SID, pełne nazwy i stany z ich rzeczywistych raportów. Zmiana liczby ofert między sesjami jest dopuszczalna.

## Trzy obserwacje terminala

1. Uruchom `.\app\wumgr.exe` w interaktywnym terminalu. W F6 wybierz **Executing token and initiating SID**. W Windows Updates ustaw **Choose WUA search scope**. W Applications wybierz **Search DCAT by scope** lub **Package states and user SIDs**. Sprawdź oznaczenia kontekstu i szczegóły wiersza. Wpisz obserwację w `interactive.csv`.
2. W tej samej sesji zwykłego administratora wybierz F6 i elewację lub uruchom `.\app\wumgr.exe session elevate --yes` interaktywnie. W nowym oknie porównaj oba SID i typ elewacji. WuMgr otwiera osobne TUI i odczytuje własny token. Nie odtwarza wcześniejszego polecenia.
3. Z konta standardowego powtórz żądanie elewacji przy użyciu innego istniejącego konta administratora. W nowym TUI odczytaj inicjatora i wykonawcę, wybierz **Search DCAT by scope → Current user → Local WUA metadata**. Oczekuj komunikatu o różnicy kont. Wybierz jawnie Machine i porównaj wynik. Hasła wprowadza się wyłącznie w systemowym oknie UAC.

Wpisz PASS lub FAIL oraz zaobserwowane zachowanie tylko przy wykonanych obserwacjach. Zwróć katalogi `results-context-*` z `manual.json`, `interactive.csv` i diagnostyką prób. Do analizy wystarczają te małe pliki. Binaria i katalogi workspace nie są częścią raportu.
