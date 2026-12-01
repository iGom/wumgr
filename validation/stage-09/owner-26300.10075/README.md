# Częściowy odbiór Stage 09 na LTSC/ReFS

Dziewięć archiwów skryptu odpowiada źródłom `a090cae9c8c3b8d0ac1260bfa2f67e0094d06871` i czterem hashom plików z CI. Dziesiąte archiwum zawiera transkrypty oraz wypełnione obserwacje. System właściciela to Windows 11 IoT Enterprise LTSC 2024 x64, eKB 26H2, build 26300.10075, C: ReFS, bez Store i Store Purchase App, PowerShell 7.7.0. [Sumy wejść i wyniki każdego przebiegu](summary.json) · [Obserwacje TUI](observations.csv) · [Manifest i przebieg CI](../results.json)

| Zakres | Wynik na tej konfiguracji |
|---|---|
| Inspect XboxTest i SYSTEM | 6/6 PASS. Odczyt projekcji, partycji urządzenia, planu i odmowy bez potwierdzenia. |
| GlobalRoundTrip | 2/2 PASS. AutoDownload Absent → DWORD 2 → Absent. Lokalny GPO i HKLM zgodne. |
| Device CSP | Gaming Services 0 → 1 → 0, kontrolny GamingApp 0 → 0 po zapisie. Dziennik 760f5a88-ac6d-40fc-a6be-94e2e6e4093c. |
| Dokładna rewizja WUA | Apple USBDevice Driver Update 552.0.0.0, d2090f44-1445-423f-b574-5fb25bee43e6, r1. Właściciel odkrył pierwotnie ukrytą ofertę. Skrypt ukrył ją i przywrócił stan widoczny. Cofnięcie pierwszej zmiany odtworzyło pierwotny Hidden. |
| TUI | Właściciel potwierdził wpisywanie, kopiowanie i wklejanie w WT i conhost. Wypełniony arkusz potwierdza także cały przypadek odczyt–plan–anuluj–historia. Widoczne cztery wpisy restored. |
| Focus08 | Dla obu dokładnych liści 39.118.30001.0 i 39.119.25001.0 odnotowano FAIL eksportu oraz PASS diagnostyki. W obu InstalledBefore, CachedBefore i StagingCreated były true, odmowa 0x80070005 nastąpiła w IUpdate.CopyFromCache. Brak dokładnej rewizji R1 pozostawia pozycję oczekującą. |

Siedem archiwów polityk daje 12/12 wykonanych prób PASS, 11 przypadków według zestawienia właściciela. Dwa dodatkowe przebiegi Focus08 oraz poniższe transkrypty mają własne wyniki.

**SCM.** Odczyt i planowanie SCM oraz WSUS mają PASS. W dzienniku `17d85ede-020e-497f-b156-2f990e8e77b6` UsoSvc zmienił się z Automatic/Running na Disabled/Stopped. Zapis StartType WaaSMedicSvc zwrócił access_denied z raportowanym HRESULT 0x80004005. StartType pozostał 3. Exit 5, incomplete, ostatni krok writing. CIM potwierdził stan usług. Plan cofnięcia i restore miały exit 0. Wszystkie tryby startu wróciły do wartości wejściowych, UsoSvc do Automatic/Running, wuauserv do Manual/Running. WaaSMedicSvc po cofnięciu był Running, początkowo Stopped. Reakcja na wznowienie UsoSvc jest hipotezą. **PASS odzyskiwania częściowego zapisu.**

**WSUS N6.** A `3f45989e-656b-4969-bcfd-18cebb547172` oraz B `121c3886-e906-450e-980d-6f07b5ce2d25` zastosowały zaakceptowane adresy loopback na portach 18530 i 18531 z exit 0. Przy aktywnym B plan oraz restore A zwróciły 5 policy_conflict. LocalGPO i HKLM zachowały B i UseWUServer=1. Restore B przywrócił A. Następny restore A miał **historyczny błąd 0x80070020**, exit 5, incomplete. UseWUServer wrócił do Absent, WUStatusServer miał stan restoring, WUServer applied. Właściciel ponowił ten sam GUID. Exit 0, restored, wszystkie trzy wartości znów Absent w obu źródłach. **PASS konfliktu i końcowego odtworzenia po błędzie dostawcy.**

**Automatyczna aktualizacja.** Po przywróceniu DoNotUpdate=0 nastąpiło przejście 39.119.20001.0 → 39.119.25001.0. Nowe Install / Bundle / Content mają rewizję 1 i identyfikatory efdbb48e-b3a1-4712-b4c3-9c4f07e6811c, c1d97b5c-aac0-47b2-ae28-426407f27226 i 5a685e7c-03d5-4392-a762-59c44ad17e54. Rekordy WindowsUpdateClient 490–494 obejmują skany DCAT od 13:28:39 UTC. Rekord 497 (41) o 13:29:55.3996957 UTC wskazuje SYSTEM, 9MWPM2CQNLHN-Microsoft.GamingServices oraz tę rewizję Install. AppX odnotował Stage pod SYSTEM 13:29:46, zmianę preferowanej wersji 13:29:47, zakończenie Stage 13:29:54, RegisterByPackageFamilyName 13:29:55 i zakończenie rejestracji 13:29:57. To dowód rzeczywistego pobrania i aktualizacji po cofnięciu reguły. Związek przyczynowy z rollbackiem oraz wcześniejsza blokada tej oferty wymagają kontroli A/B/A′. **PENDING_MANUAL_VALIDATION.**

Zdarzenia AppX 735 dokumentują odmowę stagingu wersji 39.118.30001.0 przy nowszej zainstalowanej wersji. Przy wymuszonym transferze możliwy jest systemowy Stage. Rejestracja, jawne wywołanie instalatora i wynik pobierania mają osobne dowody. W archiwum dodatkowym pliki 01–02 są kopiami wejściowych transkryptów, 03 to przepisane fragmenty XML, 04–05 odtworzono z sesji właściciela. Sumy identyfikują oryginalne dane prywatne.
