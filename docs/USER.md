# WuMgr · przewodnik użytkownika

WuMgr używa Windows Update Agent, DCAT i PackageManager. Obsługiwany system to Windows 11 x64 od 24H2 (26100), w tym IoT Enterprise LTSC 2024 z ReFS, bez Microsoft Store i Store Purchase App. Dostępność ofert zależy od usług systemu, katalogu, konta i polityk.

## Wybór archiwum

| ZIP | Kiedy wybrać |
|---|---|
| `WuMgr-win-x64-self-contained.zip` | Własny runtime .NET 11 obok aplikacji. Aktualizuj cały zestaw wraz z poprawkami runtime. |
| `WuMgr-win-x64-framework-dependent.zip` | Mniejszy pakiet dla komputera z zainstalowanym .NET Runtime 11 x64. Aktualizacje runtime są wspólne dla aplikacji. |

Porównaj SHA-256 wybranego wewnętrznego ZIP z raportem CI. Wybierz osobny katalog dla każdego wariantu. W katalogu głównym `build.json` identyfikuje źródło i zawiera listę plików z SHA-256. Do aplikacji należą oba hosty w `app`. `wumgr-jobs.exe` uruchamia Harmonogram zadań. Po przeniesieniu zestawu sprawdź ścieżkę skonfigurowanego zadania.

```powershell
.\app\wumgr.exe
```

W terminalu bez argumentów otwiera się TUI. Polecenia z argumentami obsługuje CLI. Oba interfejsy używają tego samego backendu i workspace. Domyślnie dane użytkownika trafiają do `%LOCALAPPDATA%\WuMgr`. Dla osobnej sesji ustaw `WUMGR_WORKSPACE`, a w CLI możesz podać `--workspace KATALOG`. Przy odtwarzaniu zmian użyj właściwego konta i zachowaj historię.

## Praca w terminalu

| Cel | Klawiatura |
|---|---|
| Pomoc, wybór sekcji, zmiana fokusu | F1, F2, Tab / Shift+Tab |
| Filtr, kierunek sortowania, kolumna, grupowanie | Ctrl+F, F3, Ctrl+F3, Ctrl+G |
| Źródło lub widok aplikacji, odświeżenie | F4, F5 |
| Wybór wiersza, zakres, zaznacz widoczne, wyczyść | Spacja, Shift+↑/↓, Ctrl+A, Ctrl+D |
| Szczegóły, kopiowanie ID, kopiowanie tabeli | Enter, Ctrl+C w tabeli, F7 |
| Operacje, ostatni wynik, anulowanie, wyjście | F6, F8, F9, F10 |

1. W **Overview** sprawdź rolę i SID. W **Windows Updates** lub **Drivers** wybierz źródło i odśwież listę. **Installed**, **Hidden** i **History** pomagają porównać stan oferty z wcześniejszymi operacjami.
2. W **Applications** wybierz przez F4 inwentarz, aktualizacje lub graf DCAT. Enter pokaże szczegóły bieżącej rewizji. Stan instalacji dla konta wymaga rejestracji pakietu Main. Samo umieszczenie pakietu w stagingu może wystąpić już podczas pobierania.
3. Zaznacz pozycje, w F6 sprawdź plan, zakres konta, wersję i zależności. Przed potwierdzeniem sprawdź, czy działasz na liściu Content (plik), czy na korzeniu Install (instalacja). F9 może przerwać bieżącą operację. F8 pokazuje też wcześniej ukończone pozycje.
4. W **Policies** rozróżnij ukrycie rewizji, globalne automatyczne aktualizacje aplikacji i blokadę jednej rodziny PFN. Przed zapisem sprawdź dostawcę i stan początkowy. W historii znajdziesz identyfikator do przywrócenia. Gdy wykryto konflikt, porównaj aktualny stan z dziennikiem. Przywracaj zmiany w odwrotnej kolejności.
5. W **Settings** sprawdź ustawienia i akcje w tle. Zadania użytkownika działają niezależnie od otwartego TUI. Osobna sesja administratora zachowuje informację o SID inicjatora. Zmiana konta ogranicza operacje per-user. Wybierz pierwotne konto do operacji na jego pakietach.

## Ograniczenia i diagnostyka

- Dla SYSTEM zakres CurrentUserOnly może zwrócić `0x80240045`. Sprawdź wynik MachineOnly i pola zakresów w JSON.
- Eksport z cache może zwrócić `0x80070005` mimo utworzenia katalogu stagingowego. Sprawdź fazę, tożsamość, rewizję, konto i cache. Wcześniejsze udane pobranie potwierdza sam transfer.
- Jeśli aplikacja była używana podczas aktualizacji, sprawdź później `apps install-status` w tym samym workspace. Porównaj wersję rzeczywiście zarejestrowaną po aktywacji lub restarcie.
- W Stage 10 pozostały dwie obserwacje zależne od żywej oferty. Są to `exact_fe3` i rzeczywista odmowa `stale_metadata` na wygasłym korzeniu Pending. Obie mają status `PENDING_MANUAL_VALIDATION`.
- Do zgłoszenia dołącz identyfikator źródeł z `build.json`, wariant, build Windows, rolę, rodzaj woluminu, kod wyjścia i oczyszczony wynik. Podpisane URL i pełne identyfikatory użytkowników zachowaj lokalnie.

[CLI Reference](CLI.md)
