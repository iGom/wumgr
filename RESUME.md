# WuMgr · punkt wznowienia

**Stage 02 — Baseline Build zakończony 29 listopada 2026. Następny etap to Stage 03 — Build Environment Modernization.** Gałąź `baseline/stage-02` wywodzi się z [decyzji architektonicznej 0eaba9e](https://github.com/iGom/wumgr/commit/0eaba9ef306af2a0a1978d279a9661704c08aa55).

| Element | Trwały punkt odniesienia |
|---|---|
| Repozytorium | [iGom/wumgr](https://github.com/iGom/wumgr) |
| Oryginalny kod do kompilacji | [2f02767cc1b7882cb2f913cc2a5ab5cfed733203](https://github.com/iGom/wumgr/commit/2f02767cc1b7882cb2f913cc2a5ab5cfed733203), drzewo `cf95ea5832f023806b2f9fb4ff9723b2d21085f8` |
| Dokumentacja Stage 01 | [Pierwotny checkpoint fe70219](https://github.com/iGom/wumgr/commit/fe702190caa68231af0517ac54c8c6143c9299f1) · [Gałąź audytu](https://github.com/iGom/wumgr/tree/audit/stage-01) · [Audyt i F01–F15](AUDIT.md) · [Architektura](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Zgodność, źródła i procedury](COMPATIBILITY.md) |
| Podstawa techniczna DCAT | R1 w [macierzy](COMPATIBILITY.md), raport `GamingServices-DCAT-WUA-APPXBUNDLE-recovery-2026-11-28.md`, SHA-256 pliku MD `ad337b5e3030243a1729c378b56f6ccd99b51b102ad42ae75b5741363385da02` |

## Co wykonano w Stage 01

- Porównano HEAD forka i upstream, odczytano rekurencyjne drzewo i sprawdzono tożsamość wszystkich 64 plików. Ustalono różnicę między commitem źródłowym, tagiem `v1.1` i numerem assembly.
- Prześledzono ścieżki GUI → WUA, ręcznego download/install, polityk i usług, konfigurację, narzędzia, historię oraz przełączniki. W [audycie](AUDIT.md) zapisano inwentarz funkcji i konkretne miejsca wymagające regresji.
- Siedem raportów Windows powiązano z zakresem ich pomiarów. Zweryfikowano kontrakty Microsoft dla zakresów, wyboru usługi, wyszukiwania, eksportu, ukrywania i CSP. Wyodrębniono hipotezy i przypadki bez dowodu.
- Zaprojektowano `WuMgr.Core`, `WuMgr.Cli`, `WuMgr.Tui` i `WuMgr.Tests`, tożsamość ofert, per-user DCAT, osobne pobranie/eksport/instalację oraz odwracalne zmiany polityk. Rozpisano kryteria odbioru Stage 02–11.
- Kontrola dokumentacji objęła parsowanie pięciu plików jako GitHub Flavored Markdown, zgodność odsyłaczy w repozytorium i zakresów linii przypiętego kodu, obecność dziewięciu sekcji TUI, jedenastu etapów i trzynastu procedur Windows. Identyfikatory oraz skróty referencyjnego pakietu porównano z tekstem R1.

**Wyniki uruchomieniowe audytu.** W Stage 01 wykonano analizę źródeł i kontrole dokumentacji. Build klasyczny, testy .NET, WUA/AppX na Windows, GitHub Actions, próby polityk i instalacje mają status `not run`. Jedynym źródłem wyników eksperymentalnych DCAT i ReFS na tym etapie są wcześniejsze raporty.

## Decyzja po Stage 01

- **Cel.** .NET 11 STS, C# 15, Windows SDK `10.0.28000.0`, TFM `net11.0-windows10.0.28000.0`, `SupportedOSPlatformVersion=10.0.26100.0`. Wydanie wyłącznie `win-x64` dla Windows 11 od 24H2, w tym LTSC 2024. Terminal.Gui dla TUI i Spectre.Console dla CLI. [Założenia platformy](ARCHITECTURE.md#platforma-docelowa)
- **Wykonana próba.** Właściciel projektu potwierdził kompilację minimalnego projektu na .NET SDK `11.0.100`. Domyślnie wystąpił `NETSDK1140`. Łączne ustawienie `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true` dało build bez błędów. Ten wynik dotyczy przykładu z podanym TFM.
- **Do wykonania w Stage 03.** Wprowadzić udokumentowane właściwości MSBuild i `global.json` (`11.0.100`, `latestPatch`, `allowPrerelease=false`). Zweryfikować targeting pack na czystym restore, zależności terminalowe i COM Interop na .NET 11, działanie CA1416 oraz uruchomienie na klienckim Windows x64 build 26100. Pełna aplikacja i jej zależności oczekują na weryfikację. [Konfiguracja](ARCHITECTURE.md#konfiguracja-stage-03) · [Procedura Windows](COMPATIBILITY.md#weryfikacja-stage-03)

## Checkpoint Stage 02

Oryginalne `wumgr.sln` skompilowało się w Debug i Release na Windows Server 2022 Datacenter x64. Dla obu konfiguracji pełny MSBuild zgłosił siedem ostrzeżeń `MSB3305` podczas importu COM i zero błędów. EXE Release wyświetlił pomoc i zakończył ją kodem 0. Podstawowy skan oryginalnego WuMgr przeszedł przez usługę Windows Update. Liczbę ofert, pełne SHA-256, wersje narzędzi i wyniki B0–B6 zapisano przy artefaktach. [Raport Stage 02](baseline/stage-02/README.md) · [Wyniki pomiaru](baseline/stage-02/results.json) · [Oba EXE i logi](baseline/stage-02/classic-baseline.zip)

## Wejście do Stage 03

1. Utworzyć gałąź modernizacji z checkpointu `baseline/stage-02`. Do porównań używać zarchiwizowanych binariów, danych testowych i wyników B0–B6. Otwarte próby z hosta klienckiego mają procedury w raporcie.
2. Wprowadzić uzgodnioną [konfigurację MSBuild i global.json](ARCHITECTURE.md#konfiguracja-stage-03). Zastosować ją w modernizowanych projektach. Klasyczna rewizja pozostaje pod wyżej podanym SHA.
3. Sprawdzić odtworzenie targeting packa, CA1416, zależności terminalowe oraz WUA i Task Scheduler w procesie .NET 11 x64 na Windows 11 build 26100. Zachować wejścia i pochodzenie wrapperów COM. Siedem ostrzeżeń z kompilacji klasycznej stanowi punkt porównania. [Kryteria odbioru](COMPATIBILITY.md#weryfikacja-stage-03)

Na późniejsze etapy pozostają działanie CSP na konkretnym stanie zarządzania LTSC, pełna weryfikacja zaufania podpisu na Windows, inne pakiety na `win-x64` i działanie obu interfejsów na rzeczywistym systemie. W R1 zakończono ustalanie źródła Gaming Services oraz odzyskanie archiwum. Wrócić do tego przypadku przy testowaniu nowego backendu, korzystając z zapisanej tożsamości, grafu i hashy.
