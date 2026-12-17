# Stage 10 · wyniki i poprawki

**Dokument historyczny.** Rozliczenie z 17 grudnia obejmuje retesty na LTSC i Enterprise N. Pozostały dwa przypadki zależne od dostępności oferty. [Końcowy wynik Stage 10](../FINAL.md)

## Pakiet po odbiorze r6

| Pomiar | Wynik |
|---|---|
| Źródła | `a04e166d676aa5a506af7b72c5323b369613ebb8`, SDK 11.0.100, win-x64 Release. Kompilacja zakończona bez ostrzeżeń i błędów. [Job](https://github.com/iGom/wumgr/actions/runs/47712750631/job/146281998526) |
| Testy | 120/120 jednostkowych oraz trzy zestawy asercji PowerShell PASS. [Lista testów](ci-r6-unit-tests.txt) |
| Pakiet | 49616060 B, SHA-256 `674a2d0630b31dee9eb0b03616f0b6c737e60370d756e1c58d85478fd8c461e3`. [Artefakt](https://github.com/iGom/wumgr/actions/runs/47712750631/artifacts/16013817170) |
| Integralność | 260 plików w manifeście, 261 wpisów zweryfikowanych przez CRC i siedem binariów PE/AMD64. [Raport](ci-r6.json) · [Mały artefakt dowodowy](https://github.com/iGom/wumgr/actions/runs/47712750631/artifacts/16013712136) |
| Walidacja natywna | Nowe zachowania `PENDING_MANUAL_VALIDATION`. FIX-01/13/18 odebrane z wcześniejszego źródła. 10-effect OWNER HOLD. [Odbiór r6](owner-20261206-r6.md) · [Instrukcja](../../../build/stage-10/RETEST.md) |

## Historia przed r6

[Pomiary właściciela r5](owner-r5.md) dokumentują funkcjonalny sukces instalacji Defender, awarię kolektora, różnice między hostami i miejsce awarii powiadomień. [Osobny raport WPN](owner-fix13-wpn.md) wskazuje ostatni zakończony krok i zakres badany przez właściciela.

## Certyfikacja pakietu po r5

| Pomiar | Wynik |
|---|---|
| Źródło i CI | `765b12627f32befde48b86c52ee84c16b08a28c8`, SDK 11.0.100, Release win-x64, 0 ostrzeżeń i 0 błędów. [Job](https://github.com/iGom/wumgr/actions/runs/47159664899/job/144443303014) |
| Testy | 114/114 PASS. Dwie grupy przenośnych asercji PowerShell PASS. Testy obejmują rozpoznawanie sekwencji klawiszy oraz kolektor z niedostępnym, spóźnionym lub pustym logiem. [Wyniki jednostkowe](ci-r5-unit-tests.txt) |
| ZIP | 49533492 B. SHA-256 `f2760947cadafb96091d2e1c55a2e7e42351f824ca36a081aa3e04d9da007f84`. [Pakiet dla właściciela](https://github.com/iGom/wumgr/actions/runs/47159664899/artifacts/15751999827) |
| Kontrole | 255 plików oraz manifest, 256 wpisów odczytanych z kontrolą CRC i porównaniem SHA-256. Siedem plików PE/AMD64. [Metadane i sumy](ci-r5.json) · [Małe dowody CI](https://github.com/iGom/wumgr/actions/runs/47159664899/artifacts/15752239290) |
| Próby Windows | `PENDING_MANUAL_VALIDATION` dla tego źródła. Jedna sesja w Canary i dwie odrębne, nowe okazje do instalacji Defender. [Instrukcja](../../../build/stage-10/RETEST.md) |

## Raport implementacji po r4

## Certyfikacja pakietu po r4

| Pomiar | Wynik |
|---|---|
| Źródło pakietu | `0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1` |
| Windows CI | SUCCESS, run `47098306511`, job `144225059352`. .NET SDK 11.0.100, Release win-x64, 0 ostrzeżeń, 0 błędów. [Job](https://github.com/iGom/wumgr/actions/runs/47098306511/job/144225059352) |
| Jednostkowe | 113/113 PASS. Oddzielny PowerShell Test-DefenderEvidence PASS. [Lista testów z logu CI](ci-r4-unit-tests.txt) |
| Wewnętrzny ZIP | `WuMgr-Stage10-remediation-win-x64.zip`, 49 514 175 B. SHA-256 `9979a01faf3f93609f5b2548bf608304eae130f63491fb87b6d9a45f318b336b`. [Pakiet dla właściciela](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15713897668) |
| Kontrola statyczna i integralność | 253 pliki przed dodaniem manifestu, 254/254 wpisy ZIP sprawdzone przez odczyt CRC i porównanie SHA-256, manifest PASS. Siedem PE/AMD64, w tym osobne podsystemy konsolowy i GUI. Statyczna kontrola wymaganych metod i zależności, parser pięciu skryptów PowerShell. [Małe dowody CI](https://github.com/iGom/wumgr/actions/runs/47098306511/artifacts/15715550282) · [Metadane, SHA i zakres](ci-r4.json) |

Wyniki pochodzą z logu ukończonego joba i metadanych GitHub Actions. Kontrole bajtów wykonał runner CI. Zestaw przeznaczono do odbioru właściciela dla FIX-01, F3, zakresów myszy i powiadomienia.


Właściciel zwalidował `b37a16c67f882719b69b432cbc102c7e460649d8` na LTSC 2024 x64, eKB 26H2, 26300.10075, systemowym ReFS, PowerShell 7.7.0, bez Microsoft Store i Store Purchase App. Ten build przeszedł 111/111 przenośnych testów CI. Wcześniejszy wynik 110/111 dotyczył błędnych literałów TSV w asercji. Pełna historia pomiarów i źródła poszczególnych wyników pozostają w [r7](owner-r7.md), [r3](owner-r3.md), [r4](owner-r4.md) i [macierzy r4](owner-r4.csv).

| FIX | Komponent i zmiana | Automatyczny dowód | Wynik właściciela i kolejny pomiar |
|---|---|---|---|
| 01 | Classic-Probe rozpoznaje dokładną KB2267602 i wersję z tytułu. Osobne dowody: item i historia WUA albo item i exit EXE. Obie ścieżki wymagają AV/AS, zdarzeń i usunięcia z Pending. Pozostałe KB zachowują wymaganie zmiany stanu Installed. | Test-DefenderEvidence.ps1, osobny log CI, oba skrypty w manifeście. | Predykaty i wcześniejsze funkcjonalne instalacje PASS. Retest zintegrowanego kolektora przy następnej okazji. |
| 02 | LocalDeployment weryfikuje dokładne typy i osobne wersje Main/Bundle. | Niezgodne wersje i typy. | PASS Terminal Canary z UI.Xaml.2.8, dodatkowo PowerShell Preview. |
| 03 | PackageBlockMap dekoduje segmenty OPC raz i odrzuca kolizje. | Kodowanie procentowe, niedozwolone segmenty i kolizje. | PASS Dev Home, BlockMap i natywny 0x80073CF3 z brakującym frameworkiem. |
| 04–05 | PayloadOperations i TUI raportują globalny licznik, postęp pozycji, fazę i tytuł podczas Resolving. | Wiele rewizji, oba procenty, abort i fallback ID. | PASS Realtek/ScreenPadMaster i tytuł Dolby. |
| 06 | TableLayout i GroupTable budują osobne nagłówki z licznością i pomijają je przy działaniach. | Grupy, ID, puste wartości i zdarzenia powtarzalne. | PASS grupowania na b37a16c. |
| 07 | ManagerScreen odwraca aktywny klucz bez dialogu po F3. Ctrl+F3 i F6 wybierają kolumnę, kliknięcie używa tego samego stanu. | Porządek rosnący/malejący, porównywanie wersji, remisy i ID. | Kliknięcie nagłówka PASS, F3 historycznie FAIL. Nowe F3 wymaga obserwacji w WT i conhost. |
| 08 | Tabele sekcji oraz History pokazują klienta, źródło, operację, datę, surowy i niezmapowany kod. | Wielokrotność wpisów i kolumny odpowiednie do sekcji. | PASS History i szczegóły. |
| 09 | ReservedStorage odczytuje/ustawia stan natywnym DISM. Journal i readback współdzielą obsługę odmowy, konfliktu oraz restore. | Rozpoznane stany DISM, docelowa wartość i regresje journalu. | ReFS, disabled, Overview i plany PASS. Apply/readback/restore odroczone. |
| 10 | Mapowanie Delivery Optimization zachowuje błąd pozycji oraz ogólny HRESULT WUA. | 0x80D03805 i sąsiednie kody. | `10-network` historycznie FAIL. Offline po A/B/A2. |
| 11 | Eksport mierzy przestrzeń dostępną tokenowi, wykonuje próbny zapis i sprząta staging. Kolektor rozpoznaje dwa źródła disk_full. | Preflight zero bajtów, błędy po rozpoczęciu zapisu. | PASS preflight oraz wcześniejszy natywny 0x80070070. |
| 12 | BackgroundJobs używa osobnego apphosta Windows GUI dla harmonogramu, tej samej logiki skanowania oraz własnego raportu. | Statyczny nagłówek PE i oddzielenie entrypointów. | PASS naturalny trigger, bez okna, Jobs i cleanup. |
| 13 | UserNotice rejestruje proces i tożsamość AppUserModelId w HKCU, używa poprawnego skrótu ponownie, raportuje etap każdej operacji WPN, koreluje kliknięcie z workspace. | Przebieg błędu 0x80070490, ścisła ścieżka protokołu, odrębne stany skanu/powiadomienia. | Wcześniej trzy FAIL, brak widocznego toastu. Prawdziwa faza na starszym buildzie pozostaje nieznana. Na nowym zestawie potrzebne Show, widoczność, klik i Jobs. |
| 14 | InstallerProcess uruchamia wskazany EXE z jawną ścieżką i zachowuje błąd Win32. | Kontrola argumentów i obecności CreateProcessW. | PASS, identyczny whoami na 71/364 znakach. |
| 15 | SessionIdentity rozróżnia członkostwo aktywne/deny-only administracji i Power Users. Eksport respektuje SID i przechowuje odmowę providera. | Preflight, brak uprawnienia, SID, nieokreślone członkostwo i powiązane role. | PASS oba tokeny Power Users. Natywny E_ACCESSDENIED Full zachowany. |
| 16 | TableLayout.Export i F7 kopiują wszystkie przefiltrowane lub zaznaczone rekordy, całe wartości i kolejność. | TSV, cytowanie, JSON, filtr i selekcja. | PASS. |
| 17 | OfferSelection utrzymuje kotwicę ID. TableRangeGesture zachowuje modyfikatory z naciśnięcia do zwolnienia i zużywa syntetyczny klik dokładnie raz. | Zakresy, stabilna kotwica, sumowanie i odrzucenie innego celu. | Shift+strzałki PASS. Shift+klik i Ctrl+Shift+klik wcześniejszy FAIL, wymagany ukierunkowany retest. |

Natywna konfiguracja, tłumaczenia, reguły KB, narzędzia i hooki używają wersjonowanych plików JSON. Właściciel odebrał 9/9 osobnych kryteriów. Historyczny `10-legacy` zachowuje pierwotne źródło oraz wynik w mianowniku 42. R1 ma PASS na rzeczywistym przechwyceniu, przetworzonym przez produkcyjną projekcję i serializację. Selektory DCAT mają przenośny test planu oraz opcjonalne porównanie surowych grafów i filtrów we wszystkich ośmiu kombinacjach. Przyczyna historycznej różnicy wymaga odroczonej obserwacji właściciela.

Jedyna aktywna próba właściciela to `10-effect` na dotychczasowym pakiecie. Dla bieżących poprawek Windows obowiązuje `PENDING_MANUAL_VALIDATION`. [Instrukcja ukierunkowana](../../../build/stage-10/RETEST.md) · [Pełna referencja](../../../build/stage-10/MANUAL.md)

Rejestrację powiadomień oparto na natywnym WinRT, właściwościach skrótu i jawnym AppUserModelID. Faza Show i faktyczne doręczenie mają odrębne dowody. [Microsoft — AppUserModelID skrótu](https://learn.microsoft.com/en-us/windows/win32/shell/enable-desktop-toast-with-appusermodelid) · [Microsoft — tożsamość procesu](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-setcurrentprocessexplicitappusermodelid) · [Przykład rejestracji HKCU](https://github.com/WindowsNotifications/desktop-toasts/blob/master/CPP-WINRT/DesktopToastsCppWinRtApp/DesktopNotificationManagerCompat.cpp)
