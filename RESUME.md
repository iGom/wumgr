# WuMgr · punkt wznowienia

**Stage 01 — Comprehensive Audit zakończony 29 listopada 2026. Następny etap to Stage 02 — Baseline Build.** Checkpoint stanowi commit dodający pięć dokumentów na gałęzi `audit/stage-01`. Gałąź została wyprowadzona bezpośrednio z oryginału. Kolejne etapy prowadzić w osobnej gałęzi lub serii commitów.

| Element | Trwały punkt odniesienia |
|---|---|
| Repozytorium | [iGom/wumgr](https://github.com/iGom/wumgr) |
| Oryginalny kod do kompilacji | [2f02767cc1b7882cb2f913cc2a5ab5cfed733203](https://github.com/iGom/wumgr/commit/2f02767cc1b7882cb2f913cc2a5ab5cfed733203), drzewo `cf95ea5832f023806b2f9fb4ff9723b2d21085f8` |
| Dokumentacja Stage 01 | [Gałąź audytu](https://github.com/iGom/wumgr/tree/audit/stage-01) · [Audyt i F01–F15](AUDIT.md) · [Architektura](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Zgodność, źródła i procedury](COMPATIBILITY.md) |
| Podstawa techniczna DCAT | R1 w [macierzy](COMPATIBILITY.md), raport `GamingServices-DCAT-WUA-APPXBUNDLE-recovery-2026-11-28.md`, SHA-256 pliku MD `ad337b5e3030243a1729c378b56f6ccd99b51b102ad42ae75b5741363385da02` |

## Co wykonano

- Porównano HEAD forka i upstream, odczytano rekurencyjne drzewo i sprawdzono tożsamość wszystkich 64 plików. Ustalono różnicę między commitem źródłowym, tagiem `v1.1` i numerem assembly.
- Prześledzono ścieżki GUI → WUA, ręcznego download/install, polityk i usług, konfigurację, narzędzia, historię oraz przełączniki. W [audycie](AUDIT.md) zapisano inwentarz funkcji i konkretne miejsca wymagające regresji.
- Siedem raportów Windows powiązano z zakresem ich pomiarów. Zweryfikowano kontrakty Microsoft dla zakresów, wyboru usługi, wyszukiwania, eksportu, ukrywania i CSP. Wyodrębniono hipotezy i przypadki bez dowodu.
- Zaprojektowano `WuMgr.Core`, `WuMgr.Cli`, `WuMgr.Tui` i `WuMgr.Tests`, tożsamość ofert, per-user DCAT, osobne pobranie/eksport/instalację oraz odwracalne zmiany polityk. Rozpisano kryteria odbioru Stage 02–11.
- Kontrola dokumentacji objęła parsowanie pięciu plików jako GitHub Flavored Markdown, zgodność odsyłaczy w repozytorium i zakresów linii przypiętego kodu, obecność dziewięciu sekcji TUI, jedenastu etapów i trzynastu procedur Windows. Identyfikatory oraz skróty referencyjnego pakietu porównano z tekstem R1.

**Wyniki uruchomieniowe tego checkpointu.** W Stage 01 wykonano analizę źródeł i kontrole dokumentacji. Build klasyczny, testy .NET, WUA/AppX na Windows, GitHub Actions, próby polityk i instalacje mają status `not run`. Jedynym źródłem wyników eksperymentalnych DCAT i ReFS na tym etapie są wcześniejsze raporty. Kod EXE, projekt MSBuild i workflow zachowują stan bazowej rewizji.

## Wejście do Stage 02

1. Pobrać gałąź `audit/stage-01`. Dla współdzielonej pracy zachować commit dokumentacji w historii następnej gałęzi. Do kompilacji użyć osobnego worktree z dokładnym SHA oryginału podanym wyżej.
2. Wykonać B0 z [procedury Windows](COMPATIBILITY.md). Zebrać pełny MSBuild, reference assemblies 4.6.1, wersje typelibs WUA i Task Scheduler, architekturę i logi Debug/Release. Zapisać SHA-256 obu EXE oraz rzeczywisty wynik uruchomienia.
3. Wykonać dostępne B1–B6, odnotować warunki oraz braki. Oddzielić własny build od paczki wydania upstream, zwłaszcza tłumaczenia i narzędzia. Zachować przykłady do regresji z identyfikatorami F01–F15.
4. Zakończyć Stage 02 własnym commitem, wynikiem testów i aktualizacją tego pliku. **Stage 03** jest miejscem na zmianę TFM, wrapperów COM, konfiguracji projektu i zależności.

Na późniejsze etapy pozostają ocena interop na docelowym SDK, działanie CSP na konkretnym stanie zarządzania LTSC, pełna weryfikacja zaufania podpisu na Windows, inne pakiety/architektury i działanie obu interfejsów na rzeczywistym systemie. W R1 zakończono ustalanie źródła Gaming Services oraz odzyskanie archiwum. Wrócić do tego przypadku przy testowaniu nowego backendu, korzystając z zapisanej tożsamości, grafu i hashy.
