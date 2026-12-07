# Odbiór a04e166 z 7 grudnia 2026

Właściciel zakończył sesję na źródłach `a04e166d676aa5a506af7b72c5323b369613ebb8`. Raport r5 ma SHA-256 `066b77bf7bb2267b2e98cfb02288ae7677eaa25f45b21790b682f2f5f5a2a6f0`. Pomiary obejmują LTSC z systemowym ReFS oraz Enterprise N na NTFS, PowerShell 7.7.0. Enterprise N przeszło po restarcie z 26300.10075 na 26300.9974. Stan po ponownej instalacji aktualizacji nie został zmierzony. [Tożsamość kitu, manifest i SHA-256 wewnętrznego ZIP](ci-r6.json)

| Próba | Platforma i kontekst | Oczekiwanie i wynik | Dowód właściciela |
|---|---|---|---|
| FIX-07 / FIX-17 | LTSC 26300.10075, StandardUser, Canary 3001.27.3381.0 | F2 działa. Brak F3, Ctrl+F3 i zakresów Shift w TUI. Formalnie PENDING / FAIL. OWNER DEFERRED. | HostInput 074746, host-input-summary.json |
| FIX-07 / FIX-17 | ten sam LTSC, conhost | Sort i wybór kolumny działają, chooserOpened=1. FIX-07 formalnie PENDING. Oba zakresy myszy działają, FIX-17 PASS. Odziedziczony WT_SESSION zakłóca etykietę hosta. | HostInput 075336 |
| Interaction | LTSC, conhost | Ręczny FAIL paska poleceń. Skan z F6 działa, brak bezpośredniego przycisku. Dwuklik wyświetla JSON, lista trybów AU działa, bieżący tryb null przy AUOptions=2. Pełna macierz odroczona. | zrzuty 080358–081558, raport §3 |
| CU-01 | LTSC 26300.10075, StandardUser | Odczyt i replay bez zmiany cache PASS. Brak bieżącej niezainstalowanej oferty. 11 rodzin Unknown, 19 pustych odpowiedzi FE3, 0/27 dokładnych liści. | CatalogUpdates-01 083915 |
| CU-02A / FIX-19 | LTSC, ten sam profil i kategorie | HTTP 200 w A i B. Z pustymi listami brak plików, wynik 0/5. Z 56 i 556 ID Terminal 3/3 i Runtime2 2/2. Diagnostyka PASS, historyczny resolver FAIL. Formalny CatalogUpdates wymaga nowej oferty i niezależnego pomiaru. | CatalogUpdates-02 094446, XML i summary A/B |
| 10-stall | Enterprise N 26300.10075, FilteredAdministrator | 45 402 ms, zero bajtów, exit 1 download_no_progress, abort requested, End/CleanUp confirmed. Oba HRESULT 0x8024000B, zewnętrzny watchdog wyłączony z przebiegu. PASS. | Failure 100937, manual.json |
| 10-network | ten sam system i kontekst | Po wznowieniu sieci transfer zakończony, 433146557 bajtów, exit 0, oba HRESULT 0. Historyczna para błędów nie wystąpiła. Formalny PENDING zachowany. Właściciel odebrał i zamknął cały FIX-10. | Failure 102017, manual.json |
| 10-uninstall .NET | Enterprise N 26300.10075, ElevatedAdministrator | KB5137006, dokładna 10.0.10009.1. DISM HRESULT 0, brak restartu, niezależnie potwierdzona nieobecność pakietu, odświeżone WUA. PASS / CLOSED. | CBS-uninstall 102857, receipt SHA-256 d0b93988617eb447e59bdcbdfeffccdaee19ad95c4f830ca8c7ed34ce49b1aa6 |
| FIX-20 / LCU | ten sam system i kontekst | Natywne pola wskazywały KB5132057, UpdateAgentLCU, Installed, Applicable i MumX/ESD. WuMgr utracił te pola przy braku klasycznego MUM i odmówił już w dry-run. FAIL. | CBS-lcu-preflight 103941, rollup-details.json |
| Natywny rollback LCU | Enterprise N, ElevatedAdministrator, NTFS | DISM.exe exit 3010, 59 stanów pending. Po restarcie 26300.9974, brak celu i stanów pending, poprzedni RollupFix wrócił do Installed. REFERENCE PASS / CLOSED. Formalne WuMgr CbsAfter wymaga oryginalnego receipt produktu. | CBS-lcu-native-before 104922 i after 110449, receipt SHA-256 126cef7aaf1d913520535edcfadc549021acc584c96ca388cef15828a00676fb |

FIX-01/13/18 pozostają zamknięte. Historyczna macierz 42 przypadków pozostaje na poziomie 38 PASS, 2 FAIL i 2 PENDING. Reserved Storage 7/7 i CatalogCompare 8/8 pozostają odebrane. 10-effect ma **OWNER HOLD**. Stage 10 pozostaje otwarty. Ręczne dodanie workspace po sporządzeniu sumy zmienia hash kontenera ZIP. Raport źródłowy w §17 zachowuje obie sumy oraz wyniki kontroli wpisów.

Suma receipt .NET w §12 raportu r5 zawiera dodatkowy znak. Powyżej podano pełne 64 cyfry uzyskane z oryginalnego stdout oraz receipt-info.json. Wynik operacji pozostaje PASS.
