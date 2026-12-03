# WuMgr — FIX-13 / 10-notice: raport do debugowania WPN

**FAIL / OPEN**, 03.12.2026. Błąd jest zlokalizowany w getterze `ToastNotifier.Setting`; pierwotna przyczyna pozostaje nieustalona.

## 1. Środowisko i historia

Windows 11 IoT Enterprise LTSC 2024 x64, eKB 26H2, 26300.10075, ReFS. Brak Microsoft Store i Store Purchase App. Test pod zalogowanym standardowym użytkownikiem, bez elewacji, przez osobny GUI host `wumgr-jobs.exe`. Harmonogram działa (FIX-12 PASS), nie pojawia się nowe okno. Inne powiadomienia Windows według właściciela działają.

| Build | Próba | Wynik |
|---|---|---|
| `b37a16c` | 10:40:10 UTC | Brak toastu, 0x80070490. WpnService Stopped/Disabled; WpnUserService Running/Automatic. |
| `b37a16c` | 10:48:08 i 10:49:07 UTC | Oba raporty 0x80070490, scan exit 0, pending=1. Próba po zaleconym włączeniu systemowej WpnService; faktyczny stan Running nieudokumentowany. Skrót/AUMID już istniały. |
| `0f5454d9` | 13:25:14 UTC | Faza Setting FAIL, 0x80070490. WpnService Stopped/Disabled, WpnUserService Running/Automatic (potwierdzone w kolektorze). |

Starszy build: `Get-StartApps` rozpoznawał `WuMgr Update Manager` / `WuMgr.Desktop.UpdateManager`; właściwości skrótu zawierały poprawny AUMID i CLSID, protokół był zarejestrowany. Brak rozpoznania AUMID nie jest ustalonym faktem. Brak toastu po kolejnej próbie osłabia hipotezę prostego opóźnienia indeksacji skrótu, ale nie wyklucza innych problemów z rejestracją. Starsze próby nie miały fazowej diagnostyki, więc nie wiadomo, czy wszystkie zawiodły w tym samym getterze.

## 2. Dokładny wynik nowego buildu

`raw/scheduled-job.json` jest zgodny z raportem w `Jobs/*.json` z archiwum workspace. `settings.v1.json`: schemaVersion=1, idle-minutes="0", notify="1".

```json
{
  "source": "Windows Update",
  "exitCode": 0,
  "message": "Succeeded",
  "pending": 1,
  "notification": {
    "status": "failed",
    "reason": "Element not found. (0x80070490)",
    "hResult": "0x80070490",
    "phase": "Setting",
    "phases": [
      {"name":"protocol","outcome":"completed","detail":null},
      {"name":"process-aumid","outcome":"completed","detail":null},
      {"name":"app-identity","outcome":"completed","detail":null},
      {"name":"shortcut-aumid","outcome":"completed","detail":"created"},
      {"name":"CreateToastNotifier","outcome":"completed","detail":null},
      {"name":"Setting","outcome":"failed","detail":"Element not found. (0x80070490)"}
    ],
    "activationId": null
  }
}
```

`0x80070490` = HRESULT_FROM_WIN32(ERROR_NOT_FOUND, 1168). Nie oznacza automatycznie, że AUMID jest nieprawidłowy. `toast.create`, `Show`, doręczenie i aktywacja nie zostały osiągnięte. Brak receipt w `Jobs/Activations` jest zgodny z tym przebiegiem. Kolektor zakończył FAIL i wykonał `jobs clear` (exit 0).

## 3. Punkty wejścia w kodzie

Źródło: [`0f5454d9`](https://github.com/iGom/wumgr/commit/0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1).

- [`WuMgr.Core/Management/UserNotice.cs`](https://github.com/iGom/wumgr/blob/0f5454d9f7cc40e75a1f7d54773b7c5a2b9fa8d1/WuMgr.Core/Management/UserNotice.cs): `Submit`, `NoticeAttempt`, `RegisterIdentity`, `RegisterProtocol`, `EnsureShortcut`, `ActivationWorkspace`, `Remove`.
- `WuMgr.Core/Management/BackgroundJobs.cs` i `ManagementSession.cs`: harmonogram, skan, trwały JobReport; wynik skanu niezależny od toastu.
- `build/stage-10/Owner-Scenarios.ps1`: `Schedule-Probe`, zapis faz/WPN, obserwacja właściciela, receipt i cleanup w finally.

Fragment `Submit` (bez zmian):

```csharp
trace.Step("protocol",() => RegisterProtocol(workspace,route));
trace.Step("process-aumid",() => Marshal.ThrowExceptionForHR(SetCurrentProcessExplicitAppUserModelID(Identity)));
trace.Step("app-identity",RegisterIdentity);
trace.Step("shortcut-aumid",EnsureShortcut,value=>value);
var client = trace.Step("CreateToastNotifier",() => ToastNotificationManager.CreateToastNotifier(Identity));
var setting = trace.Step("Setting",() => client.Setting,value=>value.ToString());
if (setting != NotificationSetting.Enabled) return trace.Unavailable(setting.ToString());
// toast.create: ToastGeneric XML + ToastNotification
// Show: client.Show(toast)
```

Zewnętrzny `catch` zwraca `trace.Failed(e)`; wyjątek z gettera kończy próbę przed Show.

### Tożsamość i aktywacja

| Element | Wartość |
|---|---|
| AUMID | `WuMgr.Desktop.UpdateManager` |
| AUMID registry | `HKCU\Software\Classes\AppUserModelId\WuMgr.Desktop.UpdateManager` |
| Wartości | DisplayName, CustomActivator, WuMgrApplication (własność rejestracji) |
| CustomActivator / ToastActivatorCLSID | `{9EE6A9CF-6B5C-4F36-A2E5-002694CA24BF}` |
| Skrót Start Menu | `WuMgr Update Manager.lnk`, target `wumgr.exe` |
| Proces wysyłający | `wumgr-jobs.exe`, jawny AUMID przez SetCurrentProcessExplicitAppUserModelID |
| Protokół | `HKCU\Software\Classes\wumgr-jobs` |
| URI | `wumgr-jobs:history/<workspace-key>/<activation-guid>` |
| Aktywacja | `wumgr.exe --notification-open "%1"`, sprawdzana trasa; receipt `protocol_received` |

`EnsureShortcut` ustawia PKEY_AppUserModel_ID (PID 5, VT_LPWSTR) i ToastActivatorCLSID (PID 26, VT_CLSID), zapisuje skrót i wywołuje SHChangeNotify. `RegisterIdentity` zapisuje CustomActivator, ale w tej metodzie nie tworzy rejestracji serwera COM CLSID. To **punkt do porównania z dokumentacją desktopowych powiadomień**, nie rozpoznana przyczyna awarii; protokołowa aktywacja może mieć inne wymagania niż aktywator COM. Rejestracje są usuwane przez `jobs clear`, dlatego stan badany po cleanup nie odpowiada stanowi przy błędzie.

## 4. Proponowana kolejność samodzielnej diagnostyki

1. Ustawić breakpointy po `RegisterIdentity`, `EnsureShortcut`, `CreateToastNotifier` i na `client.Setting`. Włączyć zatrzymanie na thrown COM/WinRT exception, zapisać pełny stack, typ wyjątku i HRESULT; potwierdzić, że getter jest jedynym źródłem wyjątku. Zachować te same warunki tokena.
2. Przed cleanup sprawdzić rejestrację AUMID, protokół, właściwości skrótu i rozpoznanie przez Shell. Odczytać bieżący stan usług WPN oraz ustawienia powiadomień (bez edycji). Przykładowe odczyty PowerShell:

   ```powershell
   Get-ItemProperty 'HKCU:\Software\Classes\AppUserModelId\WuMgr.Desktop.UpdateManager'
   Get-ItemProperty 'HKCU:\Software\Classes\wumgr-jobs'
   Get-StartApps | Where-Object AppID -eq 'WuMgr.Desktop.UpdateManager'
   Get-Service WpnService,WpnUserService* | Format-Table Name,Status,StartType
   Get-WinEvent -ListLog '*Notification*' -ErrorAction SilentlyContinue |
       Select-Object LogName,IsEnabled,RecordCount
   ```

3. Porównać wymagania AUMID/CLSID dla aplikacji unpackaged z aktualnym kodem: dane HKCU, obecność właściwego wpisu CLSID, relacja procesu GUI do targetu skrótu, świeżość rejestracji. Porównać wywołanie identycznego gettera w izolowanym diagnostycznym hoście pod tym samym kontem; nie uruchamiać z elewacją zamiast standardowego użytkownika. Nie wyciągać wniosków z innego AUMID bez kontroli różnic.
4. Po ustaleniu warunków i poza eksperymentem A/B/A2: jeśli potrzebne, odrębna kontrolowana próba diagnostyczna `Show` pomimo samego błędu odczytu Setting (wyłącznie HRESULT 0x80070490). Nie zamieniać wyjątku na fikcyjne `Enabled`, zapisać go jako nieustalony stan ustawienia. Jeżeli getter zwraca jawne Disabled*, respektować odmowę. Taka próba nie jest gotową poprawką produkcyjną; sukces Show nie dowodzi dostarczenia toastu.
5. Jeżeli nadal brak doręczenia, analizować zdarzenia dostępnych kanałów WPN/Notification z dokładnego okna próby. Nie włączać kanałów, usług, nie resetować bazy powiadomień ani polityk podczas A/B/A2. Porównanie WpnService on/off wymaga później udokumentowanych stanów i odtworzenia konfiguracji; dotychczasowy test nie rozstrzyga zależności.

Przy debugowaniu warto rozdzielić minimalny probe WinRT od skanu WUA, aby nie generować kolejnych skanów podczas badania tego samego gettera. Wyniki takiego probe nie zastępują odbioru harmonogramu i toastu. Wszelkie uruchomienia Windows wykonuje właściciel.

## 5. Odbiór końcowy (po poprawce)

Z katalogu nowego kitu, standardowy zalogowany użytkownik, bez istniejącego zadania/rejestracji innej instancji:

```powershell
.\Invoke-Validation.ps1 -Phase Scheduler -ObserveNotice -Notify on -Apply -TimeoutSeconds 900
```

Wymagania: pending>0, scan exit 0, status `submitted`, rzeczywiście widoczny toast, klik otwierający Jobs właściwego workspace, odpowiadający receipt `protocol_received` i cleanup. `pending=0` to brak okazji. Zachować fazy, HRESULT i wynik skanu niezależnie od wyniku powiadomienia. FIX-12 już PASS — nie powtarzać pełnego odbioru harmonogramu.

## 6. Referencje i dowody

- [Microsoft: desktop toast / AUMID skrótu](https://learn.microsoft.com/en-us/windows/win32/shell/enable-desktop-toast-with-appusermodelid)
- [Microsoft: SetCurrentProcessExplicitAppUserModelID](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-setcurrentprocessexplicitappusermodelid)
- [Microsoft: ToastNotifier.Setting](https://learn.microsoft.com/en-us/uwp/api/windows.ui.notifications.toastnotifier.setting)
- [RETEST.md](https://github.com/iGom/wumgr/blob/aeb44f1f36178d27e17dfc3a8d3944bca7d69dab/build/stage-10/RETEST.md)
- Archiwa wyników Scheduler i workspace Scheduler z 03.12.2026: CRC PASS. Istotne pliki: `manual.json`, `raw/scheduled-job.json`, `raw/wpn-services.json`, `raw/clear-schedule.stdout.json`, `settings.v1.json`, `Jobs/*.json`. Poprzednie trzy próby wg checkpointu r4 i obserwacji właściciela.

Raport nie ustala przyczyny źródłowej, nie zawiera gotowego patcha ani nie potwierdza, że Show z pominięciem gettera działa. Nie wykonano nowych prób Windows, zmian usług/rejestru ani zmian repozytorium. Referencje służą do porównania implementacji; nie stanowią dowodu przyczyny błędu.
