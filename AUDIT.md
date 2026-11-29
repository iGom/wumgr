# WuMgr · audyt kodu źródłowego

**Stage 01 · 29 listopada 2026.** Punktem odniesienia jest `2f02767cc1b7882cb2f913cc2a5ab5cfed733203`. W dniu audytu na ten sam commit wskazywały `iGom/wumgr:master` i `DavidXanatos/wumgr:master`. Najistotniejsze ograniczenie dla aplikacji Store leży między wyborem usługi a wyborem pliku. WuMgr zna GUID DCAT, ale ścieżka online używa `ssDefault`, gubi rewizję i nie dochodzi do zawartości zagnieżdżonego bundle. [Kod bazowy][base] · [Wybór usługi][service-api] · [Eksperyment DCAT i macierz zgodności](COMPATIBILITY.md)

## Zakres i pochodzenie ustaleń

Przejrzano całe drzewo `cf95ea5832f023806b2f9fb4ff9723b2d21085f8`. Ma 64 pliki, w tym 24 pliki C#, jedno rozwiązanie i jeden projekt. Rozmiar i identyfikator Git każdego pobranego pliku porównano z drzewem. Prześledzono wywołania od wejścia programu i kontrolek do WUA, operacji na plikach, instalatorów i zmian stanu Windows. Uwzględniono README, changelog, manifest, zasoby, licencje, metadane wydania upstream oraz siedem raportów projektu Windows. Audyt obejmuje analizę statyczną. Kompilacja i uruchomienie oryginału należą do Stage 02.

| Oznaczenie | Co można wywnioskować |
|---|---|
| **Kod** | Instrukcja lub zależność obecna w przypiętej rewizji. Przy błędach opisano warunek i skutek wynikający z kodu. |
| **Pomiar** | Wynik wcześniejszej próby na Windows przytoczony w konkretnym raporcie. Warunki i granice podaje [macierz](COMPATIBILITY.md). |
| **API** | Kontrakt opublikowany przez producenta, wraz z jego ograniczeniami. |
| **Hipoteza** | Możliwe wyjaśnienie obserwacji, które wymaga osobnego eksperymentu. |
| **Do sprawdzenia** | Brak wyniku na wskazanej wersji systemu, dla danego konta, pakietu lub konfiguracji. |

## Budowa, zależności i licencje

| Obszar | Ustalenie z rev. `2f02767` | Znaczenie dla migracji |
|---|---|---|
| Kompilacja | Rozwiązanie VS 15, klasyczny MSBuild `ToolsVersion=15.0`, `WinExe`, .NET Framework 4.6.1, Debug/Release Any CPU z `Prefer32Bit=false`. Aktywny manifest `asInvoker`. `App.config` wskazuje 4.6.1 i WinForms PerMonitorV2. | Odtworzyć pełnym `MSBuild.exe` z reference assemblies 4.6.1. Maszyna x64 uruchamia Any CPU jako x64. Sam runtime 4.x nie dostarcza referencji kompilatora. [Projekt][project] · [MSBuild][msbuild] |
| COM | `WUApiLib` 2.0 i `TaskScheduler` 1.0 są referencjami do bibliotek typów, `tlbimp` i `EmbedInteropTypes=True`. Windows dostarcza rzeczywiste serwery COM. | Stage 02 zapisuje architekturę narzędzi i wersje bibliotek. SDK projektu nie przenosi automatycznie `ResolveComReference` do `dotnet build`. [Projekt][project] · [MSBuild][msbuild] |
| Biblioteki i Windows | Brak NuGet, `packages.config` i pliku blokady. Referencje obejmują WinForms, Drawing, WindowsBase/Dispatcher, ServiceProcess, Compression.FileSystem, System.Deployment i standardowe zestawy Framework. SC Manager, tokeny, konsola, INI, foldery powłoki, menu i stan bezczynności używają Win32. | Przypisać adapterom systemowym. Oddzielić deklaracje projektu od bibliotek faktycznie używanych przez nowy kod. |
| Dystrybucja | Dane ClickOnce, historyczny bootstrapper .NET 4.6, wyłączone podpisywanie manifestu i assembly, wpis `MyCert.pfx` bez pliku klucza. Brak workflow w drzewie, projektów testowych i skryptów budujących wydanie. | Zachować identyfikowalny build referencyjny. Konfigurację wydawniczą zaprojektować oddzielnie. |
| Diagnostyka i prywatność | Polityka upstream deklaruje lokalne przetwarzanie danych o aktualizacjach. W kodzie diagnostyka trafia do logu GUI i konsoli. Przy wyszukiwaniu i pobieraniu program kontaktuje się z wybraną usługą lub serwerem plików. | Zachować lokalną diagnostykę, opisywać ruch związany ze skanem i transferem. Raport do udostępnienia powinien pomijać SID użytkowników i parametry podpisanych URL. [Deklaracja upstream](PRIVACY_POLICY.md) |
| Wersje i dodatki | Assembly/FileVersion `1.1.2`, algorytm w `Program.Main` wyświetla `1.1b`. Tag upstream `v1.1` wskazuje rodzica `92161a6…`. Wydanie pod tym tagiem udostępnia `WuMgr_v1.1b.zip` oraz `Translation.ini`. Paczki wydania nie porównano binarnie ze źródłem. | Budować z pełnego SHA. Do porównania wersji dystrybucyjnej osobno odnotować hash pobranej paczki, dodatki i wersję EXE. [Tag][tag] · [Wydanie][release] |
| Kod i grafika | `LICENSE` zawiera GNU GPL v3, program i okno About podają GPL v3 i autora DavidXanatos. README przypisuje ikony Icons8. `res/icons8.txt` podaje CC BY-ND 3.0 i wymaga linku do Icons8. | Zachować licencję kodu, autorstwo i informację o zmianach. Zachować atrybucję przy dystrybucji historycznych zasobów. Dla TUI wystarczą oryginalne etykiety tekstowe. [LICENSE](LICENSE) · [Nota Icons8](wumgr/res/icons8.txt) · [CC BY-ND 3.0][icons] |
| Nowe zależności | Terminal.Gui i Spectre.Console deklarują MIT. Są propozycją dla dwóch prezenterów. | Wybrać i przypiąć wersje po próbie na docelowym TFM. Zachować informacje licencyjne również dla zależności przechodnich i dystrybucji self-contained. [Terminal.Gui][terminal] · [Spectre.Console][spectre] |

## Gdzie znajduje się logika

| Kod | Odpowiedzialność w oryginale |
|---|---|
| [Program.cs][program], `Common/PipeIPC.cs`, `WinConsole.cs` | Jedna instancja, przekazanie komunikatu `show`, uruchomienie formularza na STA, konfiguracja katalogu roboczego, elewacja, autostart, hooki i przełączniki. `Main` zwraca `void`. |
| [WuMgr.cs][form], Designer, resx, `ListViewExtended.cs` | Nawigacja, zaznaczenie, filtry, zegar, powiadomienia, menu narzędzi i log. Handlery formularza sprawdzają uprawnienia, wybierają tryb operacji i zapisują polityki. |
| [WuAgent.cs][agent], [MsUpdate.cs][model], `UpdateErrors.cs` | Sesja i usługi WUA, wyszukiwanie, historia, kolekcje wyników, cache, sterowanie zadaniami, tłumaczenie HRESULT. `MsUpdate` trzyma referencję COM do żywego wyniku. |
| [UpdateDownloader.cs][down], [Common/HttpTask.cs][http], [UpdateInstaller.cs][installer] | Druga ścieżka pobierania i instalacji. Szeregowa kolejka URL, katalogi wg KB, pliki tymczasowe, zewnętrzne instalatory i wątki z powrotem do Dispatchera. |
| [GPO.cs][gpo], `Common/ServiceHelper.cs`, `FileOps.cs`, `TokenManipulator.cs` | Rejestr zasad i usług, konfiguracja SCM, operacje na plikach i uprawnieniach. Nazwa `GPO` obejmuje również operacje niemające semantyki GPO. |
| `Translate.cs`, `Common/AppLog.cs`, `MiscFunc.cs`, `KnownFolders.cs`, `MultiValueDictionary.cs` | Angielskie etykiety i lokalne tłumaczenia, bufor 100 wierszy i wyjście konsolowe, pomiar bezczynności, ścieżki oraz grupowanie pobranych plików. |

## Inwentarz funkcji i zobowiązania migracyjne

Identyfikatory F01–F15 służą do powiązania funkcji z przyszłymi próbami regresji. „Obecne” w tej tabeli oznacza dostępną ścieżkę w kodzie.

| ID | Obecne zachowanie | Odpowiednik docelowy |
|---|---|---|
| F01 | Lista zarejestrowanych usług WUA, wybór źródła według nazwy, rejestracja/usuwanie Microsoft Update. `-online` może zarejestrować nieznaną usługę przez `AddService2` również w AU. | Źródło według GUID, jawne operacje rejestracji i osobne wskazanie usługi domyślnej lub zarządzanej. |
| F02 | Skan dostępnych, zainstalowanych i ukrytych aktualizacji, opcja uwzględniania zastąpionych. Oddzielne kryteria dla Windows 7 i nowszych, w tym `DeploymentAction=*` na nowszej ścieżce. Sterowniki trafiają do zwykłych wyników WUA. | Windows Updates i Drivers, nadal WUA, z typem, kategoriami, filtrami i relacją zastąpienia, jeśli dostawca ją zwróci. |
| F03 | Skan z lokalnego `Updates\wsusscn2.cab`, opcjonalne pobranie/odświeżenie CAB z konfigurowalnego URL, `AddScanPackageService`, usunięcie tymczasowej usługi i unieważnienie jej obiektów. | Osobny dostawca katalogu offline. Tryb odłączony DCAT odczytuje lokalne metadane usługi aplikacji. [Skan CAB][cab] |
| F04 | Cztery listy, historia przez `QueryHistory`, czas, kategoria, KB lub `ClientApplicationID`, wynik i HRESULT, rozmiar, flagi beta, obowiązkowa, odinstalowywalna, ekskluzywna, restart. Szczegóły i link wsparcia. | Osobne pola historii, oferty i instalacji. Zachować źródło, krajowy format w interfejsie i dane maszynowe w JSON. |
| F05 | Pobranie WUA bez instalacji lub pobranie z następną instalacją. `UpdateCollection`, `AcceptEula`, `Begin/EndDownload`, `Begin/EndInstall`, postęp całkowity i pozycji, przerwanie, informacja o restarcie. | Wspólne operacje wyboru, pobierania i instalacji, jawne EULA, wynik każdej pozycji, oddzielne przerwanie i restart. |
| F06 | Tryb ręczny pobiera URL z `DownloadContents` zwykłym HTTP(S), pomija delta, korzysta z rozmiaru i czasu pliku, pozwala kopiować linki. Instalatory MSU/WUSA, MSI/msiexec, CAB/DISM, EXE, a także pierwszy rozpoznany plik z ZIP. | Zachować tryb ręczny dla klasycznych aktualizacji z walidacją plików i doborem instalatora. Dla DCAT osobna operacja eksportu oryginału. |
| F07 | Odinstalowanie pozycji oznaczonych `IsUninstallable` uruchamia WUSA według KB. `BeginUninstall` w `WuAgent` jest zakomentowane. | Porównać rzeczywistą ścieżkę WUSA. Dla innych typów pokazać możliwości właściwego instalatora. |
| F08 | Ukrywanie i przywracanie wpisu przez `IUpdate.IsHidden`. Reguły użytkownika w roboczym `Updates.ini` wg KB: `BlackList` przekreśla pozycję, `Select` zaznacza, `Remove` zaznacza do usunięcia, `Color` nadaje kolor. | Oddzielne operacje prezentacji, ukrycia WUA i polityki automatycznych aktualizacji PFN. |
| F09 | Grupowanie wg kategorii, sortowanie odwracalne z typami dla czasu i rozmiaru, filtr tekstowy na kolumnach, Ctrl+F, Ctrl+C, zaznaczanie wielu/wszystkich, opisy, kopiowanie linków i wyniki operacji. | Odpowiedniki klawiaturowe TUI, listy i jawny wybór dla CLI. |
| F10 | `NoAutoUpdate`, `AUOptions`, dzień i godzina instalacji, trójstan dla sterowników, widoczność strony Windows Update, blokada połączeń do serwerów Microsoft z modyfikacją WSUS, globalne blokowanie Store. | Polityki maszynowe, podgląd zmian, odczyt po zapisie i przywracanie wcześniejszego stanu. |
| F11 | Start/stop i zmiana trybu `wuauserv`. Osobna funkcja zmienia `UsoSvc` i `WaaSMedicSvc` wraz z uprawnieniami rejestru. | Oddzielić udokumentowane zasady od historycznego zarządzania usługami. Zachować cel kontroli AU i ewidencję rzeczywistych skutków. |
| F12 | Praca w tle, ikona i menu zasobnika, logowanie użytkownika przez HKCU Run, kontrole dzienne/tygodniowe/miesięczne po bezczynności, przypomnienia i wznowienie widoku. | Zachować sprawdzanie w tle, harmonogram, powiadomienie i możliwość powrotu do sesji przez interfejs terminalowy. |
| F13 | Harmonogram zadań obsługuje `WuMgrNoUAC`, zwykły rozruch próbuje też `runas`. W programie pakietowanym są dodatkowe warunki uprawnień. | Zachować możliwość zlecenia uprawnionej operacji i automatyzacji po konfiguracji, z kontrolą tożsamości. |
| F14 | `wumgr.ini`, `Updates\updates.ini` z opcjonalnym `LoadLists`, osobny plik reguł `Updates.ini`, roboczy katalog obok EXE lub `Downloads\WuMgr`. `Translation.ini` z wyborem języka i angielskim fallbackiem. | Import dotychczasowych ustawień i lokalizacji. Migrować reguły oddzielnie od odtwarzalnego cache. |
| F15 | `Tools\Tools.ini` z hookami start/koniec i zmianą stanu usługi, menu `Tools\<nazwa>\<nazwa>.ini` z poleceniami, grupami i trybem cichym, `-onclose`. Changelog wymienia narzędzie aktualizacji Defendera, którego plików nie ma w drzewie. | Zachować obsługę narzędzi użytkownika, katalogu roboczego i hooków w kontekście ich właściciela. Dodatki z paczki zweryfikować w Stage 02. |

**Przełączniki i dane wejściowe.** `-help` i `/?` wypisują skróconą pomoc lub otwierają dialog. `-console` dołącza/otwiera konsolę, `-update` zleca skan na starcie formularza, `-manual` ustawia tryb ręczny, `-tray` startuje w tle. `-online [serviceID]` i `-offline [download|no_download]` nadpisują ustawienia. Changelog wymienia też `download_new`, lecz w handlerze nie ma odrębnego przypadku dla tej wartości. `-provisioned` wyłącza zakładki konfiguracyjne. Nazwa ta dotyczy blokady konfiguracji WuMgr. `-onclose` przyjmuje polecenie, `-NoUAC` to znacznik rozruchu z zadania, `-dbg_wait` wyświetla dialog dla debuggera. Obecne flagi sterują zwykle cyklem życia WinForms. [Wejście][program] · [Interpretacja flag w formularzu][form]

## Problemy do uwzględnienia w baseline i refaktoryzacji

| Priorytet | Dowód statyczny | Skutek i zadanie migracyjne |
|---|---|---|
| Wysoki | `SetOnline` ustawia `ssDefault` i `ServiceID`. GUID produkcyjnego DCAT występuje jako stała. [WuAgent 296–307][select] · [Kontrakt Microsoft][service-api] | WUA honoruje konkretny `ServiceID` przy `ssOthers`. Przy braku dopasowania nazwy stara metoda nie zgłasza błędu. Dopasowywać po GUID i zwracać faktycznie użyte źródło. |
| Wysoki | `MsUpdate.AddUpdates` sprawdza dzieci tylko przy pustej liście URL rodzica i kończy po jednym poziomie. Brakuje `SearchScope`, rewizji, `IsForced` i `CopyFromCache`. [MsUpdate 81–105][urls] | Install → Bundle → Content z raportu przekracza tę głębokość. Zachować pełny graf, różne rodzaje payloadu i tożsamość liścia. |
| Wysoki | `Program.Main` podejmuje próbę elewacji całej aplikacji. `btnDownload_Click` blokuje natywny download na zwykłym koncie przed wywołaniem API. [Start][program] · [Handler][dl-handler] | UAC z poświadczeniami innego administratora zmienia podmiot skanu. Raport potwierdza konkretny sukces DCAT na koncie standardowym. Dopuszczać operacje według kontekstu i wyniku rzeczywistego API. |
| Wysoki | `OnUpdatesDownloaded` przechodzi do instalacji dla `PreparingUpdates` bez sprawdzenia wyników pojedynczych elementów. `SucceededWithErrors` może trafić do `Success`. [WuAgent 873–979][results] | Użytkownik nie wie, które pozycje pobrano. Łączyć wyniki z dokładną kolekcją COM i instalować tylko poprawnie pobrane, nadal wybrane pozycje. |
| Wysoki | `CancelOperations` nadpisuje rodzaj operacji przez `CancelingOperation`. Callback końca instalacji wybiera `EndInstall/EndUninstall` według tego samego pola, następnie odczytuje `InstallationResults.ResultCode`. [Anulowanie][abort] · [Zakończenie instalacji][endinstall] | Dla callbacku po anulowaniu możliwe pominięcie obu `End…` i odwołanie do `null`. Przechować rodzaj uruchomionego zadania niezależnie od żądania przerwania. |
| Wysoki | `BlockMS(false)` usuwa wartości WSUS, `HideUpdatePage` zastępuje/usuwa całe `SettingsPageVisibility`, `ConfigSvc` ingeruje w reguły SYSTEM, wiele setterów tłumi wyjątki. [GPO 146–325][policy] | Cofnięcie może usunąć cudzą konfigurację. Odczytać typ, istnienie i poprzednią wartość, utrwalić zmianę, raportować częściowe błędy i wykrywać konflikt przy odtwarzaniu. |
| Wysoki | `HttpTask` używa 32-bitowych `mLength/mOffset`, porównuje rozmiar i czas, a po błędzie HTTP może uznać istniejący plik za pobrany. Kolejka dopuszcza starszy plik. [HttpTask][http] · [Kolejka][down] | Błędne wyniki dla dużych transferów i ryzyko podstawienia innej wersji z cache. Używać 64-bitowych rozmiarów, sprawdzać spodziewany plik, hash i wynik weryfikacji przed instalacją. |
| Wysoki | `DownloadsFinished` pomija błąd tylko gdy `Failed && FileName != null`. `UpdateDownloader` przesuwa kolejkę po `Start()==false` bez oznaczenia błędu. `RunInstall` z pustą listą zaczyna od `ok=true`. [Agregacja][manual-result] · [Instalator][installer] | Sama liczba ścieżek lub pusta kolejka może oznaczać sukces mimo braku payloadu. Każda wybrana pozycja wymaga jawnego wyniku. |
| Średni | `StoreUpdates` używa sekcji wg pierwszego KB lub `KBUnknown`, pomija puste KB (konstruktor historii go nie wypełnia), zapisuje adresy i daty lokalne. `LoadUpdates` czyta rozmiar jako `int`. Zapis usuwa cały plik przed odbudową. [Model][model] · [Cache][cache] | Kolizje aktualizacji i utrata historii, rewizji, dużych rozmiarów oraz stanu po przerwanym zapisie. Odtworzyć rozpoznawalne ustawienia, nie wykonywać mutacji na podstawie starego rekordu. |
| Średni | `HideUpdates` i ścieżki instalacji przenoszą obiekt między listami oraz zmieniają flagi, zachowując dotychczasowe `State` używane przy zapisie. [Zmiana listy][hide] · [Cache][cache] | Po wznowieniu element może wrócić do poprzedniej listy. Odczyt faktycznego stanu po zmianie i jeden model stanu. |
| Średni | `InstallCab` zwraca 0 również przy braku potwierdzenia applicability. Instalator klasyfikuje kod 1 ogólnie, sprawdza dwa razy 3010, a `ExecTask` czeka przed odczytem przekierowanych strumieni. ZIP współdzieli katalog `files`. [Instalator][installer] | Rozdzielić błąd sprawdzenia, pominięcie, powodzenie i restart dla każdego narzędzia. Opróżniać strumienie w trakcie pracy, izolować katalog każdego pakietu. |
| Średni | `GetArg` odczytuje następny element bez sprawdzenia granic. Program używa globalnego kanału instancji, backend i log wywołują Dispatcher GUI. Historia jest pobierana jednym `QueryHistory(0,count)`. [Argumenty][args] · [Agent][agent] | Końcowy przełącznik z opcjonalną wartością może przerwać rozruch. Potrzebne są parser CLI, sesje użytkownika, stronicowanie historii i wykonanie COM niezależne od pętli UI. |
| Średni | `WuMgrNoUAC` może uruchamiać proces z podniesionymi uprawnieniami. Obecny IPC z szerokimi uprawnieniami obsługuje żądanie pokazania okna. Hooki i narzędzia wykonuje proces aplikacji. [Program][program] · [PipeIPC](wumgr/Common/PipeIPC.cs) | Rozdzielić aktywację widoku, narzędzia użytkownika i operacje administracyjne. Projekt pomocnika wymaga uwierzytelnienia stron, weryfikacji kontekstu i ograniczonego zestawu operacji. |
| Średni | Kod ocenia respektowanie GPO na podstawie `ProductName`, `InstallationType` i uproszczonego numeru Windows. Brak usługi może zostać odczytany jako `disabled`. [GPO][gpo] | Na zmodyfikowanym LTSC wynik powinien odróżniać `Absent`, `AccessDenied`, `Unsupported`, configured i effective. |

## Granica dotychczasowej funkcjonalności

Oryginał zapewnia WUA, klasyczny offline CAB i globalny `AutoDownload`. Nie implementuje inwentaryzacji AppX przez PackageManager, powiązania PFN z ofertą, typowanych danych sterownika, eksportu oryginału, odnowienia podpisanego URL ani polityki CSP według PFN. Te elementy są rozszerzeniem. Odtworzenie zachowania F01–F15 ma własne próby akceptacyjne. [Architektura](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Procedury Windows](COMPATIBILITY.md) · [Checkpoint](RESUME.md)

[base]: https://github.com/iGom/wumgr/tree/2f02767cc1b7882cb2f913cc2a5ab5cfed733203
[tag]: https://github.com/DavidXanatos/wumgr/commit/92161a6ab4a83878ec8a26cf5bd7c8d5291b1c64
[release]: https://github.com/DavidXanatos/wumgr/releases/tag/v1.1
[project]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/wumgr.csproj
[program]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/Program.cs
[form]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuMgr.cs
[agent]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs
[model]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/MsUpdate.cs
[down]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/UpdateDownloader.cs
[http]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/Common/HttpTask.cs
[installer]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/UpdateInstaller.cs
[gpo]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/GPO.cs
[select]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L296-L307
[urls]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/MsUpdate.cs#L81-L105
[dl-handler]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuMgr.cs#L828-L843
[results]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L873-L979
[abort]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L428-L449
[endinstall]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L916-L940
[policy]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/GPO.cs#L146-L325
[manual-result]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L536-L596
[cache]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L1077-L1153
[hide]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/WuAgent.cs#L793-L820
[args]: https://github.com/iGom/wumgr/blob/2f02767cc1b7882cb2f913cc2a5ab5cfed733203/wumgr/Program.cs#L292-L304
[msbuild]: https://learn.microsoft.com/en-us/visualstudio/msbuild/resolvecomreference-task
[service-api]: https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatesearcher-put_serviceid
[cab]: https://learn.microsoft.com/en-us/windows/win32/wua_sdk/using-wua-to-scan-for-updates-offline
[icons]: https://creativecommons.org/licenses/by-nd/3.0/
[terminal]: https://www.nuget.org/packages/Terminal.Gui
[spectre]: https://www.nuget.org/packages/Spectre.Console/0.57.2
