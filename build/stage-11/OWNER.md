# Stage 11 · odbiór wariantów przenośnych

Tylko właściciel uruchamia tę próbę. Na głównym LTSC x64 z ReFS użyj zwykłego konta i PowerShell 7.4+ w interaktywnym terminalu. Oba przypadki są nowe i dotyczą wyłącznie startu z opublikowanych archiwów. Otwórz katalog z `SHA256SUMS.txt` i oboma ZIP. Porównaj wartości w tym pliku z raportem konkretnego przebiegu Actions, a do `-Source` przekaż pełny commit źródeł wskazany w tym raporcie.

```powershell
.\Confirm-Portable.ps1 -Source '<40 znaków SHA źródeł>'
```

| ID | Warunki i oczekiwany wynik | Stan przed próbą |
|---|---|---|
| 11-launch-self-contained | Pakiet z własnym runtime. Zgodność archiwum i manifestu, CLI widzi bieżący token, czytelne Overview, F10 kończy z kodem 0. | PENDING_MANUAL_VALIDATION |
| 11-launch-framework-dependent | Dostępny .NET Runtime 11 x64. Taki sam wynik przy uruchomieniu mniejszego pakietu. | PENDING_MANUAL_VALIDATION |

Jeżeli runtime 11 x64 jest niedostępny, wybierz `-Mode self-contained`. Drugi przypadek zachowuje stan oczekujący. Do późniejszej próby jednego wariantu służy `-Mode framework-dependent`.

Skrypt tworzy osobne workspace i sprawdza sumy przed startem każdej aplikacji. Po otwarciu TUI obejrzyj Overview, zakończ przez F10 i wpisz PASS lub FAIL. Enter odkłada ocenę. Przekaż tylko `results-11-*\*.result.json` po sprawdzeniu ewentualnego tekstu błędu. Pełny stdout z SID, stderr, workspace i rozpakowane pliki pozostają lokalnie. W razie problemu dołącz oczyszczony fragment stderr oraz nazwę hosta terminala.

`exact_fe3` i `stale_metadata` pozostają odłożone do wystąpienia właściwych ofert. Procedurę wydania i znane ograniczenia opisano w repozytorium.
