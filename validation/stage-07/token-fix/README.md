# Stage 07 · odczyt tokenu

**Odbiór poprawki na głównym LTSC/ReFS.** Cztery raporty dla e592922 dały 23 PASS, 5 FAIL i 4 oczekujące. Trzy obserwacje TUI/UAC zakończyły się funkcjonalnym PASS. [Pomiary i klasyfikacja ograniczeń](owner-26300.10075/README.md)

## Pierwszy pomiar właściciela

Źródła pierwszego zestawu to `4f4f00150e78cefcedb2b1a75f910665dad77269`. Trzy raporty z buildu 26300.10075, z systemowym ReFS, wskazują ten sam commit i SHA-256 apphosta zgodne z manifestem CI. Właściciel wykonał 20 poleceń w dwóch sesjach i na dwóch kontach. Wszystkie odpowiedzi stdout są identyczne bajtowo. Każda zwraca exit 1, `code=error`, komunikat `Access is denied.` i HRESULT `0x8013150A`, bez pola context. W raportach zachowano cztery przypadki `PENDING_MANUAL_VALIDATION`. Osobne arkusze TUI/UAC zawierają trzy niewykonane obserwacje każdy. [Wyniki i sumy oryginalnych raportów](../owner-26300.10075/summary.json)

| Sesja | Konto w publicznych raportach | Aktywna grupa administratorów według PowerShell | FAIL | Oczekujące w skrypcie |
|---|---|---|---:|---:|
| 2 | A | nie | 6 | 2 |
| 3 | B, zapytanie o A | nie | 7 | 1 |
| 3 | B, zapytanie o A | tak | 7 | 1 |

Błąd wystąpił również w poleceniu `context`, zanim WuMgr zwrócił SID lub typ elewacji. Logi dokumentują skutki wspólnego błędu startu. Do oceny właściwych odczytów WUA/DCAT, rejestracji i provisioningu potrzebny jest poprawiony zestaw. Typy Limited, Full i Default dla tych starych prób pozostają niezmierzone.

## Diagnoza ze źródeł .NET 11.0.0 i Win32

`ManagementSession` pobiera tożsamość przed wykonaniem polecenia. W pierwszym zestawie `SessionIdentity.Read` otwierał uchwyt tylko z `TOKEN_QUERY`. Dla tokenu podstawowego `WindowsPrincipal.IsInRole` żąda duplikatu typu impersonation na poziomie Identification, po czym sprawdza aktywną grupę przez CheckTokenMembership. W wywołaniu DuplicateTokenEx wymagane prawo oryginalnego uchwytu to `TOKEN_DUPLICATE`, a prawa żądane przez .NET dla powstającego duplikatu to `TOKEN_QUERY`. Niepowodzenie wywołania jest opakowane w SecurityException. W archiwach znajduje się HRESULT tego wyjątku zarządzanego, `COR_E_SECURITY` (`0x8013150A`). [SecurityException](https://learn.microsoft.com/en-us/dotnet/api/system.security.securityexception?view=net-11.0) [WindowsPrincipal.cs w .NET 11.0.0](https://github.com/dotnet/runtime/blob/deae2e32bf0e018e09d64597b7c59b62b73bb3ce/src/libraries/System.Security.Principal.Windows/src/System/Security/Principal/WindowsPrincipal.cs#L138-L176) · [DuplicateTokenEx](https://learn.microsoft.com/en-us/windows/win32/api/securitybaseapi/nf-securitybaseapi-duplicatetokenex) · [CheckTokenMembership](https://learn.microsoft.com/en-us/windows/win32/api/securitybaseapi/nf-securitybaseapi-checktokenmembership)

| Odczyt w bieżących projektach | Zweryfikowana ścieżka |
|---|---|
| Inicjalizacja sesji i aktywna grupa administratorów w akcjach lub hookach | Wspólna maska `TokenAccessLevels.Query \| TokenAccessLevels.Duplicate` (0x000A). Oba miejsca korzystają z `WindowsPrincipal.IsInRole(Administrator)`. Grupa deny-only w tokenie filtrowanym nie daje uprawnień administracyjnych. |
| SID sesji WUA, właściciel zadania i `WindowsIdentity.User` | Odczyt TokenUser wymaga Query. Otwierany jest uchwyt z tym prawem. |
| TokenSessionId (12), TokenElevationType (18), TokenElevation (20) | GetTokenInformation czyta 32-bitowe pola tym samym uchwytem co SID sesji. Wszystkie trzy wymagają Query. |
| Ochrona SID i UAC | Inicjator i oczekiwany SID są porównywani z SID rzeczywistego tokenu. Flaga elewacji i aktywna przynależność do grupy są odczytywane oddzielnie. Elewacja nadal wymaga jawnego polecenia. |
| Niezależne odniesienie w skrypcie właściciela | Pierwotne `GetCurrent()` w PowerShell korzysta z MaximumAllowed i we wszystkich trzech raportach odczytało aktywną grupę. Poprawiony skrypt dodatkowo odczytuje typ i flagę elewacji z własnego tokenu PowerShell przez GetTokenInformation, z Query. |

[WindowsIdentity.cs w .NET 11.0.0](https://github.com/dotnet/runtime/blob/deae2e32bf0e018e09d64597b7c59b62b73bb3ce/src/libraries/System.Security.Principal.Windows/src/System/Security/Principal/WindowsIdentity.cs#L343-L361) · [GetTokenInformation](https://learn.microsoft.com/en-us/windows/win32/api/securitybaseapi/nf-securitybaseapi-gettokeninformation)

Test zarządzany przechwytuje żądanie otwarcia uchwytu na ścieżce `SessionIdentity.Read` i sprawdza dokładnie oba prawa. Drugi przypadek sprawdza niezależne flagi dla typu Default. Istniejące regresje obejmują Full, Limited, SYSTEM i różne SID. Rzeczywiste uruchomienie poprawionej wersji ma status `PENDING_MANUAL_VALIDATION`. [Procedura](../../../build/stage-07/MANUAL.md)
