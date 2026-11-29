# Stage 03 · pakiet ręczny dla właściciela

**Stage 03 zakończony.** Właściciel wykonał poniższą procedurę dla binariów `85d1511`. Wynik odbioru na głównym kliencie z systemowym ReFS to **PASS (26300.10075)**. Poniżej zachowano procedurę pozwalającą zinterpretować zebrane logi. [Pomiar i sumy](../../validation/stage-03/results.json)

## Jedno uruchomienie pakietu

Pomiar przeprowadzono w 64-bitowym PowerShell na Windows 11 IoT Enterprise LTSC 2024 z eKB 26H2, bez obu aplikacji Store. Pole `client26100=false` w oryginalnym raporcie oznacza porównanie numeru buildu z dokładną wartością 26100. Kryterium odbioru spełnia pomiar 26300.10075 na wspólnej bazie. Skrypt dopuszcza kliencki Windows x64 od buildu 26100. [Decyzja o odbiorze](../../COMPATIBILITY.md#weryfikacja-stage-03)

Umieść `WuMgr-Stage03-win-x64.zip` i `SHA256SUMS.txt` obok siebie. W artefakcie z GitHub Actions oba pliki znajdują się w pobranym zewnętrznym archiwum. W ich katalogu wykonaj:

```powershell
$zip = Get-Item .\WuMgr-Stage03-win-x64.zip
$expected = ((Get-Content .\SHA256SUMS.txt -Raw).Trim() -split '\s+')[0]
if ((Get-FileHash $zip.FullName -Algorithm SHA256).Hash -ne $expected) { throw 'SHA-256 mismatch' }
Unblock-File $zip.FullName
Expand-Archive $zip.FullName .\WuMgr-Stage03
Set-Location .\WuMgr-Stage03
.\Invoke-ManualValidation.ps1
```

| Próba | Oczekiwany wynik |
|---|---|
| Aplikacja `wumgr.exe -console -help` | Kod 0, nagłówek pomocy i klasyczne przełączniki. Skrypt zapisuje standardowe wyjście i błędy. |
| Terminal.Gui i Spectre.Console | Otwiera się i zamyka rzeczywista sesja sterownika Windows. W terminalu pojawia się tekst „WuMgr Windows x64”. |
| Windows Update Agent | Aktywacja sesji i `IUpdateSearcher3`, odczyt rzeczywistego `SearchScope`. Przy `Online=false` wpada callback dla `BeginSearch`, `EndSearch` oddaje wynik, `AsyncState` zachowuje wartość typu BSTR. Liczba ofert z lokalnego magazynu może wynieść zero. |
| Harmonogram zadań | Połączenie z lokalną usługą i odczyt ścieżki folderu głównego `\`. |
| Zakończenie | Kod 0 i wartości `PASS` obu prób w `manual.json`. Błąd pozostawia nazwę kroku i HRESULT, jeżeli zwrócił go COM. Limit skanu wynosi 3 minuty, a całego procesu diagnostycznego 270 sekund. |

Wykonywane są odczyty. Skan lokalnego magazynu może uruchomić usługę WUA. Pakiet nie zleca pobrań, instalacji aktualizacji ani zapisu zasad lub zadań. Zależności od usług na zmodyfikowanym systemie są częścią pomiaru.

Po zakończeniu prześlij **cały katalog `results-*`**, również z nieudanej próby. Zawiera `manual.json`, `help.txt`, `help.stderr.txt`, `probe.json` po zakończeniu diagnostyki oraz dziennik kroków `probe.json.jsonl`. Przy przerwaniu ostatni rozpoczęty krok pozostaje w dzienniku. Jeżeli chcesz dodatkowo sprawdzić zachowanie dotychczasowego okna, uruchom osobiście `.\app\wumgr.exe`, obejrzyj przyciski z ikonami, menu narzędzi przez Alt+Spacja i w zasobniku, następnie zamknij okno. Klasyczny start może wyświetlić UAC. Odnotuj wynik osobno wraz z kontekstem konta. W tym etapie aplikacja nadal korzysta z WinForms.
