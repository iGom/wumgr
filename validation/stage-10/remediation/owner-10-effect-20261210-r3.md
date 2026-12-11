# 10-effect · Enterprise N · stan po B/After i A2/Before

Próba właściciela na `ad35ca04639e44d2a4e517b5934cc2b48cf562b7`, Windows 11 Enterprise N 26300.9974, systemowy NTFS, Retail. Podczas B właściciel używał PowerShell 7.7.1. To odrębna obserwacja od retestu App Installer na LTSC/ReFS.

| Okno | Obserwacja | Status |
|---|---|---|
| A | Obie aplikacje zmieniły wersję w czasie ponad 24 h przy AutoDownload=4 i CSP 0/0. Wcześniejsze ręczne przygotowanie CU03 ogranicza wniosek o inicjacji. | Pomiar właściciela |
| B | W ciągu 24 h 28 min przy AutoDownload=4, Phone Link z DoNotUpdate=1 pozostał na 1.26101.119.0. Cross Device z wartością 0 przeszedł z 1.26101.77.0 do 1.26102.73.0. Raport wiąże staging i rejestrację kontrolnej aplikacji z wuauserv i dokładną rewizją Content. | PASS funkcjonalny dla B |
| A2/Before | Rollback CSP pod SYSTEM, journal `09f851cb-0838-4093-94d2-e2643e6ad6c4`, exit 0, odczyt 0. AutoDownload pozostawał 4. W skanie początkowym Phone Link miał zero dopasowań, Cross Device trzy rewizje Installed. | PENDING_MANUAL_VALIDATION dla pełnego A/B/A2 |

Sprawdzono osobno pliki `EFFECT-12B-Target.json`, `EFFECT-12B-Control.json`, `EFFECT-A2-Restore.json` i `EFFECT-A2-Window.json`. Potwierdzają ustawienia celu i kontroli, odtworzoną wartość i granice okna. Informacje o wersjach, grafie i zdarzeniach pochodzą z raportu właściciela `WuMgr-Stage10-10-effect-checkpoint-2026-12-10-r3.md`.

Według harmonogramu właściciela najwcześniejszy A2/After to 11 grudnia o 20:46:55.6289755 UTC. Przy odczycie XML liczy się faktyczny znacznik System/TimeCreated, ponieważ pliki eksportu zawierają również starsze zdarzenia. Odwracalność efektu, końcowa rejestracja Phone Link i przywrócenie globalnego journalu AutoDownload pozostają otwarte. Plan LTSC dla App Installer można wykonać niezależnie.
