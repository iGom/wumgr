# FIX-09 · 10-effect · odbiór A/B/A2

**PASS właściciela, 12 grudnia 2026, 18:33:02 UTC.** Windows 11 Enterprise N 26300.9974, NTFS, kanał Retail, PS 7.7.1. WuMgr `ad35ca04639e44d2a4e517b5934cc2b48cf562b7`. Źródłem jest końcowy raport właściciela `WuMgr-Stage10-10-effect-checkpoint-2026-12-12-r4.md`. Wcześniejsze wpisy automatyczne Observe nadal opisują stan z momentu zbierania danych. [Przebieg do A2/Before](owner-10-effect-20261210-r3.md)

Dla Phone Link (`Microsoft.YourPhone_8wekyb3d8bbwe`) i kontroli Cross Device (`MicrosoftWindows.CrossDevice_cw5n1h2txyewy`) właściciel zaobserwował następujące zmiany przy AutoDownload=4.

| Okno | DoNotUpdate cel / kontrola | Phone Link | Cross Device |
|---|---|---|---|
| A | 0 / 0 | 0.26062.148.0 → 1.26102.184.0 | 0.26062.105.0 → 0.26102.73.0 |
| B | 1 / 0 | 1.26101.119.0 przez całe okno | 1.26101.77.0 → 1.26102.73.0 |
| A2 | 0 / 0 | 1.26101.119.0 → 1.26102.184.0 | 1.26102.73.0 przez całe okno |

Po kontrolowanym obniżeniu wersji przed B dostępne były obie aktualizacje. Dowód obejmuje powstrzymanie aktualizacji rodziny w B, aktualizację kontrolną, zmianę wersji celu po wycofaniu blokady i odtworzenie polityk. A obejmowało wcześniejszy ręczny staging. W B oraz A2 docelowa wersja Phone Link była taka sama, ale jej identyfikatory rewizji zmieniły się. Zakres odbioru to automatyczna aktualizacja rodziny w tej konfiguracji. Przypięcie konkretnej wersji pozostaje poza zakresem.

| Zdarzenia AppXDeploymentServer, UTC | Odczyt |
|---|---|
| B, 10 grudnia 12:14:55–12:15:05 | Rekordy 10704, 10721, 10727 i 10759, staging i rejestracja Cross Device. Content `01d81087-6c76-4701-ad83-144048fce04f/1`. |
| A2, 11 grudnia 12:17:23–12:17:49 | Rekordy 12015, 12091, 12097, 12099 i 12133, staging i rejestracja Phone Link. Content `2c07e073-60ca-4c0a-a19b-6b0c8f4b0c54/1`. |

Obie sekwencje przypisano wuauserv według SystemTime. Końcowy skan DCAT 35/123/135 korzeni/węzłów/krawędzi, zero problemów. Install Phone Link `1e20e9b8-d6ca-4efd-8106-8b998662ea30/1`, Bundle `9c6e5dd2-67f7-4f70-bdf0-5a691019dcc9/1` i Content miały installed=true. Oba liście Content zgłaszały downloaded=false przy potwierdzonej rejestracji.

SYSTEM przywrócił journal CSP `09f851cb-0838-4093-94d2-e2643e6ad6c4` przed A2. Po A2/After podniesiony administrator przywrócił `50d4f652-17d1-4d36-bb5c-5b3409857239`. Oba exit 0, bez konfliktu i restartu. Końcowe CSP 0/0, AutoDownload 2 w LocalGPO i HKLM, RSoP LocalGPO z pierwszeństwem 1.

## Dowody według raportu r4

| Archiwum | Wpisy CRC | SHA-256 |
|---|---:|---|
| `results-stage10-Observe-20261208-152639-767-e2d843.zip` | 30/30 PASS | `6d4b909dfde40253f252561844d30a0b1617505df5bac13c5f18964bb78f9b0b` |
| `results-stage10-Observe-20261209-153402-845-aeff99.zip` | 28/28 PASS | `3b377f21f04482107dfdbd7829427c0cb5b394d1318cdfb54a3c1d19f323883e` |
| `results-stage10-Observe-20261209-200842-338-52e8fb.zip` | 30/30 PASS | `b3b4a229b9754e696020c60f323c8bb9582dd54fbef70e58f931d71d7b6d9ff1` |
| `EFFECT-10A-20261209-200301.zip` | 2/2 PASS | `355e79a58a9977f24fba57154802e47eed7aadba6f9e6f91ffce26b87035f149` |
| `results-stage10-Observe-20261210-203954-728-eedb98.zip` | 28/28 PASS | `763b6d8297f098ecd9ff9543e90b3a45ef6e196d1249534d1909f4cc4642b879` |
| `EFFECT-B-After-20261210-204043.zip` | 5/5 PASS | `75215eb42a95197c6728c1b5ea28fcb949722973ca75ed859395141735a121c5` |
| `results-stage10-Observe-20261210-204731-818-83efb7.zip` | 28/28 PASS | `22504b52e835e5598dc09010d4616e634a95a59345862a7e0710fbe0464c168d` |
| `results-stage10-Observe-20261212-182359-532-8332dd.zip` | 28/28 PASS | `17d91b8d2f519d2e218a7cdf7ae5b336a7b2851d189799575ad7d4dd209e4521` |
| `EFFECT-A2-After-20261212-182451.zip` | 5/5 PASS | `8900665304656331d39bd0be64f7384ac83bed92a5d70656e0b4a7eecdba506b` |
