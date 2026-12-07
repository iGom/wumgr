# WuMgr · architektura docelowa

## Plany operacji i dowody odbioru

Obie powierzchnie korzystają z tego samego żądania `apps download --install-root`. WUA rozwiązuje korzeń z dokładnego snapshotu bieżącego konta i zakresu. Zwykłe pobieranie i eksport wskazują liść Content. Instalacja wymaga osobnego polecenia oraz aktualnego odczytu natywnego cache. Lista aplikacji pokazuje osobno stosowalność WUA, pewność mapowania FE3 i zarejestrowane tożsamości. Przy wielu możliwych celach pozostaje dostęp do szczegółów grafu.

TUI przekazuje akcję kontekstową tylko dla klikniętej tożsamości. F6 nadal obsługuje wielokrotne zaznaczenie. W przypadku software KB prowadzi do odczytu pasujących tożsamości CBS. Plan usunięcia otrzymuje osobno wybraną dokładną nazwę. Walidator wiąże receipt z kontekstem sprzed restartu, źródłem i SHA-256 pliku. Zapisuje czas następnego rozruchu i stan niezależnego DISM. [Procedura właściciela](build/stage-10/RETEST.md)

## Kwalifikacja CBS po retestach z 7 grudnia

Natywne DISM dostarcza tożsamość, stan, typ wydania, produkt, klienta instalującego, stosowalność, wskazówkę restartu, opis, adres pomocy i właściwości niestandardowe. Klient odczytuje MUM albo sprawdza obecność kontenera o dokładnej nazwie w servicing/MumX. Przy MumX/ESD rozważa tylko nadrzędny RollupFix z identyfikatorem Microsoft, zgodnymi danymi PSFX, KB, klientem UpdateAgentLCU oraz widoczną zainstalowaną rejestracją tej samej tożsamości. Zgłoszone ograniczenia permanent, hidden, baseline/checkpoint, SSU i pending blokują operację. Wewnętrzna wersja i niezadeklarowana trwałość kontenera pozostają nieustalone. CBS podejmuje ostateczną decyzję podczas jednego jawnego Remove. Dane są ponownie odczytywane pod blokadą przed wywołaniem. [DismPackageInfo](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism/dismpackageinfo-structure) · [DismRemovePackage](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism/dismremovepackage-function)

Do porównania nazw i rozmieszczenia kontenerów wykorzystano W10UI z commitu ea7f328d1a6b1ab552ad85d23593e44d89d3fac6, blob 4b78a1b3ebbac04645b87225850868d099b2b8ec. W tym checkout brak ogólnej licencji na kopiowanie W10UI. Implementacja WuMgr odczytuje stan samodzielnie za pomocą API Windows. [W10UI](https://github.com/abbodi1406/BatUtil/blob/ea7f328d1a6b1ab552ad85d23593e44d89d3fac6/W10UI/W10UI.cmd)

## Stage 10 · decyzje właściciela z 6 grudnia

Core obsługuje usuwanie aktualizacji systemowych przez DismApi.dll w obrazie online. Tożsamość CBS, nadrzędny manifest MUM, bieżący stan i typ pakietu służą do planu. Stos serwisowania podejmuje ostateczną decyzję. WUA pozostaje źródłem stosowalności, historii oraz pobierania i instalowania. Historyczna flaga IsUninstallable jest metadanym WUA. Powiązanie przez sam numer KB wymaga jawnego wyboru dokładnego pakietu.

W apps updates PackageManager dostarcza lokalne rejestracje. WUA wskazuje stosowalność w kontekście i graf rewizji. Publiczny DisplayCatalog wiąże produkt z PFN i kategorią, a FE3 GetCookie/SyncUpdates z dokładną rewizją pliku. Usługi katalogowe mają kontrakt eksperymentalny. W skanie nie pobiera się plików ani signed URLs. Osobny transfer CDN wymagałby dokładnego mapowania, kontroli transportu i pełnej weryfikacji artefaktu. W tej wersji dostępne są jawne operacje WUA i CopyFromCache. Referencyjny Sluice (MIT) analizowano dla protokołu. Klient jest częścią WuMgr.Core. [Sluice, analizowana rewizja](https://github.com/MCMR-JIM/Sluice/tree/f1705f1eae3c2a61c5402cd008f743b5b51d53f2) · [DismRemovePackage](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism/dismremovepackage-function?view=windows-11)

Monitor WUA używa dwóch niezależnych terminów i mierzy postęp w bajtach. Jego GUID jest identyfikatorem korelacji WuMgr. Kod HRESULT, lokalny timeout i sposób zakończenia zadania mają odrębne pola. TUI korzysta z protokołu ANSI w Windows Terminal z pseudokonsolą oraz z wejścia Win32 w klasycznym hoście. Plan i zabezpieczenia operacji są wspólne z CLI.

## Obowiązujące formaty workspace · Stage 10 r3

Program bez jawnego workspace używa `%LOCALAPPDATA%\WuMgr`. Opcja `--workspace` i zmienna `WUMGR_WORKSPACE` wskazują inny katalog. Właściciel zatwierdził wycofanie importerów INI, wspólnej migracji cache i dawnych aliasów CLI. Pomiar starego mechanizmu w r7 pozostaje dowodem historycznym. Aktualny cache WUA to `Updates/Accounts/<SID>/inventory.v1.json`.

Pliki konfiguracji używają UTF-8 i obiektu z `schemaVersion: 1` oraz `entries`. Polecenie `settings set NAZWA WARTOŚĆ --yes` atomowo aktualizuje settings.v1.json. Translacje, reguły KB i Tools mają odrębne schematy.

| Plik | Przykład wartości entries |
|---|---|
| settings.v1.json | `{"language":"pl","group":"1","hooks":"0"}` |
| translations.v1.json | `{"pl":{"section.updates":"Aktualizacje Windows","section.history":"Historia"}}` |
| kb-rules.v1.json | `{"KB2267602":{"select":true,"color":"Cyan"},"KB0000002":{"blackList":true,"remove":false}}` |
| tools.v1.json | `[{"id":"local","name":"Katalog narzędzia","command":"%ComSpec% /d /c cd","directory":"Tools","silent":true}]` |

Identyfikatory `hook/OnStart` i `hook/OnClose` w tools.v1.json wskazują hooki cyklu TUI. Ścieżki względne directory liczone są od workspace. Konfiguracja narzędzi właściciela działa na jego niepodniesionym koncie. Reguła blackList ma pierwszeństwo przed select, a remove dotyczy ofert zainstalowanych.

**Decyzje projektowe Stage 01.** Użytkownik uruchamia jeden program `wumgr.exe`. Bez argumentów otwiera się TUI. Argumenty wybierają CLI, również dla `--help` i poleceń automatyzacji. Wspólny backend tworzy ten sam plan operacji, dobiera kontekst Windows i zwraca ten sam wynik dla obu interfejsów. Implementacja obejmuje terminale Stage 05 i mechanizmy odczytu aplikacji Stage 06. Rozszerzenia kontekstu, transfery i CSP opisano zgodnie z etapami 07–09.

## Projekty i granice zależności

| Projekt | Odpowiedzialność | Zależności |
|---|---|---|
| `WuMgr.Cli` | Konsolowy EXE, punkt wejścia, złożenie usług, parser, formatowanie danych dla ludzi i maszyn. Dla `args.Length == 0` otwiera TUI w tym samym procesie. Pomoc działa bez inicjalizacji WUA. | `WuMgr.Core`, `WuMgr.Tui` jako biblioteka i Spectre.Console dla tekstu w terminalu. JSON przez `System.Text.Json`. |
| `WuMgr.Tui` | Sesja Terminal.Gui, stan zaznaczeń, tabele, szczegóły, formularze i prezentacja zdarzeń operacji. | `WuMgr.Core` i Terminal.Gui. Widok wywołuje usługi jako metody .NET. |
| `WuMgr.Core` | Kontrakty, przypadki użycia, modele, WUA/DCAT, AppX, polityki, archiwum, konfiguracja, diagnostyka oraz kontrola uprawnień. | BCL i interfejsy Windows. Biblioteki renderujące oraz Dispatcher pozostają w warstwie prezentacji lub w historycznej wersji referencyjnej. |
| `WuMgr.Tests` | Wykonywalna diagnostyka Windows dla właściciela. Odbiór procesów CLI/TUI używa opublikowanego produktu i skryptu Stage 05. | Projekty produkcyjne stosownie do rodzaju testu. Projekt diagnostyczny jest budowany oddzielnie od pakietu CLI/TUI. |
| `WuMgr.UnitTests` | Jednostkowe testy modeli, cache, planowania i transferów z kontrolowanymi danymi. | Core. Dozwolony, jawnie wskazany zestaw automatyczny. |

## Implementacja Stage 06

CLI i TUI przekazują żądania sekcji Applications do tej samej instancji `ManagementSession`. `ApplicationReader` uruchamia natywne odczyty poza wątkiem UI. Dla katalogu ustawia źródło DCAT przez `ssOthers`, zakres przez `IUpdateSearcher3.SearchScope` i inicjuje anulowalny `BeginSearch`. Weryfikuje obecność zarejestrowanej usługi. Dla lokalnych rejestracji wywołuje `PackageManager.FindPackagesForUserWithPackageTypes` z pustym SID oznaczającym konto procesu, następnie pobiera tożsamości i zależności. Odczyt obejmuje main, framework, resource, bundle i optional. Projekcję WinRT dostarcza zestaw Windows SDK przypięty w Stage 03. [Kod dostawców](WuMgr.Core/Applications/NativeCatalog.cs)

WUA może zwrócić dodatkowe oferty także przy wskazaniu kategorii lub dokładnego UpdateID i rewizji. WuMgr zapisuje pełną odpowiedź w `Applications/<SID>/dcat.v1.json` i buduje z niej widok. Lista wyszukiwania zawiera bezpośrednie dopasowania. Graf dodaje potomków i krawędzie między zachowanymi węzłami. Dla PFN lub produktu zachowuje także ścieżkę przez nierozpoznany kontener. Współdzielony framework zachowuje wszystkie relacje w surowej migawce. Przejście od Gaming Services do tego frameworka w widoku docelowym nie włącza korzeni niezależnych produktów. Dla dokładnej rewizji węzłem wejściowym jest samo dopasowanie. `apps graph --raw` oraz druga pozycja przeglądarki grafu w F6 pokazują wszystkie oryginalne korzenie, węzły i krawędzie. [Selekcja](WuMgr.Core/Applications/CatalogSelection.cs)

Etykieta WUA w postaci `ProductID-PackageName` dostarcza identyfikator produktu i nazwę. Kategoria typu Application może potwierdzić tę parę. Sprzeczne identyfikatory pozostają nierozstrzygnięte. Core koreluje nazwy z rzeczywistymi rejestracjami i deklaracjami zależności bieżącego użytkownika. Przy kilku wydawcach wymaga dodatkowej przesłanki, takiej jak jednoznaczna rodzina zależności rodzica. Każda krawędź potwierdzona przez PackageManager udostępnia pełną nazwę zarejestrowanego rodzica i tożsamość zależności. Architektura i wersja powiązanej rejestracji pozostają danymi lokalnymi. Pole tożsamości konkretnej oferty wymaga pełnej nazwy w WUA. Wersję oferowaną może również potwierdzić dokładne ID i rewizja R1. [Korelacja](WuMgr.Core/Applications/DcatIdentity.cs)

Typ zainstalowanego pakietu, rola węzła i rodzaj relacji są niezależnymi polami. Role Install, Bundle i Content mają jawne uzasadnienie. W ogólnym przypadku uwzględnia ono tożsamość produktu lub rodziny, topologię, rodzaj wdrożenia i metadane pobierania. Pusty liść bez dalszego dowodu zachowuje Unknown. Migawki inwentarza i grafu mają oddzielne znaczniki czasu i atomowy zapis z kontrolą generacji. Wybór innego selektora w zapisanym grafie zachowuje treść pierwotnego zapytania WUA. Podpisane parametry URL są pomijane. [Projekcja](WuMgr.Core/Applications/ApplicationView.cs) · [Przechwycone dane](WuMgr.UnitTests/fixtures/stage06-owner/README.md) · [Polecenia](build/stage-06/CLI.md)

## Implementacja Stage 05

`WuMgr.Cli` produkuje konsolowy `wumgr.exe` z manifestem `asInvoker` i używa Spectre.Console 0.57.2. `WuMgr.Tui` jest biblioteką z Terminal.Gui 2.6.0. Oba interfejsy wywołują `ManagementSession` w Core, przekazując typowane żądania, pełne ID, decyzję o licencji, postęp oraz token anulowania. Plan korzysta z tej samej walidacji co wykonanie. Publikacja self-contained obejmuje biblioteki obu interfejsów w jednym katalogu.

Tabela TUI używa modelu `ViewRow`; zmiana kolejności i filtra zachowuje wybór według pełnego ID. Odrębne ID historii zachowują także wielokrotne zdarzenia. Odczyt zapisanych danych i operacja na żywej rewizji mają osobne ścieżki. Program zachowuje zgodność odczytu cache Stage 04; pole wersji sterownika może być nieznane. Dla ofert kierowanych do kilku urządzeń bieżąca wersja wymaga zgodnych odczytów. Nazwa źródła bądź URL nie stanowią identyfikatora do wykonania operacji.

Zwykły token zachowuje kontekst wejściowy. Osobne polecenie elewacji otwiera nową sesję; mutacje weryfikują SID i zakres przed przekazaniem wyboru do WUA. CLI przekazuje tryb nieinteraktywny również przy JSON lub przekierowaniu. WUA otrzymuje ForceQuiet i wyłączenie pytań o źródło, WUSA dostaje /quiet. Podprocesy instalacyjne mają osobne strumienie. Harmonogram zapisuje zadanie za pomocą natywnego Task Scheduler dla zalogowanego konta i zwykłego tokenu. Wynik skanu jest dostępny z obu interfejsów po zamknięciu terminala. Pliki Tools i opcjonalne hooki pracują na zwykłym tokenie. Szczegółowe porównanie kontekstów przypisano do Stage 07.

WinForms zachowano jako historyczne źródło porównawcze. Produkcyjny graf projektu tworzą wyłącznie CLI, TUI i Core. [Polecenia i skróty](build/stage-05/CLI.md) · [Zgrupowane próby nowego produktu](build/stage-05/MANUAL.md)

## Implementacja przejściowa Stage 04

`WuMgr.Core` jest samodzielną biblioteką SDK-style. Formularz wywołuje ją przez adapter `WuAgent`, a diagnostyka właściciela przez publiczne `UpdateManager`. Core zawiera referencję osadzaną WUA, BCL i zależność od `System.ServiceProcess.ServiceController`. WPF, WinForms, Harmonogram zadań i biblioteki terminalowe pozostają poza zależnościami Core. Program przejściowy zachowuje formularz do porównania F01–F15. [Backend](WuMgr.Core/UpdateManager.cs) · [Adapter formularza](wumgr/WuAgent.cs)

| Kontrakt | Zachowanie obecnej implementacji |
|---|---|
| Sesja i odczyt | `InitializeAsync`, `Sources`, `RefreshHistoryAsync`, `SearchAsync`, `Snapshot` i `CloseSessionAsync`. Usługi wybierane po GUID lub nazwie. Domyślny WUA, WU, zarządzany serwer, konkretna usługa i katalog CAB korzystają ze swoich selektorów. Online, lokalne metadane WUA i skan z CAB to odrębne warianty. |
| Tożsamość | Klucz oferty obejmuje źródło, GUID, rewizję, SID czytającego i użyty zakres. Obecny zakres to `Default`. Każdy wiersz historii może zachować źródło, identyfikator, rewizję, akcję i klienta. SID inicjatora historycznej instalacji pozostaje nieustalony. |
| Operacje | `ExecuteAsync` przyjmuje jawny rodzaj, wybór rewizji, postęp, token anulowania i decyzję o EULA. Rezultat odróżnia powodzenie, błąd, częściowy wynik, pominięcie, zajętość i anulowanie. Osobne partie dla instalacji ekskluzywnych, wyniki WUA według indeksu faktycznie wysłanej kolekcji. Klient formularza zachowuje historyczną akceptację EULA przy zleconym pobraniu lub instalacji. |
| Współbieżność i trwałość | Jedna aktywna operacja WUA na sesję, blokada międzyprocesowa dla mutacji aktualizacji. Operacje WUA i kończenie callbacków używają MTA. Zapis cache korzysta z pliku tymczasowego, atomowej podmiany i wersji SHA-256. Ustawienia, reguły i tłumaczenia zachowują format INI. |
| Stan po zmianie | Potwierdzony wynik WUA jest stosowany wyłącznie do odpowiadającej mu rewizji. Po zewnętrznym instalatorze lub instalacji wymagającej restartu kolejna zmiana wymaga odświeżenia skanu. Ręczne pakiety są przypisane do pełnej rewizji i zakończonych transferów sesji. |

Rejestracje CAB Stage 04 są oznaczane procesem i czasem jego rozpoczęcia. Przy następnym skanie CAB backend może usunąć własne osierocone wpisy. Dla historycznego, wspólnego wpisu „Offline Sync Service” bez danych właściciela zachowuje istniejącą rejestrację.

Polityki i usługi legacy zostały wydzielone do Core. Pełny dziennik odtwarzania polityk i CSP pozostają w Stage 09. Graficzne hooki, zasobnik i zadania rozruchowe mają przypadki porównawcze w pakiecie właściciela. Graf DCAT, AppX i eksport oryginalnych pakietów są przedmiotem Stage 06–08. [Procedura i przypisanie F01–F15](build/stage-04/MANUAL.md)

## Platforma docelowa

WuMgr przyjmuje **.NET 11 STS, C# 15 i wyłącznie `win-x64`**. Do kompilacji projekt użyje Windows SDK `10.0.28000.0`. Minimalny system do uruchomienia to **Windows 11 24H2, w tym LTSC 2024, na sprzęcie x64** (build `26100`). Główne środowisko uruchomieniowe to zmodyfikowany Windows 11 IoT Enterprise LTSC 2024 x64 z eKB 26H2, build `26300.10075`, systemowy wolumin `C:` na ReFS, bez `Microsoft.WindowsStore` i `Microsoft.StorePurchaseApp`. Windows 10, Windows 11 sprzed 24H2, x86 i ARM64 są poza zakresem, łącznie z warstwami zgodności dla tych platform. [TFM i minimalna wersja systemu][tfm] · [Cykl wsparcia .NET][dotnet] · [Język C#][csharp]

Microsoft opisuje 24H2, 25H2 i 26H2 jako wydania na wspólnej gałęzi serwisowej oraz dystrybucję 26H2 przez eKB. Na tej podstawie właściciel przyjął pomiar głównego klienta do odbioru Stage 03. Każdy kolejny wynik wskazuje rzeczywisty build i testowaną funkcję. [Windows Insider Blog, 27 sierpnia 2026](https://blogs.windows.com/windows-insider/2026/08/27/releasing-windows-11-version-26h2-to-the-release-preview-channel/)

### Konfiguracja Stage 03

Właściwy projekt WuMgr i projekt diagnostyczny dziedziczą te ustawienia z [Directory.Build.props](Directory.Build.props). Przypięcie SDK definiuje [global.json](global.json).

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net11.0-windows10.0.28000.0</TargetFramework>
    <SupportedOSPlatformVersion>10.0.26100.0</SupportedOSPlatformVersion>
    <WindowsSdkPackageVersion>10.0.28000.87</WindowsSdkPackageVersion>
    <UseWindowsSDKPreview>true</UseWindowsSDKPreview>
    <LangVersion>15.0</LangVersion>
    <PlatformTarget>x64</PlatformTarget>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <Platforms>x64</Platforms>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnableNETAnalyzers>true</EnableNETAnalyzers>
    <AnalysisLevel>latest</AnalysisLevel>
  </PropertyGroup>
</Project>
```

W katalogu głównym rozwiązania `global.json` wybiera stabilny .NET SDK z pasma `11.0.1xx`. `latestPatch` dopuszcza nowszą poprawkę w tym paśmie. `UseWindowsSDKPreview` dotyczy wyboru Windows SDK. [Reguły wyboru .NET SDK][global-json]

```json
{
  "sdk": {
    "version": "11.0.100",
    "rollForward": "latestPatch",
    "allowPrerelease": false
  }
}
```

**Wynik właściciela projektu.** Przy domyślnych ustawieniach minimalny projekt z tym TFM zgłaszał `NETSDK1140` na .NET SDK `11.0.100`. Po łącznym ustawieniu `WindowsSdkPackageVersion=10.0.28000.87` i `UseWindowsSDKPreview=true` kompilacja zakończyła się bez błędów. Wynik pełnego builda i odbiór Stage 03 na kliencie 26300.10075 rejestruje [RESUME.md](RESUME.md).

`SupportedOSPlatformVersion` wyznacza dla analizatora dolną granicę `10.0.26100.0`. W Stage 03 reguła `dotnet_diagnostic.CA1416.severity = error` w sekcji `[*.cs]` pliku `.editorconfig` ma zatrzymywać build przy użyciu adnotowanego API poza zadeklarowanym zakresem. Wywołanie opcjonalnego API wprowadzonego później wymaga sprawdzenia odpowiedniej wersji Windows w miejscu użycia. Dostępność COM i WinRT sprawdza się również w działającym procesie x64. [Reguła CA1416][ca1416] · [Pomiar i odbiór Stage 03](COMPATIBILITY.md#weryfikacja-stage-03)

Terminal.Gui obsługuje TUI, a Spectre.Console formatuje tekst CLI. W audycie odnotowano Terminal.Gui 2.6.0 i Spectre.Console 0.57.2. Wersje przechodnie zapisano w [pliku blokady diagnostyki](WuMgr.Tests/packages.lock.json). Kompilację obu bibliotek na .NET 11 i pomiar ich działania na Windows odnotowuje się oddzielnie. [Terminal.Gui][tui] · [Spectre.Console][spectre]

## Kontrakty w Core

| Pojęcie | Dane i zasady |
|---|---|
| Żądanie wyszukiwania | Dostawca i `ServiceID`, tryb online / lokalne metadane / plik CAB, zakres, filtry dostępności, ukrycia i zastąpienia oraz kryteria GUID. Każda odpowiedź zawiera faktycznie zastosowane parametry, czas i ewentualne ograniczenie. |
| Tożsamość oferty | Co najmniej `(ServiceID, UpdateID, RevisionNumber)`. Wynik wyszukiwania ma dodatkowo zakres, podmiot i znacznik czasu. Ten sam węzeł może mieć kilku rodziców. KB i tytuł to dane opisowe. Numeryczna rewizja serwera, WUA `RevisionNumber` i wersja aplikacji mają oddzielne pola. |
| Tożsamość pakietu | PFN, `PackageFullName`, wersja, architektura, wydawca, zasób/rodzaj i opcjonalne Product ID oraz AppCategoryID z opisem pochodzenia. Dla jednego PFN mogą istnieć różne pełne nazwy i stany na różnych kontach. Brak dopasowania pozostaje jawny. |
| Sterownik | Typ WUA `Driver`, producent, model, klasa, Hardware ID i `DriverVerDate` z dostępnych interfejsów sterownika. Wersję bieżącą i urządzenie ustala adapter PnP/SetupAPI. Pokazuje wersję oferty tylko z wiarygodnych metadanych. Wspólna nazwa i sama data nie wystarczają do dopasowania. [Metadane sterownika][driver] |
| Stan | Osobno oferta, instalacja WUA, stan pobrania, ukrycie, rejestracja dla SID, staging, provisioning, polityka, wynik ostatniej operacji. Pola opcjonalne rozróżniają brak danych, brak uprawnień i brak zastosowania. Zwykła aktualizacja systemowa może w ogóle nie mieć porównywalnej wersji pakietu. |
| Możliwości operacji | Dla wybranej pozycji i kontekstu backend zwraca dostępność, wymagane uprawnienia, przyczynę odmowy, potrzebę interakcji/EULA i przewidywane zmiany. Dwa interfejsy wyświetlają ten sam rezultat. |
| Wykonanie | `PlanAsync` przygotowuje identyfikatory i skutki. `ExecuteAsync` przyjmuje zatwierdzony plan, cancellation token i odbiorcę postępu. Wynik partii zawiera stan globalny oraz wynik każdej pozycji, fazę, oryginalny HRESULT/exit code, restart, stan po operacji i ActivityId, gdy dostępny. |

### WUA, COM i operacje równoległe

1. Adapter WUA tworzy lokalną sesję z `ClientApplicationID`, osobne searchery dla źródeł i zakresów, żywe obiekty tylko na czas operacji. Na granicy Core przekazuje rekordy i stabilne identyfikatory. Przed zapisem odszukuje tę samą rewizję, źródło oraz kontekst i ponownie sprawdza kwalifikację.
2. Właściciel potwierdził interop .NET 11 na głównym Windows x64 build 26300.10075 dla używanych interfejsów Windows SDK. Próba objęła aktywację WUA i Task Scheduler, `QueryInterface` (w tym `IUpdateSearcher3`), kolekcje, przekazywanie VARIANT i callbacki. Wybrano kontrolowany import x64 przez TlbImp. Czysty checkout używa wersjonowanych referencji No-PIA z typami osadzanymi przez kompilator. [Pochodzenie i SHA-256](interop/provenance.json) · [Generator](build/interop/Import-TypeLibraries.ps1). Natywne DLL ładuje Windows w czasie pracy. [ResolveComReference][msbuild]
3. Życiem RCW, zadaniami `Begin…/End…` oraz callbackami zarządza wykonawca COM z jawnym modelem apartment. Zweryfikować na Windows dostarczanie callbacków, zamykanie sesji i ewentualną potrzebę pompowania komunikatów. Callback przekazuje krótki, typowany komunikat, a zakończenie i sprzątanie odbywa się poza nim. Frontend tylko subskrybuje postęp. [Wskazówki asynchronicznego WUA][async]
4. Koordynator rozdziela tożsamość operacji od żądania anulowania. `RequestAbort` jest prośbą. Odpowiadające `End…` wykonuje się raz, a ostateczny stan pochodzi z API. Zewnętrzny instalator może dokończyć bieżący pakiet. Każdy `GetUpdateResult(i)` koreluje się z rzeczywistym indeksem przekazanej kolekcji.
5. Odczyty CLI mogą działać obok TUI. Kolidujące mutacje na tym samym zasobie zwracają `Busy`. Blokada i dziennik uwzględniają zasięg użytkownika lub maszyny. Po awarii następne uruchomienie uzgadnia stan z WUA, historią lub AppX. Ponowienie skutkujące instalacją wymaga sprawdzenia bieżącego stanu. Ekskluzywne aktualizacje otrzymują oddzielną partię.

### DCAT i inwentarz AppX

| Krok | Decyzja |
|---|---|
| Wybór usługi | Dla wskazanego DCAT użyć `ssOthers=3` oraz `855E8A7C-ECB4-4CA3-B045-1DFA50104289`. Odczytać dostępność usługi. Rejestracja usługi i jej dołączenie do Automatic Updates to osobne zmiany stanu. Dla WU, zarządzanego WSUS i CAB zachować właściwe selektory. [ServiceID][service] |
| Zakres | Domyślny skan aplikacji działa jako osoba obsługująca program, `CurrentUserOnly=2`. Skan machine-only ma odrębną sesję/żądanie. Publiczna enumeracja opisuje 3, 4 i 5 jako niewspierane. Widok łączny można zbudować z dwóch oznaczonych wyników. Zbiorczy skan wykonany wewnętrznie przez orkiestrator SYSTEM w raporcie ma inne gwarancje niż publiczne API. [SearchScope][scope] |
| Kryteria | Szukać po `CategoryIDs contains '<GUID>'` lub `UpdateID='<GUID>' and RevisionNumber=n`. AppCategoryIDs w śladzie orkiestratora są źródłem informacji o kategoriach aplikacji. Dla znanego AppCategoryID raport potwierdza użycie `CategoryIDs contains` w COM. Product ID przechowywać z jawnym powiązaniem, np. z udokumentowanego katalogu projektu. Przy braku znanego powiązania z kategorią Core wykonuje szersze wyszukanie i porównuje 12-znakowy Product ID z etykietami WUA. [Kryteria WUA][criteria] |
| Graf | Przejść rekurencyjnie po `BundledUpdates` także wtedy, gdy rodzic sam ma `DownloadContents`. Zachować krawędzie, deduplikować rozwinięcie po tożsamości, chronić przed cyklem. Rozróżnić rolę Install/Bundle/Content, framework, zależność i rolę nieznaną. Głębokość i tytuł same nie rozstrzygają roli. [BundledUpdates][bundles] |
| Inwentarz lokalny | `Windows.Management.Deployment.PackageManager` pobiera pakiety użytkownika (`FindPackagesForUser`), informacje o użytkownikach pakietu i stan instalacji. `FindProvisionedPackages` lub udokumentowany interfejs DISM odczytuje provisioning obrazu. Zachować osobno main, bundle, framework, resource i zależności. Łączenie z ofertą wymaga sprawdzenia tożsamości i architektury. [Pakiety użytkownika][user-pkgs] · [Stan instalacji][pkg-state] · [Provisioning][provision] |

Proces frontendu pozostaje `asInvoker`. Dla operacji maszynowej wymagającej administratora Core może uruchomić krótko żyjący proces pomocniczy z zamkniętym zestawem poleceń. Przekazuje typ operacji, identyfikatory i oczekiwany kontekst, weryfikuje tożsamość obu stron i zwraca wynik przez kanał ograniczony do tej sesji. Polecenia użytkownika, hooki i ścieżki z niesprawdzonego cache pozostają poza uprawnieniami pomocnika. Skan per-user oraz rejestracja pakietu odbywają się w procesie właściwego użytkownika. Przy innych poświadczeniach UAC zgłasza się różnicę SID. Dla SYSTEM `CurrentUserOnly` opisuje SYSTEM. Dostęp do innego konta przez inwentarz AppX albo proces w jego istniejącej sesji ma własny opis możliwości. [SearchScope][scope] · [Ograniczenia Secondary Logon][runas]

### Pobieranie, odnowienie URL i lokalne archiwum

1. Plan identyfikuje liść z właściwą tożsamością, rewizją, typem i zależnościami. Dla offline DCAT `Online=false` dotyczy wyszukiwania w lokalnym magazynie WUA. W trybie zakazującym sieci transfer i odnowienie URL są wyłączone.
2. Zwykły download i ponowne pobranie są oddzielnymi operacjami. Dla żądanej, już zainstalowanej pozycji użyć `IUpdateDownloader.IsForced=true`, sprawdzić wynik całej operacji i `GetUpdateResult(i)`. Po powodzeniu odczytać ponownie ten sam węzeł i `DownloadContents`. Na opisanej maszynie dopiero pobranie odnowiło podpis URL. Mechanizm może pobrać cały plik. [IsForced][forced] · [Pomiar](COMPATIBILITY.md)
3. `CopyFromCache(katalogTymczasowy, false)` na wybranym obiekcie zawartości zachowuje wyeksportowane bajty. Ustalić faktyczną nazwę zwróconego pliku. Rozpoznać APPX/MSIX i bundle po strukturze/manifestach. Osobno sklasyfikować zewnętrzny `AppxWUBlockTable`, wewnętrzny `AppxBlockMap.xml`, pieceshash, delta i nieznaną zawartość. Pozycja na liście URL, rozszerzenie ani obecność parametrów podpisu nie wystarczają do kwalifikacji. [CopyFromCache i ograniczenia przenoszenia cache][copy]
4. Zweryfikować oczekiwany rozmiar, SHA-256, manifest i tożsamość, zewnętrzne hashe bloków, jeśli są dostępne, oraz wynik polityki zaufania podpisu pakietu na Windows. Osobno oznaczać zgodność bajtów, obecność podpisu i wynik weryfikacji łańcucha. Zapisać pochodzenie oczekiwanego hasha. Dla częściowego/zaszyfrowanego lub nierozpoznanego payloadu opisać ograniczenie eksportu. [Podpisy pakietów][sign]
5. Zapisywać do katalogu tymczasowego na docelowym woluminie. Publikować kompletne archiwum wraz z metadanymi dopiero po weryfikacji, unikać nadpisania innego pliku, umożliwić bezpieczne ponowienie po przerwaniu. Lokalny rekord zawiera m.in. tożsamość oferty, PFN/wersję, czas, hash, typ payloadu i rezultat sprawdzenia podpisu. Podpisane URL są danymi chwilowymi. Pełny aktualny link udostępnia osobna, jawna czynność użytkownika. Zwykłe logi i cache pomijają parametry podpisu.
6. Instalacja jest odrębną operacją. Dla WUA używa instalatora WUA na właściwej ofercie. Dla lokalnego, zweryfikowanego pakietu AppX używa mechanizmu wdrażania z jawnie dobranymi zależnościami i kontem. Przechowuje `DeploymentResult`, extended error i ActivityId. Tryb klasyczny zachowuje instalatory z F06/F07. Samo archiwizowanie działa bez uruchomienia któregokolwiek instalatora.

### Implementacja Stage 08

`PayloadCommands` sprawdza zakres, SID, parametry i plan przed rozpoczęciem operacji. `PayloadOperations` wyszukuje aktualny obiekt COM w lokalnych metadanych tej samej usługi, zakresu i rewizji. Migawka dostarcza selektor do odszukania potomka. Dodatkowe oferty WUA są pomijane przy wykonaniu. Każdy wybrany liść ma osobny wynik natywny, HRESULT całej operacji i elementu. Wspólny mutex chroni mutacje pomiędzy instancjami. Program zachowuje wyniki ukończonych pozycji przy częściowym powodzeniu.

`apps urls` odczytuje metadane bez transferu. `apps renew` wymusza pobranie, ponownie otwiera tę samą rewizję i porównuje terminy dla tego samego hosta i zasobu. Flaga `--show-urls` jawnie udostępnia aktualny adres. `apps export` wywołuje CopyFromCache oddzielnie, z lokalnym wyszukaniem i bez instalatora. Weryfikator rozpoznaje manifest i wpisy pakietu, wylicza SHA-256, porównuje CRC wpisów ZIP i wewnętrzną mapę bloków, weryfikuje zewnętrzną tabelę WU, gdy jest dostępna. Windows WinVerifyTrust zwraca osobny wynik dla SIP i lokalnej polityki Authenticode z pobieraniem łańcucha wyłącznie z cache. Sama obecność podpisu ma osobne pole. Dla dokładnego R1 obowiązują niezależne pomiary rozmiaru, rodziny, wersji i SHA-256 z raportu odzyskiwania. Pełne ścieżki podpisanych URL nie trafiają do rekordów archiwum.

Eksport tworzy prywatny katalog pod katalogiem docelowym, następnie publikuje sprawdzone pliki jednym przeniesieniem katalogu. Istniejące bajty są sprawdzane przed ponownym użyciem. Mocniejsze pomiary przy kolejnym eksporcie dostają dodatkowy rekord weryfikacji. WUA instaluje wskazaną buforowaną ofertę instalacyjną. PackageManager wdraża osobno zweryfikowane pliki lokalne z jawnie wybranymi zależnościami i odczytuje rodzinę, wersję i stan rejestracji bieżącego konta. Dostępność ActivityId i ExtendedErrorCode zależy od zwróconego DeploymentResult. Klasyczny tryb `--manual` zachowuje przygotowanie plików dla oryginalnych instalatorów.

Po UAC proces startuje z pierwotnym SID i bez odtwarzania poleceń. Próbuje otworzyć nowe okno zarejestrowanego Windows Terminal z katalogu pakietów systemu. Awaryjna konsola wykorzystuje jawną paletę głównego widoku oraz tryb 16 kolorów w klasycznym hoście. Dla SYSTEM zwrot WUA 0x80240045 otrzymuje kod `unsupported_search_scope`. Status drugiego zakresu jest niezależny. [WUA](https://learn.microsoft.com/windows/win32/wua_sdk/wua-success-and-error-codes-) · [Windows Terminal](https://learn.microsoft.com/windows/terminal/command-line-arguments) · [WinVerifyTrust](https://learn.microsoft.com/windows/win32/api/wintrust/nf-wintrust-winverifytrust)

### Polityki i ustawienia

| Mechanizm | Model zarządzania |
|---|---|
| Zasady Windows Update | Lokalny `IGroupPolicyObject` na STA, sekcja Machine, zapis rozszerzenia rejestru i żądanie RefreshPolicyEx. Odczyt obejmuje lokalną konfigurację, bieżącą projekcję HKLM i GPO zwycięski według RSoP, jeśli jest dostępny. Rozbieżność lub brak dowodu źródła mają własny stan. |
| Globalne aktualizacje aplikacji | Lokalny GPO AutoDownload ma DWORD 2 dla blokady, 4 dla zezwolenia lub brak konfiguracji. MDM Policy Result AllowAppStoreAutoUpdate ma osobne kodowanie 0/1/2. Skuteczność po odświeżeniu ma osobny pomiar. [ApplicationManagement][app-policy] |
| Rodzina aplikacji | Pod SYSTEM natywny WMI Bridge otwiera istniejącą instancję MDM_EnterpriseModernAppManagement_AppManagement01_02 w partycji urządzenia. Klucze ParentID i InstanceID identyfikują AppStore i pełny PFN. Operacja zmienia wyłącznie właściwość DoNotUpdate 1/0 i sprawdza ją w świeżym odczycie. Przywrócenie pierwotnego braku przekazuje null i wymaga zgodnego odczytu. Błąd lub różnica pozostawiają dziennik do wznowienia. Brak instancji ma status niedostępności. A/B/A′ mierzy zachowanie automatycznych aktualizacji. [CSP][csp] · [Klasa mostu](https://learn.microsoft.com/windows/win32/dmwmibridgeprov/mdm-enterprisemodernappmanagement-appmanagement01-02) |
| Konkretna rewizja | WUA i DCAT używają IsHidden z pełną tożsamością oferty, kontrolą SID, wpisem dziennika i odczytem po zapisie. Odrzucenie obowiązkowej rewizji zachowuje błąd natywny. [IsHidden][hidden] |
| Usługi | SCM zmienia tryb startu i stan wskazanej usługi. Jawne zatrzymanie obejmuje tylko wybraną usługę. Kolejność przywracania pozwala włączyć poprzedni tryb startu przed przywróceniem stanu Running. |
| Dziennik | Chroniony przez uprawnienia HKLM zapis 64-bitowy SOFTWARE\WuMgr\PolicyJournal\v1. Każda zmiana zawiera UTC, SID, GUID, plan, poprzednie typy/wartości lub brak, oczekiwaną zmianę i jej odczyt. Przed wywołaniem dostawcy zapisywany jest krok writing, przy cofaniu restoring. Własne mutacje serializuje globalna blokada. Restore najpierw sprawdza wszystkie bieżące wartości i projekcje GPO, ponownie porównuje wartość przed zapisem i odtwarza w odwrotnej kolejności. Obca zmiana daje exit 5. Zapis lokalnej polityki i zgłoszenie odświeżenia mają inny czas niż przetworzenie GPO przez klienta. |

W R1 zdarzenie MoUpdateOrchestratorDeviceScan pod SYSTEM i zmiana wersji Gaming Services na LTSC bez Store uzasadniają dobór procesu i zdarzeń do próby kontrolnej. Procedura dopisuje osobno stan reguły, obie wersje, dostępność oferty i faktyczną aktywność automatyczną. [Instrukcja Stage 09](build/stage-09/MANUAL.md) · [Zapis lokalnego GPO](https://learn.microsoft.com/windows/win32/api/gpedit/nf-gpedit-igrouppolicyobject-save)

Ustawienia użytkownika, cache wyników i dziennik maszynowych zmian mają osobne uprawnienia i czas życia. Import INI pozostawia pliki źródłowe dostępne, identyfikuje osobno reguły KB oraz cache i sygnalizuje rekordy bez jednoznacznej tożsamości. Skan odświeża dane przed mutacją. Diagnoza LTSC pokazuje dostępne usługi/COM/WinRT, źródło i wolumin systemu, pakietów, eksportu oraz odrębny wynik aplikacji po wdrożeniu. Obejścia dla konkretnej gry pozostają informacją diagnostyczną.

## Parzystość TUI i CLI

| Sekcja TUI | Odpowiednik CLI i dane |
|---|---|
| Overview | `overview`, `diagnostics`. Użytkownik, rodzaj tokenu, dostępne usługi, ostatni skan, reboot i zadania. |
| Windows Updates | `updates list/search/show`. WU/MU/WSUS/CAB, KB, źródło, stan, data i szczegóły. |
| Drivers | `drivers list/search/show`. Urządzenie, producent, bieżąca i oferowana wersja z pochodzeniem. |
| Applications | `apps list/search/show`. PFN, zakres, Product ID, bieżąca i dostępna wersja, role i zależności. |
| Installed | `installed list/show`. Zainstalowane aktualizacje i pakiety według typu, rejestracji i woluminu. |
| Hidden | `hidden list`, `hide/unhide`. Obiekt WUA i jego źródło. Szczegóły odsyłają do osobnej polityki PFN. |
| History | `history list/show`. Historia WUA i własny dziennik z oznaczeniem źródła, wyniki elementów i restart. |
| Policies | `policies list/plan/apply/restore`. Stan skonfigurowany, obserwowany, pochodzenie i stan eksperymentu. |
| Settings | `settings get/set/import`. Język, źródła, katalogi, reguły KB, harmonogram i narzędzia użytkownika. |

Dostępne akcje obejmują wyszukanie, zaznaczenie, pobranie, eksport, odnowienie linku, instalację, odinstalowanie, ukrycie i przywrócenie. TUI udostępnia je z kontekstu tabeli, CLI przyjmuje stabilne identyfikatory i wiele wybranych pozycji. TUI ma nawigację klawiaturą (Tab/Shift+Tab, strzałki), zaznaczanie Spacją, szczegóły Enterem, wyszukiwanie Ctrl+F, pomoc F1, odświeżenie F5 i menu operacji F6. Zaznaczenie jest związane z ID. Przed wykonaniem interfejs pokazuje pełen wybór, także po zmianie filtra. Zmiana szerokości zwija dodatkowe kolumny do panelu szczegółów. Tabele sortują wersje, liczby i daty według typu. Długie operacje pozostawiają aktywną nawigację i pokazują postęp oraz wynik każdej pozycji.

CLI obsługuje `--json`, `--verbose`, `--dry-run`, `--non-interactive` i jawne potwierdzenie zmian. JSON na stdout jest jednym wersjonowanym dokumentem również dla błędów w rozpoznanym trybie JSON. Zdarzenia postępu, verbose i diagnostyka trafiają na stderr. W potoku tekst jest pozbawiony sekwencji sterowania terminalem. Tryb nieinteraktywny zwraca przyczynę wymaganej zgody lub elewacji bez otwierania dialogu. Dry-run oblicza plan bez faktycznej zmiany polityki, rejestracji usługi, akceptacji EULA, pobrania, odnowienia URL ani instalacji. Uruchomienie bez argumentów i bez interaktywnego terminala zwraca informację, jak użyć CLI.

| Exit code CLI | Znaczenie |
|---|---|
| 0 | Sukces, także pusta poprawna lista lub zrealizowany plan bez zmian. Restart w polu `rebootRequired`. |
| 1 | Niepowodzenie operacji lub nieoczekiwany błąd. |
| 2 | Nieprawidłowe argumenty, wybór, wymagany terminal lub potwierdzenie. |
| 3 | Brak uprawnień lub niewłaściwy kontekst użytkownika. |
| 4 | Niedostępna funkcja, wymagana usługa lub brak wskazanej tożsamości w danym źródle. Przyczyny rozróżnia kod w wyniku. |
| 5 | Częściowe powodzenie partii. |
| 6 | Konflikt lub zajęta operacja. |
| 130 | Anulowanie przez użytkownika. Wynik wskazuje pozycje już zakończone. |

Historyczne flagi otrzymują odpowiedniki CLI. Przykładowo, `-tray` może kierować do trybu pracy w tle na koncie użytkownika. Harmonogram i stan bezczynności działają po zamknięciu TUI. Adapter powłoki Windows może zachować ikonę i powiadomienia zasobnika przez `Shell_NotifyIcon` oraz otworzyć nową sesję TUI na żądanie użytkownika. Przy braku interaktywnej powłoki informacja trafia do historii zadań dostępnej przez oba interfejsy. Narzędzia, tłumaczenia i opcje F12–F15 pozostają elementami porównania przed wycofaniem formularza. [Inwentarz](AUDIT.md) · [Kolejność wdrożenia](ROADMAP.md)

[dotnet]: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
[tfm]: https://learn.microsoft.com/en-us/dotnet/standard/frameworks#os-version-in-tfms
[global-json]: https://learn.microsoft.com/en-us/dotnet/core/tools/global-json
[ca1416]: https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca1416
[csharp]: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/configure-language-version
[tui]: https://www.nuget.org/packages/Terminal.Gui
[spectre]: https://www.nuget.org/packages/Spectre.Console/0.57.2
[driver]: https://learn.microsoft.com/en-us/windows/win32/wua_sdk/iwindowsdriverupdateentry-properties
[msbuild]: https://learn.microsoft.com/en-us/visualstudio/msbuild/resolvecomreference-task
[async]: https://learn.microsoft.com/en-us/windows/win32/wua_sdk/guidelines-for-asynchronous-wua-operations
[service]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatesearcher-put_serviceid
[scope]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/ne-wuapi-searchscope
[criteria]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatesearcher-search
[bundles]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-get_bundledupdates
[user-pkgs]: https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packagemanager.findpackagesforuser
[pkg-state]: https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packageinstallstate
[provision]: https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packagemanager.findprovisionedpackages
[runas]: https://learn.microsoft.com/en-us/windows/win32/wua_sdk/using-wua-from-a-secondary-logon--run-as--process
[forced]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatedownloader-put_isforced
[copy]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-copyfromcache
[sign]: https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview
[app-policy]: https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-applicationmanagement#allowappstoreautoupdate
[hidden]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-put_ishidden
[csp]: https://learn.microsoft.com/en-us/windows/client-management/mdm/enterprisemodernappmanagement-csp
[manage-apps]: https://learn.microsoft.com/en-us/windows/client-management/enterprise-app-management#prevent-app-from-automatic-updates

## Implementacja Stage 07

Core odczytuje SID i dane tokenu przez WindowsIdentity i GetTokenInformation (TokenSessionId, TokenElevationType, TokenElevation). Do sprawdzenia aktywnej grupy administratorów otwiera token z Query i Duplicate. Dla tokenu podstawowego .NET 11 zleca DuplicateTokenEx przed sprawdzeniem grupy. Odczyty ograniczone do SID żądają Query. [Analiza poprawki](validation/stage-07/token-fix/README.md) Rola uwzględnia aktywną grupę administratorów, token filtrowany i SID LocalSystem. Inicjator jest znany w ścieżce elewacji z WuMgr. Przy zewnętrznym uruchomieniu ma wartość null. Opcja CLI `--expect-user SID` sprawdza wykonawcę przed operacją. Własna elewacja otwiera asInvoker TUI przez runas, przekazuje wyłącznie SID do porównania i wybiera katalog LocalAppData nowego wykonawcy. Pole inicjatora służy do korelacji i odmowy zapytania per-user po zmianie konta. Uprawnienia określa token Windows. [TOKEN_ELEVATION_TYPE](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ne-winnt-token_elevation_type)

WUA zachowuje dawny zakres domyślny, DCAT wybiera CurrentUserOnly. Jawne machine i current ustawiają IUpdateSearcher3.SearchScope. Both uruchamia kolejno dwa osobne searchery i zachowuje zakres, SID, wynik i liczność każdego odczytu. ID rewizji zawiera zakres i rzeczywisty SID procesu. Podmiot machine jest oznaczony osobno. Brak uprawnień, brak źródła, anulowanie i częściowy wynik są rozpoznawalne w odpowiedzi. [SearchScope][scope]

Rejestracje konkretnego SID, stan pakietu względem użytkownika i provisioning urządzenia mają osobne polecenia i odczyty PackageManager. Stan Installed z FindUsers jest wyświetlany jako Registered wraz z oryginalną wartością. Stan Staged wymaga jawnej obserwacji PackageUserInformation. Provisioned pochodzi wyłącznie z FindProvisionedPackages. Uruchomienie zapytania WUA w sesji XboxTest pozostaje odrębną operacją od odczytu jego rejestracji na koncie administratora. [PackageInstallState](https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packageinstallstate) · [FindProvisionedPackages](https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packagemanager.findprovisionedpackages)

Nowe migawki WUA trafiają do `Updates/Accounts/<SID>/inventory.v1.json`. Przy braku własnej migawki Core odczytuje historyczny format i filtruje obce identyfikatory. W mieszanej starej migawce pomija pozycje o nieustalonym właścicielu. Dla DCAT katalog `Applications/<SID>` zachowuje dotychczasowe pliki packages.v1.json i dcat.v1.json. Osobna migawka dcat.machine.v1.json przechowuje graf maszynowy. Rejestracje bieżącego użytkownika służą do korelacji tylko grafu tego użytkownika.

## Stage 10 · trwałość i pochodzenie wyników

Produkcja używa tego samego `PolicyTransaction` dla CLI i TUI. Przed wywołaniem dostawcy utrwala `writing` lub `restoring` w maszynowym dzienniku. Rollback sprawdza wszystkie oczekujące pozycje, potem odtwarza je w odwrotnej kolejności. Wyłącznie błąd współdzielenia pliku dostawcy LocalGPO dopuszcza maksymalnie trzy podejścia z pauzami 50 i 150 ms. Każde kolejne podejście pobiera świeżą konfigurację i projekcję. Zapis LocalGPO jeszcze raz sprawdza stan na uchwycie otwartym do zapisu. Niezależne edytory GPO i asynchroniczne odświeżenie HKLM pozostają źródłami zmian zewnętrznych. Wykryta rozbieżność przerywa operację. Wartość już odtworzona kończy krok bez kolejnego zapisu. Wpisy błędów zachowują poprzedni HRESULT, oryginalny HRESULT wyjątku i dostępny Win32. Stare wpisy v1 są czytane z zachowaniem pochodzenia danych.

Sonda właściciela znajduje się w `WuMgr.Tests`, korzysta z osobnej gałęzi HKLM i jednej wartości GPO generowanej z GUID. Bariery i sterowanie procesem należą wyłącznie do zestawu diagnostycznego. Przenośne testy używają oddzielnego procesu testowego i plikowego dostawcy testowego. Eksport zachowuje dokładną rewizję, odrębny pomiar zapisu katalogu, wynik natywnego CopyFromCache i weryfikację bajtów. Dziennik History udostępnia tożsamość zdarzenia i dane rewizji osobno. [Implementacja transakcji](WuMgr.Core/Policies/PolicyTransaction.cs) · [Macierz i dowody](build/stage-10/MATRIX.md)
