# WuMgr — Stage 10: krótki checkpoint r5 (03.12.2026)

**Stage 10 OPEN; Stage 11 niezatwierdzony.** Delta względem r4; nie zastępuje wcześniejszych dowodów. Repo `iGom/wumgr`, branch `feature/stage-10`.

- Testowany build: [`0f5454d9`](https://github.com/iGom/wumgr/commit/0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1); checkpoint implementacji [`aeb44f1`](https://github.com/iGom/wumgr/commit/aeb44f1f36178d27e17dfc3a8d3944bca7d69dab).
- [CI 47098306511](https://github.com/iGom/wumgr/actions/runs/47098306511): 113/113 unit PASS, osobny test predykatów Defender PASS, 0 błędów/ostrzeżeń. Nie jest to odbiór natywny.
- Windows 11 IoT Enterprise LTSC 2024 x64, build 26300.10075, systemowy ReFS, PowerShell 7.7.0.
- Historyczna macierz 42: **38 PASS / 2 FAIL / 2 PENDING**. FAIL: `10-network`, `10-notice`. PENDING: `10-uninstall`, `10-effect`. Nowe retesty dokumentować osobno; nie usuwać historycznych FAIL.

## Nowe wyniki właściciela

| FIX | Status na 0f5454d9 | Dowód / dalsza praca |
|---|---|---|
| 07 | PARTIAL | F3 i Ctrl+F3 bez reakcji w Windows Terminal Canary; wg obserwacji właściciela oba działają w conhost. Brak przypisań F3/Ctrl+F3 w Shortcuts. Zdiagnozować zdarzenia klawiatury na granicy host/Terminal.Gui, nie przepisywać sortowania w ciemno. |
| 17 | PARTIAL / ograniczenie hosta | Shift+klik i Ctrl+Shift+klik w Canary przechodzą w zaznaczanie tekstu terminala; Ctrl+klik działa. W conhost gesty według właściciela działają prawidłowo. Zachować dotychczasową semantykę zaznaczenia; alternatywne gesty lub rozdział zaznaczeń wymagają decyzji właściciela. |
| 13 | FAIL / OPEN | `ToastNotifier.Setting` rzuca `0x80070490`; poprzednie fazy zakończone, `toast.create` i `Show` nieosiągnięte. WU scan exit 0, pending=1. WpnService Stopped/Disabled, WpnUserService Running/Automatic. Cleanup exit 0. Osobny raport FIX-13. |
| 01 WUA | Instalacja PASS / kolektor FAIL | KB2267602, rev 200, AV i AS 1.463.568.0 → 1.463.584.0. Pobranie i instalacja exit 0, dokładny item Succeeded, HRESULT 0; cache Installed. Kolektor przerwany przez brak zdarzeń w momencie odczytu. |
| 01 EXE | PENDING | ManualClassic na kolejnej kwalifikującej się wersji; jeszcze niewykonany na tym buildzie. |

### FIX-01: konkretna regresja kolektora

`Classic-Probe` wywołuje `Get-DefenderUpdates $started $ended` bezpośrednio po instalacji. W `DefenderEvidence.ps1`, `Get-WinEvent -ErrorAction Stop` zgłasza `No events were found that match the specified selection criteria.` i przerywa rescan oraz zapis dowodów. `raw/classic-install.stdout.json` potwierdza sukces pozycji. Końcowe `Get-MpComputerStatus` wykonane przez właściciela potwierdza AV/AS 1.463.584.0. Niezależnie odczytane Event 2000: rekord 1534 (AntiVirus), 1535 (AntiSpyware), 13:33:54.953–954 UTC, Delta, dokładnie 1.463.568.0 → 1.463.584.0. Nie ustalono, czy znacznik czasu zdarzeń wykracza poza pierwotne okno operacji, czy wystąpiło opóźnienie dostępności logu.

Wymagane: odróżnić brak dopasowań od awarii dostępu do logu; ograniczony polling po operacji, jawne granice czasu i korelacja dokładnych przejść; zawsze zachować AV/AS, wynik instalacji, historię WUA i rescan niezależnie od wyniku odczytu eventów. Nie osłabiać kryteriów pozostałych KB. Brak końcowego niezależnego rescan i historii w tym archiwum nie pozwala zaliczyć pełnego automatycznego odbioru FIX-01. Nie powtarzać już zainstalowanej rewizji. Historyczny funkcjonalny PASS pozostaje.

## RESUME

- Astra może kontynuować implementację FIX-07/01 i diagnostykę kompatybilności hostów; FIX-13 właściciel chce również debugować samodzielnie. Uzgodnić zakres zmian, nie dublować prac. Nie zmieniać semantyki FIX-17 bez decyzji właściciela.
- Właściciel: pozostały ManualClassic (gdy pojawi się nowsza kwalifikująca oferta) oraz `10-effect` A/B/A2 na dotychczasowym pakiecie. Retest FIX-01 WUA/07/13 dopiero po odpowiednich zmianach; nie powtarzać zaliczonych testów.
- A/B/A2: nie zmieniać target/control, wspólnych zależności, usług ani polityk. A rozpoczęte 02.12 08:17 UTC; brak nowego dowodu zamknięcia A/B/A2. W bieżącym retestcie Scheduler WpnService ponownie Disabled/Stopped. Odnotować dodatkowe skany WU i instalację Defender (nie target/control); nie restartować eksperymentu automatycznie. Obowiązkowy rollback wg r4: globalny journal `bedbd6ff-ce89-4a16-b489-318767630bea` do 2, oba PFN do 0. Po zakończeniu: FIX-10 offline, DCAT CatalogCompare; FIX-09 apply/readback/restore po odrębnej zgodzie. `10-uninstall` czeka na kwalifikującą rewizję.
- Bez zmian dla zaliczonych FIX-02–06/08/11/12/14–16, R1, native settings 9/9, FIX-09 read/plan. AGENTS.md: agent wyłącznie restore/build/publish/static/unit, właściciel wykonuje natywne próby. Bez VM/KVM i wykonywania WuMgr przez agenta. Logiczne commity z FIX ID, natychmiast push, RESUME.md i weryfikacja remote; zachować stare dowody.

## Podstawa

Checkpoint r4; [RETEST.md](https://github.com/iGom/wumgr/blob/aeb44f1f36178d27e17dfc3a8d3944bca7d69dab/build/stage-10/RETEST.md); wyniki Plan, Interactive, Scheduler, Classic oraz workspace Scheduler i Classic — wszystkie sześć ZIP bez błędów CRC; obserwacje właściciela i uzupełnione XML Event 2000. Nie wykonywano nowej walidacji Windows ani zmian repozytorium w ramach raportu. Pominięto prywatne SID, ścieżki lokalne i zbędne metadane.
