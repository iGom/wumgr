# Częściowy odbiór na LTSC/ReFS 26300.10075

W pięciu archiwach źródła i cztery hashe plików odpowiadają zestawowi `506a0492dfe051e2fdb18898f2a5437ee10497b1`. Zapisano oryginalne wyniki każdego przebiegu, wynik zbiorczy uwzględniający dostępne późniejsze próby oraz uzupełniony arkusz właściciela. [Dane i sumy](summary.json) · [Obserwacje](observations.csv)

| Zestaw | PASS | FAIL | PENDING_MANUAL_VALIDATION |
|---|---:|---:|---:|
| Stage 07 Focus07 | 4 | 1 | 0 |
| Stage 07 czytelność po elewacji | 2 | 0 | 0 |
| Stage 08 skrypt, po zestawieniu różnych rewizji i prób | 5 | 1 | 5 |
| Stage 08 interaktywny | 4 | 0 | 2 |

**Stage 07.** W obu uprzywilejowanych kontekstach pięć par SID i pełna nazwa odpowiada całej referencji. PowerShell 7.7.0 zwraca obiekt AppxUserSecurityId z właściwym SID w polu `.Sid`. Dawne interpolowanie całego obiektu wyjaśnia wcześniejsze FAIL. Pod SYSTEM w obu skanach MachineOnly zwrócił sukces (WUA 15, DCAT 0), a CurrentUserOnly exit 4, `unsupported_search_scope`, 0x80240045 i liczność null. Obie operacje łączone mają exit 5. Pod administratorem WuMgr zwrócił 11 rodzin. Referencja DISM zgłosiła 0x80040154 w pwsh, a Windows PowerShell 5.1 zakończył się kodem 1 bez JSON. Porównanie referencyjne pozostaje FAIL. Wcześniejsze potwierdzenie 11 rodzin pod SYSTEM zachowuje PASS. Właściciel potwierdził czytelne podniesione okno w Windows Terminal i conhost.

**Transfer.** R1 39.119.20001.0 zniknął z lokalnego katalogu XboxTest. Pierwszy skrypt zarejestrował dwa FAIL przy `identity_missing` jeszcze przed transferem i eksportem. Te wiersze zachowano w historii. Dla dostępnego liścia 39.118.30001.0 wymuszony transfer dał dwukrotnie orcSucceeded i HRESULT 0, flagę cache false → true, dwa zasoby, ukryte podpisane URL i brak restartu. Instalacja nie była częścią operacji. Renew zwrócił `new_signed_resource`. Właściciel potwierdził natywne przedłużenie podpisu VCLibs podczas wymuszonego downloadu w TUI. Klasyfikacja `extended_expiry` przez komendę Renew pozostaje otwarta.

**Eksport i weryfikacja.** CopyFromCache dostępnego liścia zwrócił 0x80070005 na XboxTest. Właściciel odtworzył to bezpośrednio w COM dla dwóch katalogów. Dokładna przyczyna odmowy pozostaje nieustalona. Raport R1 dokumentuje udany eksport innego liścia na tym koncie. Odrębny test wcześniej odzyskanego oryginału R1 zwrócił 205431552 B, oczekiwany SHA-256, 106 wpisów ZIP, 102 pakiety, podpis i wewnętrzny BlockMap, 6270 bloków zewnętrznych, WinVerifyTrust 0 i pustą listę błędów. Próba z błędnym digestem prawidłowo odmówiła weryfikacji.

**TUI i przerwania.** Potwierdzono wybór dwóch liści, plan, transfery, anulowanie pierwszej pozycji (130, orcAborted, 0x8024000B), ponowienie, wynik mieszany 0/4 → 5 oraz odmowę operacji równoległej z kodem 6. Pole tekstowe dialogu PFN przetwarza wklejony tekst, ale jego obszar edycji jest nieczytelny. Zrzut z prywatnym SID identyfikuje suma w raporcie.

**Pozostało `PENDING_MANUAL_VALIDATION`.** Metadane R1 po transferze, download bez force, pomiar `extended_expiry` w Renew, udany eksport z bieżącej aplikacji, ponowienie i konflikt archiwum, instalacja przez WUA i wdrożenie lokalne z zależnościami, zachowanie wcześniej zakończonej pozycji przy anulowaniu, awaria usługi oraz brak miejsca. Wiersz PASS o zajętości potwierdza wyłącznie blokadę równoległego transferu.
