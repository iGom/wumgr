# WuMgr · punkt wznowienia

**Stage 03 zakończony. Właściciel odebrał go na głównym kliencie 26300.10075.** Punkty wejścia to [checkpoint Stage 02](https://github.com/iGom/wumgr/commit/0ca0c1e6c76aa9e45a06d95a997dee8a5fb5e004) i [decyzja architektoniczna 0eaba9e](https://github.com/iGom/wumgr/commit/0eaba9ef306af2a0a1978d279a9661704c08aa55).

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
- **Kryteria z wejścia do Stage 03.** Wprowadzić udokumentowane właściwości MSBuild i `global.json` (`11.0.100`, `latestPatch`, `allowPrerelease=false`). Zweryfikować targeting pack na czystym restore, zależności terminalowe i COM Interop na .NET 11, działanie CA1416 oraz uruchomienie na głównym kliencie x64 ze wspólnej gałęzi serwisowej. Wyniki właściwego rozwiązania są w checkpoincie Stage 03 poniżej. [Konfiguracja](ARCHITECTURE.md#konfiguracja-stage-03) · [Procedura Windows](COMPATIBILITY.md#weryfikacja-stage-03)

## Checkpoint Stage 02

Oryginalne `wumgr.sln` skompilowało się w Debug i Release na Windows Server 2022 Datacenter x64. Dla obu konfiguracji pełny MSBuild zgłosił siedem ostrzeżeń `MSB3305` podczas importu COM i zero błędów. EXE Release wyświetlił pomoc i zakończył ją kodem 0. Podstawowy skan oryginalnego WuMgr przeszedł przez usługę Windows Update. Liczbę ofert, pełne SHA-256, wersje narzędzi i wyniki B0–B6 zapisano przy artefaktach. [Raport Stage 02](baseline/stage-02/README.md) · [Wyniki pomiaru](baseline/stage-02/results.json) · [Oba EXE i logi](baseline/stage-02/classic-baseline.zip)

## Checkpoint Stage 03

Kod pochodzi z [85d1511](https://github.com/iGom/wumgr/commit/85d15115427b7c23ee0348e6a72453c93beae6f6). Gałąź `modernize/stage-03` zawiera również zapis wyników. Drzewo katalogu `baseline` jest identyczne z `0ca0c1e`. Klasyczny build i siedem ostrzeżeń MSB3305 pozostają dostępne w artefaktach Stage 02.

| Czynność | Wynik |
|---|---|
| Czysty restore na Windows | SDK `11.0.100`, locked mode, osobny pusty cache NuGet. W obu projektach referencja kompilatora pochodzi z `Microsoft.Windows.SDK.NET.Ref/10.0.28000.87`. Efektywne minimum `10.0.26100.0`, C# 15, x64. |
| Właściwa aplikacja i diagnostyka | Debug i Release mają po 0 błędów. Wszystkie 222 ostrzeżenia w każdej konfiguracji dotyczą projektu aplikacji. 219 dotyczy analizy nullowalności, dwa to CA2200 w TokenManipulator, jedno to SYSLIB0014 w historycznym downloaderze. Liczby dotyczą jednej konfiguracji. |
| CA1416 | Niezabezpieczone wywołanie metody oznaczonej jako dostępna od 28000 dało 1 błąd CA1416. Po usunięciu kontrolnego wywołania projekt diagnostyczny zbudował się z 0 błędów i 0 ostrzeżeń. |
| COM i zależności | Normalny build korzysta z przypiętych referencji x64, a kompilator osadza użyte typy. Odczyt metadanych opublikowanych DLL wykazał 75 typów WUA/Task Scheduler w aplikacji i 18 w diagnostyce. Osobny import TlbImp zgłosił siedem TI3015 dla akcesorów ParentHwnd i GetRunTimes. Terminal.Gui 2.6.0 oraz Spectre.Console 0.57.2 są w lockfile diagnostyki. Wybrany natywny plik Onigwrap to `libonigwrap.dll` dla win-x64. |
| Publikacja | Jeden zestaw self-contained dla właściciela. Sprawdzono CRC archiwum, SHA-256 względem manifestu, nagłówki PE/AMD64 oraz brak odwołań assembly do zewnętrznych wrapperów. Właściciel potwierdził działanie opublikowanych binariów na głównym kliencie 26300.10075. |

[Wyniki i sumy](validation/stage-03/results.json) · [Pełne tekstowe logi w repozytorium](validation/stage-03/build-logs.zip) · [Build i binlogi w Actions](https://github.com/iGom/wumgr/actions/runs/46309042305) · [Zestaw dla właściciela](https://github.com/iGom/wumgr/actions/runs/46309042305/artifacts/15329390852) · [Instrukcja i oczekiwane wyniki](build/stage-03/MANUAL.md)

Wersja przejściowa zachowuje formularz i Dispatcher. Zastąpiono wycofane API menu, grup ListView i ACL odpowiednikami .NET, przeniesiono ustawienie DPI oraz wskazano `wumgr.exe` przy rejestracji autostartu i zadań. Stage 04 wydzieli Core. Stage 05 zastąpi formularz. Obecny projekt `WuMgr.Tests` dostarcza wykonywalną diagnostykę do użytku właściciela.

**Odtworzenie kompilacji.** W czystym checkout z Git, stabilnym SDK .NET 11 x64 z pasma 11.0.1xx oraz PowerShell 7 na Windows uruchomić z katalogu rozwiązania:

```powershell
pwsh -File .\build\stage-03\Build.ps1
```

Wynik trafia do `artifacts/stage-03/`. Skrypt zapisuje ZIP, SHA-256 i logi, w tym binlogi obu konfiguracji. Domyślny build działa z wersjonowanymi definicjami COM. Opcjonalna regeneracja korzysta z x64 TlbImp z .NET Framework SDK oraz z opisanych bibliotek typów Windows. Generator zapisuje wersje i hashe rzeczywistych wejść i wyjść. [Generator](build/interop/Import-TypeLibraries.ps1) · [Pochodzenie wrapperów](interop/provenance.json)

## Walidacja właściciela na 26300.10075

**Stage 03 zakończony — PASS na systemowym ReFS.** Główna konfiguracja projektu to zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, build `26300.10075`, systemowy wolumin `C:` na ReFS, bez `Microsoft.WindowsStore` i `Microsoft.StorePurchaseApp`. Binaria z `85d1511` działały z runtime .NET 11.0.0. Diagnostykę uruchomiono z podniesionym tokenem w MTA. Cztery SHA-256 zgadzają się z binariami, manifestem i checkpointem `852c1d2`. Wszystkie 20 kroków ma zgodne pary w dzienniku JSONL. Pomoc i diagnostyka zwróciły kod 0. Właściciel uruchomił także właściwy formularz i sprawdził listy. Dwa skany aplikacji wypisały po 20 tytułów i po 0 oczekujących. Log CAB kończy się po rozpoczęciu skanu. Menu zasobnika/systemowe i końcowy wynik skanu CAB mają osobny status funkcjonalny `PENDING_MANUAL_VALIDATION`. [Pomiar](validation/stage-03/owner-26300.10075/probe.json) · [Log aplikacji z rozmowy, z anonimową ścieżką profilu](validation/stage-03/owner-26300.10075/application.txt)

## Wznowienie od Stage 04

Pierwsze niezależne prace to wydzielenie modeli operacji i tożsamości oraz odczytu istniejących danych INI do `WuMgr.Core`, z testami jednostkowymi na zapisanych przypadkach F01–F15. Można je rozpocząć z checkpointu Stage 03 bez oczekiwania na pomiar ręczny. Po otrzymaniu katalogu `results-*` dopisać zaobserwowane wyniki do macierzy i odnieść je do SHA binariów. Pomiar callbacków i interop Stage 03 został przyjęty. Nowy backend otrzyma własne przypadki funkcjonalne. Właściciel wykonuje jeden pakiet prób na koniec etapu. [Stałe zasady pracy](AGENTS.md)

Na późniejsze etapy pozostają działanie CSP na konkretnym stanie zarządzania LTSC, pełna weryfikacja zaufania podpisu na Windows, inne pakiety na `win-x64` i działanie obu interfejsów na rzeczywistym systemie. W R1 zakończono ustalanie źródła Gaming Services oraz odzyskanie archiwum. Wrócić do tego przypadku przy testowaniu nowego backendu, korzystając z zapisanej tożsamości, grafu i hashy.
