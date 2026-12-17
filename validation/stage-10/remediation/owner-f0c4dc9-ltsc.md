# App Installer na LTSC · 14–17 grudnia 2026

Właściciel wykonał retest na Windows 11 IoT Enterprise LTSC 2024 x64, build **26300.10253**, C: ReFS, StandardUser, PS 7.7.1 x64. Źródło `f0c4dc9d49f4e9d7ec82151f011e55f92aea3e6b`, SDK 11.0.101. Źródło, numer runu i SHA-256 ZIP oraz EXE z raportu zgadzają się z zachowanym raportem CI. Właściciel potwierdził 270 wpisów ZIP i 269 plików manifestu. [CI](ci-ltsc-r2.json) · [Stan przed poprawką](owner-981c27d-ltsc-r2.md)

Wyniki pochodzą z `WuMgr-Stage10-LTSC-RETEST-f0c4dc9-2026-12-17.md`. SHA-256 raportu `f41a4f01ff27082e9839c24636f5e5ea4ea901e31de915015b90b9eb9e860d7f`. Siedem zaliczonych faz to 08A-R1 i 08D–08I. Odczyty konsolowe, stan początkowy i końcowe przywrócenie Full mają osobne wpisy.

## Oferta i wynik

DCAT `855e8a7c-ecb4-4ca3-b045-1dfa50104289`, CurrentUserOnly. Rodzina `Microsoft.DesktopAppInstaller_8wekyb3d8bbwe`, produkt `9NBLGGH4NNS1`. Korzeń `2ac7cd4c-fa05-422e-9811-da1b3f9457df/1`, liść `cd30030d-3ae4-4ee7-9d2c-07c37c5fa21e/1`. Graf `48a1e48e9b0a110cd14037d1b245723f2d6b823f4edc76467798ec657f2a02f0`. Bundle `2026.1205.334.0`, 219137291 B, SHA-256 `2520e063dbb9166425c33ae992856de849f787a20a341fe4f1b0bd064cb3a8f6`.

| Próba | Wynik | Obserwacja |
|---|---|---|
| 08A | PENDING_MANUAL_VALIDATION, historyczny | Pierwszy skan bez aktualnej oferty. Po późniejszym odczycie wykonano 08A-R1. |
| 08B/C | PASS | Main Stub 319, przed drugim skanem Stub 309. Przyczyna zmiany między pomiarami jest nieznana. |
| 08A-R1 · FIX-22 | PASS | Czysty katalog i kopia z historią wybrały tę samą parę Stub 1.30.309.0 → 1.30.319.0, zero aktywnych prób. W kopii zachowana jedna generacja Full z dwoma wynikami. SHA-256 oryginału pozostał `94950c127cb4d40fe6cfd61b2366691ae732c36789d7e88af2d1f8c76ff20ef1`. |
| 08D · FIX-21 / QA-05 | PASS | `exact_display_and_fe3`, `native_preference_stub`, zgodna referencja i odczyt cached. Trzy dry-run bez zmiany cache. Windows PowerShell 5.1.26100.10248 x64 odczytał IsStub=true i Stub, exit 0. Zachowano historyczny FAIL PS7. |
| 08E · FIX-UI-03 | PASS | Właściwy root/SID, po jednej akcji statusu, przygotowania i podglądu, cache=false. |
| 08F · FIX-19 | PASS | Zwykłe przygotowanie, forced=false, 5 483 815 B, 41 callbacków, 6679 ms, oba HRESULT 0. Cache false → true, installed=false, Main 309 zachowany. |
| 08G · FIX-19 / FIX-22 | PASS | Jawna instalacja WUA, nativeJobStarted=true, orcSucceeded i HRESULT 0 dla obu poziomów, installed false → true, Main Stub 319 zarejestrowany, pending false/false, bez restartu. |
| 08H · FIX-22 | PASS | Pełny record zgodny z wynikiem instalacji. Próba `9a820a19-9caa-47b2-99dd-48f4efa5132f` w generacji `35839cc3-9939-4935-a709-01303d8c26c5` ma succeeded/confirmed. Dwie wcześniejsze próby Full zachowują succeeded/legacy_unknown. Łącznie trzy próby. Nowe unconfirmed pokrywa test przenośny. |
| 08I · FIX-21 | PASS | 17 grudnia o 15:25:57 UTC po restarcie niezależny odczyt AppX i WinRT potwierdził przewidziany Main x64 1.30.319.0, IsStub=true i Stub. |
| 09 | PENDING_MANUAL_VALIDATION | Filtr świeżego skanu bez wierszy Pending. Brak rzeczywistej oferty do weryfikacji samego exact_fe3. |
| 10A · QA-05 | PASS | Offline exit 5, partial, 11 z 11 Installed oznaczonych stale, źródła WUA, PackageManager, DisplayCatalog, FE3. |
| 10B | PENDING_MANUAL_VALIDATION | Plan instalacji wcześniej odebranego korzenia zwrócił 0. Odmowa na wygasłej ofercie Pending wymaga osobnej obserwacji. |
| Przywrócenie Full | PASS | Właściciel przywrócił Full ze zweryfikowanego bundle. Odczyt WinRT potwierdził 1.30.320.0 x64, IsStub=false, Full. |

## Dowody z raportu właściciela

Dziewięć archiwów, 110/110 wpisów CRC według właściciela. Odczyty TTL, wynik filtra skanu, preferencje końcowe i przywrócenie pochodzą także z konsoli właściciela.

| Archiwum | Wpisy | SHA-256 |
|---|---:|---|
| `FIX22-08B-20261214-084402.zip` | 5 | `9f8056336507317043bb7e653a4ffe5b8255b3beb63b743c86757a64f25723da` |
| `results-stage10-AttemptHistory-20261214-101506-274-759a3a.zip` | 9 | `541e605dc7a4426bab5f21082497685002be5436361aa8f0572c21fabe4bb8c5` |
| `results-stage10-BindingControl-20261214-083713-634-4a1cc9.zip` | 8 | `aa5be6a234502ff285719870c4206dc71e298dc67eb5a3a8e45e4c72686aa0dc` |
| `results-stage10-BindingControl-20261214-093955-371-35d76d.zip` | 18 | `e227a197b335c04805035847eb164c2ba25902e401e7f5946e492e9ea3216059` |
| `results-stage10-CatalogInstallRoot-20261214-101420-920-d249c7.zip` | 16 | `112409792e4a6a2c71234bd1c3df2558f3bde927b99a57e318c902014d445ed7` |
| `results-stage10-CatalogPrepare-20261214-101324-082-d5056d.zip` | 16 | `36f28c56e044e4f42a965352f236fee678e1820c48596cd957f7df1fdc8b4792` |
| `results-stage10-CatalogVariants-20261214-100635-452-290c5a.zip` | 26 | `b3208ce1f28cc2163424d3547ce322b0019e23176ea45803ef70eede13bd4873` |
| `results-stage10-Interaction-20261214-100722-916-a07f96.zip` | 6 | `5f11554d975d4d7ccc65343d5a2837ba02878781e5b9d9ffee2d4823ea989ce5` |
| `results-stage10-VariantAfter-20261217-152557-299-7a36d4.zip` | 6 | `2b041d5194370773a3d05efe48007affe4f65a117b4954501c6517ab9b6b1659` |
