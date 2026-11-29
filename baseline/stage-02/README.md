# Stage 02 — Baseline Build klasycznego WuMgr

Punktem odniesienia jest [źródło 2f02767](https://github.com/iGom/wumgr/tree/2f02767cc1b7882cb2f913cc2a5ab5cfed733203), drzewo `cf95ea5832f023806b2f9fb4ff9723b2d21085f8`, assembly i plik w wersji `1.1.2`. Konfiguracja rozwiązania to `Any CPU`, projektu `AnyCPU` z `Prefer32Bit=false`, aplikacja `WinExe` dla .NET Framework 4.6.1. Test uruchamia klasyczny WinForms i zarejestrowany na badanej maszynie WUA. [Rozwiązanie](https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr.sln) · [Projekt](https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/wumgr.csproj)

## Wynik referencyjny

Oba buildy oraz próby uruchomieniowe zakończyły się powodzeniem 29 listopada 2026 na Windows Server 2022 Datacenter x64, build `20348.5870`, z podniesionym tokenem. Pomoc zakończyła się kodem `0`. Zbudowany Release zgłosił `Found 1 pending updates.` podczas skanu WUA 8.0 (10.0.20348.5866) przez usługę Windows Update (`9482f4b4-e343-43b6-b170-9a65bc822c77`). [Uruchomienie GitHub Actions](https://github.com/iGom/wumgr/actions/runs/46306668504) · [Wyniki JSON](results.json)

| Konfiguracja | Rozmiar EXE | SHA-256 EXE | Ostrzeżenia / błędy |
|---|---:|---|---:|
| Debug | 382 464 B | `6d925ed0537b2e2c50bdf0b54992ceba2f58b19046e879fb9728044b0aa7f01b` | 7 / 0 |
| Release | 371 200 B | `6688dcf89d9c11f6b1e115ce2a7e698e241db106ea7c501ce6b6bec697c8c586` | 7 / 0 |

Użyto pełnego MSBuild `17.14.60.43110`, pakietu reference assemblies v4.6.1 `1.0.3` i `TlbImp.exe 4.8.9037.0` z narzędzi NETFX 4.8.1. Projekt używa rejestracji WUA 2.0 i Task Scheduler 1.0 (nazwa opisowa drugiej biblioteki to `TaskScheduler 1.1 Type Library`). W tym buildzie MSBuild importował biblioteki z `SysWOW64`. Ostrzeżenia `MSB3305` obejmują marshaling `IRegisteredTask.GetRunTimes` oraz `get_ParentHwnd` instalatorów WUA. Skan potwierdza działanie ścieżki wyszukiwania. Metody wymienione w ostrzeżeniach wymagają osobnych prób, jeśli modernizowany kod ich użyje.

Trwała paczka w Git (`327824` B, SHA-256 `32c33562f55dea9e4bbea37ea97f8a90de7b552e4c6cea0e0f7e36054ce3718c`) zawiera oba EXE z konfiguracją, kompletne logi MSBuild, odczyty rejestracji bibliotek typów, wyniki i tekst z konsoli. Pełny artefakt CI zawiera też PDB i ma termin retencji do 2026-12-29. [Archiwum checkpointu](classic-baseline.zip) · [Artefakt Actions](https://github.com/iGom/wumgr/actions/runs/46306668504/artifacts/15327863579)

W pierwszym przebiegu oba EXE się zbudowały, a przekierowanie stdout dało puste logi pomocy i skanu. Próba referencyjna odczytuje bufor konsoli wskazanej przez klasyczny `WinConsole`. Kolejne poprawki dotyczyły zapisu wyników procesu testowego i liczenia SHA-256 w Windows PowerShell. Wszystkie pomiary odnoszą się do tego samego drzewa oryginału.

## Kompilacja i uruchomienie na Windows

Wymagane są Git, pełny `MSBuild.exe` z Visual Studio lub Build Tools, kompilator C#, narzędzia .NET Framework SDK z `TlbImp.exe`, Windows PowerShell 5.1 oraz zarejestrowane biblioteki typów Task Scheduler i WUA. Skrypt wyszukuje MSBuild za pomocą `vswhere`. W pierwszej kolejności używa lokalnych reference assemblies v4.6.1. Jeśli ich brakuje, pobiera paczkę Microsoft w wersji `1.0.3` z NuGet i przekazuje jej katalog do MSBuild przez `TargetFrameworkRootPath`. Na maszynie bez dostępu do NuGet można podać `-ReferenceRoot` wskazujący katalog zawierający `.NETFramework\v4.6.1\mscorlib.dll`. Parametr `-MSBuildPath` pozwala wybrać konkretny pełny MSBuild. [Reference assemblies dla .NET Framework](https://learn.microsoft.com/en-us/dotnet/framework/migration-guide/reference-assemblies) · [Pakiet net461](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies.net461/1.0.3)

W katalogu głównym klonu gałęzi `baseline/stage-02` wystarczy wykonać poniższe polecenie. Skrypt zakłada osobny worktree z dokładnym SHA oryginału. Domyślnie buduje Debug i Release, sprawdza pomoc oraz wykonuje próby na danych testowych i odczyty polityk.

```powershell
.\baseline\stage-02\Collect-Baseline.ps1
```

Na jednorazowej maszynie testowej, w podniesionej konsoli, poniższe polecenie wykonuje również skan przez `wumgr.exe -console -update`, próbę reguł w oryginalnym formularzu oraz zapis, usunięcie i przywrócenie `AutoDownload`. Runner CI używa tych samych opcji.

```powershell
$out = Join-Path $env:TEMP ('WuMgr-Stage02-' + [guid]::NewGuid())
.\baseline\stage-02\Collect-Baseline.ps1 -OutputDirectory $out -Scan -ExerciseStorePolicy
Get-Content (Join-Path $out 'results\baseline.json') -Raw
```

W `results` znajdują się katalogi wyjściowe obu konfiguracji, ich diagnostyczne logi MSBuild, rejestracje bibliotek typów w obu widokach rejestru, dane o środowisku i wyniki prób. `help.log` i `scan.log` zawierają tekst odczytany z bufora konsoli podłączonej do badanego EXE. `legacy-data.json` zapisuje odrębne próby kodu z tego samego assembly w Windows PowerShell 5.1. [Skrypt](Collect-Baseline.ps1) · [Próba EXE](Observe-WuMgr.ps1) · [Próby danych i ustawień](Test-LegacyData.ps1)

## Zakres prób B0–B6

| Próba | Wykonanie | Granica pomiaru |
|---|---|---|
| B0 · kompilacja | Dwa osobne wywołania pełnego MSBuild dla `wumgr.sln` w czystym worktree. Odczyt typu i wersji bibliotek COM z rejestru, zapis logów i hashy wyjściowych EXE. | SHA-256 identyfikuje konkretny plik. Kolejne kompilacje tej samej rewizji dały inne hashe. |
| B1 · start i konfiguracja | Pomoc z osobnego procesu Release, odczyt bufora konsoli i kodu wyjścia. W oryginalnym czytniku tłumaczeń sprawdzono napis z sekcji `pl` oraz wbudowany angielski tekst dla brakującego klucza. | Osobne konto standardowe, odmowa UAC i druga instancja wymagają próby interaktywnej. |
| B2 · źródło i listy | Oryginalny EXE przeszedł od uruchomienia do wyniku skanu Windows Update. Osobno konstruktor `WuAgent` wczytał cztery listy z testowego `Updates\updates.ini`, w tym `KBUnknown`, rozmiar i dwa adresy pobierania. | Liczba oczekujących pochodzi z komunikatu programu. Rekordy testowe są syntetyczne. MU, WSUS i plik CAB mają własne procedury. |
| B3 · pobranie bez instalacji | `WuAgent.DownloadUpdatesManually` z `Install=false` wysłał żądanie HTTP GET do serwera na loopbacku. Porównano wszystkie 37 bajtów zapisanego pliku i jego SHA-256. | Przypadek dotyczy ręcznego transportu HTTP. Instalacja, WUSA, przerwanie i transfer payloadu przez downloader WUA wymagają osobnych prób. |
| B4 · reguły i filtr | Oryginalny formularz WinForms wyświetlił rekordy z cache. Sprawdzono zaznaczenie, kolor, `Remove`, pierwszeństwo `BlackList` przed `Select` i pustą listę po filtrze. | Faktyczna zmiana `IUpdate.IsHidden` wymaga odpowiedniej oferty i odczytu po ponownym skanie. |
| B5 · polityki | Porównano odczyt polityk Store i sterowników z rejestrem. Na jednorazowym runnerze wywołano oryginalny zapis `AutoDownload=2`, usunięcie wartości i przywrócenie początkowego stanu. | Pomiar dotyczy konfiguracji. Zachowanie automatycznych aktualizacji aplikacji, CSP oraz pozostałe operacje AU i usług mają osobne próby. |
| B6 · dodatki | Oryginalne metody `ExecOnStart` i `ExecOnClose` odczytały tymczasowy `Tools.ini` i wykonały dwa nieszkodliwe polecenia. Oddzielny znacznik potwierdził każdy hook. | Start przy logowaniu, harmonogram bezczynności, powiadomienia i narzędzie Defender Update wymagają sesji interaktywnej. |

Źródło danych wejściowych i kod pomiarowy są częścią tego checkpointu. [Cache testowy](fixtures/updates.ini) · [Wyniki poszczególnych prób](results.json)

## Paczka upstream i własny build

Archiwum `WuMgr_v1.1b.zip` z [wydania upstream v1.1](https://github.com/DavidXanatos/wumgr/releases/tag/v1.1) ma 125 800 B, sześć plików i poprawne CRC wszystkich wpisów. Zawiera `wumgr.exe`, `Translation.ini` i cztery pliki dodatku `Tools/Defender Update` (INI, XML zadania i dwa CMD). Sprawdzono ich zawartość archiwalną. Samodzielny załącznik `Translation.ini` jest inną wersją niż kopia w ZIP-ie. Ma 76 396 B i dziesięć sekcji językowych, w tym `zh-cmn-Hans-CN`. W ZIP-ie plik ma 71 562 B i dziewięć sekcji. Obie wersje mają sekcję `pl`. Czysta kompilacja pobiera wejścia z drzewa Git. Pierwsze uruchomienie klasycznego WuMgr może samo wygenerować angielski `Translation.ini`. [Rozmiary i SHA-256 wszystkich plików](upstream-release.json)

## Pozostałe próby interaktywne na Windows

Uruchomić kopię katalogu `Release` w testowej VM z migawką. Do prób wykorzystujących zewnętrzne narzędzia lub tłumaczenia dołączyć wybrane pliki z udokumentowanej paczki. Dla każdej próby zanotować SHA-256 EXE, edycję i build Windows, typ konta, uprawnienia i stan początkowy. Do każdej zmiany dołączyć odczyt jej skutku i stanu po cofnięciu. Szczegółowe kroki oraz oczekiwane obserwacje opisano w [procedurach B1–B6](../../COMPATIBILITY.md#b1b6--zachowanie-oryginału).

| Próba | Przypadki do sprawdzenia w VM |
|---|---|
| B1 · start, F12–F15 | Uruchomić bez argumentów, następnie z `-tray`. Sprawdzić powrót z zasobnika, drugą instancję oraz anulowanie UAC na zwykłym koncie. Zapisać rzeczywisty katalog ustawień i stan po zamknięciu okna. |
| B2 · źródła, F01–F04, F09 | Porównać podstawowy skan z MU, skonfigurowanym WSUS i znanym `wsusscn2.cab`. Zanotować usługę, GUID, kryteria, datę i hash CAB. Przejść przez History, Installed i Hidden, filtr, sortowanie i zaznaczenie kilku pozycji. |
| B3 · operacje, F05–F07 | Na VM z dostępną aktualizacją pobrać sam payload, odczytać status, a dopiero potem zainstalować wybraną pozycję. Dla usuwalnego KB sprawdzić WUSA. Zapisać wynik każdej pozycji, restart i zachowanie po przerwaniu. |
| B4 · ukrywanie, F08–F09 | Wybrać opcjonalną ofertę, zapisać ID i rewizję. Ukryć ją, odświeżyć listę, przywrócić i powtórzyć odczyt. Dla znanego KB sprawdzić w osobnym `Updates.ini` reguły `BlackList`, `Select`, `Remove` i `Color` oraz zachowanie zaznaczenia po filtrze. |
| B5 · polityki i usługi, F10–F11 | W migawce VM sprawdzić pozostałe ustawienia AU i sterowników, WSUS, widoczność strony oraz sterowanie usługami. Zanotować typ i wartość klucza, stan usługi i wynik odtworzenia. |
| B6 · tło i dodatki, F12–F15 | Sprawdzić start przy logowaniu, bezczynność, przypomnienie oraz zadanie w Harmonogramie na wskazanym koncie. Z menu wywołać narzędzie zapisujące znacznik w katalogu testowym. Zachować wyzwalacz, konto i obserwowany rezultat. |
