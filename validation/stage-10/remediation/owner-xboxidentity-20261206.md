# Xbox Identity Provider · zewnętrzna próba referencyjna

6 grudnia 2026 właściciel zarejestrował 12 węzłów WUA z początkowym IsDownloaded=false. W 21 pakietach FE3 znalazło się pięć zgodnych rewizji. Dla produktu 9WZDNCRD1HKW dokładny liść d818c45d-8314-4554-975c-2e1658135671/1 wskazuje bundle 12.130.16001.0 i dołączony Main x64 tej samej wersji. Lokalna wersja Main i Bundle wynosiła 12.130.2510.6003. W tym katalogu są też numery 2017.x, więc numerycznie największa wersja katalogowa wskazałaby inny plik.

W obu osobnych plikach Download/Resources zapisano historyczny exit 2 (invalid_arguments). W transkrypcie późniejsza próba z pełną tożsamością wykazała CurrentUserOnly i FilteredAdministrator. Odczyt przed transferem zwrócił cached=false i zero zasobów. Zwykły download bez force dał orcSucceeded/HRESULT 0 dla operacji i pozycji, cachedAfter=true, installedAfter=false, dwa zasoby, bez restartu. Po pobraniu natywny odczyt potwierdził dwa zasoby i niezmienioną wersję lokalną. Jest to pomiar referencyjny oraz wynik wcześniejszego klienta, przed odbiorem nowego apps updates.

Publiczne fixture zachowują rewizje i krawędzie. W pliku UpdateProbe nie ma pola IsHidden ani FE3 NumericId. Test nie przypisuje tym polom obserwowanych wartości. Brak dwóch dopasowań zależności w FE3 pozostaje widoczny.

| Plik właściciela | SHA-256 |
|---|---|
| XboxIdentity-DisplayCatalog.json | `9815e9aae0de60847db9be5302ebc46c4f827218fb831352608a3ee2d7d20fcc` |
| XboxIdentity-Download.json | `2dbc5fb2c26eea520ca518c3ccadfcd51fe1b867da64289c7f3d3b7734ef381d` |
| XboxIdentity-Resources.json | `2dbc5fb2c26eea520ca518c3ccadfcd51fe1b867da64289c7f3d3b7734ef381d` |
| XboxIdentity-UpdateProbe.json | `806c032074a2155e013d526b0ca26609d8b3bb9041ae69767fc18d202b6e5157` |
| Pasted text(20261206-222054).txt | `6d31cc1a85d7669f47a9f439ce197cd12812ab49c15ab52ccc86ced69312025a` |
