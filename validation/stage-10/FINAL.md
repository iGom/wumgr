# Stage 10 · rozliczenie z 17 grudnia 2026

Właściciel zatwierdził przejście do Stage 11. **41 PASS i 1 OWNER_CLOSED** w historycznej macierzy 42 przypadków po uwzględnieniu retestów. Dwa dodatkowe scenariusze zostają do późniejszego pomiaru. Kolejne fazy tego samego scenariusza mają własne źródła i nie zwiększają historycznego mianownika. [Macierz końcowa z kolumną r4 i dowodami](final-matrix.csv)

| Pomiar | Rozliczenie |
|---|---|
| [r7](remediation/owner-r7.md) | LTSC 26300.10075 ReFS, 34 PASS, 4 FAIL i 4 oczekujące. Wynik obejmuje ręczne korekty. |
| [r3](remediation/owner-r3.md) i [r4](remediation/owner-r4.md) | 38 PASS, 2 FAIL i 2 oczekujące. Poprawione deployment, BlockMap, zachowanie ukończonej pozycji przy anulowaniu. R1 rozliczony na danych właściciela przez produkcyjną projekcję w teście przenośnym. [Migawka r4](remediation/owner-r4.csv) |
| 10-notice | FAIL → PASS. Nowe konto, kolejne wywołanie, wyłączone powiadomienia i rzeczywisty harmonogram na LTSC. [Odbiór FIX-13](remediation/owner-20261206-r6.md) |
| 10-network | FAIL → OWNER_CLOSED. Po powrocie sieci transfer się udał. Pierwotna para 0x80240022 / 0x80D03805 nie wystąpiła w reteście. Odrębny 10-stall zakończył się kontrolowanym przerwaniem i potwierdzonym End/CleanUp. Formalny wynik powtórki sieci pozostał oczekujący, właściciel zamknął FIX-10. [Pomiar](remediation/owner-a04e166-r5.md) |
| 10-uninstall | PASS w przyjętym przez właściciela zakresie CBS. Usunięcie KB5137006 bez restartu, później LCU z wynikiem 3010, odczytem po restarcie i zerem stanów pending. Odmowa wcześniejszego preflightu MumX i brak kwalifikującej się rewizji WUA zachowane. [Pakiet .NET](remediation/owner-a04e166-r5.md) · [LCU](remediation/owner-e64263f-20261208.md) |
| 10-effect | PASS A/B/A2 na Enterprise N 26300.9974 NTFS. W B zaktualizowała się aplikacja kontrolna. W A2 zaktualizował się Phone Link pod innymi ID DCAT. Obie polityki przywrócone. [Końcowy raport r4](remediation/owner-10-effect-r4.md) |

## Retesty dodatkowe i granice odbioru

| Obszar | Wynik zbiorczy |
|---|---|
| F01–04, F08, F11, F13, N1 i N6 | WUA odtworzyło źródła, skan CAB zwrócił 16 ofert, porównanie historii dało 178/178. Cztery role, sprawdzenie SID, odmowa SCM, konflikt, busy, ponawianie i sześć przerwań procesu rozliczone w macierzy. Zachowano wcześniejszy pomiar konkretnej ukrytej rewizji. [Pomiary polityk](../stage-09/owner-26300.10075/README.md) · [Macierz](final-matrix.csv) |
| F05–07, N2–N3, FIX-01–05, 10–11, 14–15, 18 | Zwykły transfer, przedłużenie ważności zasobu, instalacja WUA, anulowanie drugiej pozycji, brak miejsca, deployment i brak zależności odebrane w ich zakresach. Defender ma niezależny pomiar WUA i EXE. Eksport Dolby po elewacji, reuse i konflikt PASS. Odmowy eksportu Gaming Services 0x80070005 i Terminal 0x80246007 pozostają historyczne. [r4](remediation/owner-r4.md) · [r5](remediation/owner-r5.md) · [Enterprise N](remediation/owner-enterprise-n-20261206.md) · [r6](remediation/owner-20261206-r6.md) |
| F09, F12, F14–15 i N5, FIX-06–08, 12–13, 16–17 | CLI/TUI, powłoka Jobs, WPN, historia, TSV/JSON i ustawienia natywne 9/9. Legacy INI odebrano na wcześniejszej wersji, bieżący klient używa JSON. F3 i zakresy myszy potwierdzone w conhost. Powtórki F3/Shift w Windows Terminal wyłączone decyzją właściciela. [Przyczyna WPN](remediation/owner-fix13-wpn.md) · [Obserwacje WPN](remediation/owner-wpn-20261204.md) · [Retest](remediation/owner-981c27d-ltsc-r2.md) |
| F10, N4 i FIX-09 | Reserved Storage 7/7 i CatalogCompare 8/8 na wcześniejszych binariach. Osobny końcowy pomiar automatycznego aktualizowania aplikacji potwierdza efekt polityki rodziny w kontrolowanej konfiguracji. [Raport](remediation/owner-10-effect-r4.md) |
| FIX-19–22, QA i TUI | Xbox Identity jako próba referencyjna, 66/66 dopasowań liści na Enterprise N, osobne przygotowanie i instalacja Xbox TCUI, CbsAfter, Interaction 7/7. Wcześniejszy formalny FAIL QA-03 oraz natywne błędy odroczonej rejestracji zachowane. [Referencja](remediation/owner-xboxidentity-20261206.md) · [Odbiór e64263f](remediation/owner-e64263f-20261208.md) |
| LTSC 26300.10248, 981c27d | Dolby przygotowany i zainstalowany. Terminal po 0x80073D02 przeszedł w installed_deferred po aktywacji, jedna próba. Conhost HostInput i Interaction 4/4 PASS. Pierwsza instalacja Full z niepotwierdzonym stanem FAIL, późniejsze odzyskanie PASS. Instalacja Stub została zatrzymana przed WUA. [Pomiar 07D](remediation/owner-981c27d-ltsc-r2.md) |
| LTSC 26300.10253, f0c4dc9 | 08A oczekujące z powodu dostępności oferty, potem **7 formalnych PASS**. Identyczne wiązanie Stub w obu katalogach, zachowane dwie próby Full, niezależne PS5.1, menu korzenia, zwykłe przygotowanie, instalacja, historia oraz odczyt po restarcie. Osobno potwierdzono diagnostykę TTL i przywrócenie Full 1.30.320.0. [Retest 14–17 grudnia](remediation/owner-f0c4dc9-ltsc.md) · [Zachowany raport CI](remediation/ci-ltsc-r2.json) |

## Do późniejszej weryfikacji

| ID | Status | Warunek wznowienia |
|---|---|---|
| fix21-exact-fe3 · 09 | PENDING_MANUAL_VALIDATION | Rzeczywista oferta Pending z samym exact_fe3. W CatalogVariants porównać niezależne Main, liść, rewizję, SHA-256 i rozmiar. App Installer korzystał z exact_display_and_fe3. |
| qa05-stale-metadata · 10B | PENDING_MANUAL_VALIDATION | Zachować starą migawkę i odczyt przed odświeżeniem właściwego korzenia Pending. Potrzebny dowód odmowy stale_metadata przed zadaniem WUA. Sam plan i diagnostyka czterech starych źródeł rozstrzygają inne pytania. |

Oba scenariusze wracają tylko przy odpowiedniej ofercie. Właściciel zakończył instalację i przywrócił Full. Dla obu przyszłych pomiarów zapisać źródło binariów, build, konto, wolumin i dowody nowej próby. Wszystkie powyższe pomiary Windows wykonał właściciel. Rejestr zachowuje wyniki z różnych wersji programu.
