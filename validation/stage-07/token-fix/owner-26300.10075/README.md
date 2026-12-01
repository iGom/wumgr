# Odbiór Stage 07 na LTSC/ReFS

**Późniejszy Focus07 dla źródeł 506a049.** Odczyt pięciu par obu kont uprzywilejowanych i diagnostyka zakresów SYSTEM uzyskały 4 PASS, oba poprawione hosty TUI 2 PASS. Nieudana referencja administratora pozostaje FAIL po błędzie DISM i próbie Windows PowerShell 5.1. Poniższe dane dokumentują wcześniejsze binaria e592922. [Wyniki Focus07 na tym samym LTSC/ReFS](../../../stage-08/owner-26300.10075/README.md)


Cztery raporty właściciela z 1 grudnia dotyczą tego samego zestawu `e59292217eeccc1bd221b77d3b886e4cc2502558`. Trzy hashe plików wykonywalnych w każdym raporcie odpowiadają manifestowi CI. [Pomiary poszczególnych prób i hashe wejść](summary.json) · [Uzupełniony CSV właściciela](interactive.csv)

| Token | PASS | FAIL | PENDING_MANUAL_VALIDATION |
|---|---:|---:|---:|
| StandardUser | 6 | 0 | 2 |
| FilteredAdministrator | 7 | 0 | 1 |
| ElevatedAdministrator | 6 | 2 | 0 |
| SYSTEM | 4 | 3 | 1 |

Właściciel odebrał rozpoznanie czterech tokenów, odczyty dostępne w każdym kontekście i ochronę oczekiwanego SID. Administrator odczytał 107 rejestracji drugiego konta przy zerowej różnicy z referencją. Wszystkie trzy obserwacje interaktywne dały funkcjonalny PASS, łącznie z odmową operacji per-user przy innych poświadczeniach UAC. Białe tło głównego widoku w obu podniesionych oknach pozostaje osobnym defektem. Okna dialogowe były czytelne. [Historia pierwotnej regresji tokenu](../../owner-26300.10075/summary.json)

Pod SYSTEM oba lokalne zapytania CurrentUserOnly zwróciły 0x80240045. Wuerror.h opisuje WU_E_UNSUPPORTED_SEARCHSCOPE jako zakres nieobsługiwany dla danego wyszukania. W obu widokach łącznych zachowano sukces MachineOnly i exit 5. WUA zgłosił 15 ofert maszynowych (12 widocznych w projekcji), a DCAT zero. Brak wyniku per-user ma liczność null. Zakres potwierdzenia obejmuje te zapytania i tę wersję klienta. [Kody WUA](https://learn.microsoft.com/windows/win32/wua_sdk/wua-success-and-error-codes-)

FindUsers wykazał na obu uprzywilejowanych tokenach po 374 rekordy i te same pięć stanów Staged dla S-1-5-18. Poprzedni skrypt interpolował UserSecurityId bez rozpoznania typu, a kryterium pozytywne wymagało zgodności co najmniej jednego wpisu. W obu wykonanych porównaniach liczba wspólnych kluczy wyniosła zero. Archiwa nie zawierają surowego PackageUserInformation referencji. Przyczynę różnicy rozstrzygnie porównanie wszystkich par SID i pełna nazwa z zapisem typu, wartości SID i brakujących rekordów.

WuMgr poprawnie zwrócił te same 11 rodzin provisioned na obu tokenach. Pod SYSTEM porównanie z DISM dało zero różnic. Pod administratorem błąd „Class not registered” powstał w narzędziu referencyjnym po sukcesie WuMgr. Niezależne porównanie w tym kontekście pozostaje otwarte. Pięć historycznych FAIL i cztery niewykonane przypadki pozostają w licznikach. Czytelność podniesionych terminali, dokładna reprezentacja staged i diagnostyka dostawcy referencyjnego mają status `PENDING_MANUAL_VALIDATION`.
