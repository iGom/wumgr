# Stage 10 · odbiór LTSC do próby 07D

Pomiary właściciela zakończone 10 grudnia 2026 o 20:31:54 UTC dotyczą źródła `981c27de7ead45accacd5ec57c4c07abb7a1fcbb`. Windows 11 IoT Enterprise LTSC x64, build 26300.10248, systemowy ReFS, StandardUser, PS 7.7.1. Niezależne odczyty WinRT właściciel wykonał w Windows PowerShell 5.1.26100.10248. SHA-256 raportu r2 wynosi `cef7f1f9f4bc46d2c4a8106e45e573af7dbe1f066d0d241dc5f7aa72289e8f2b`. [Build i integralność](ci-981c27d.json)

| Próba | Wynik na 981c27d |
|---|---|
| WUA systemowe | Według właściciela trzy instalacje i restart zakończone pomyślnie. Defender był już aktualny. |
| 01–02 conhost | HostInput PASS dla F2/F3/Ctrl+F3, Interaction 4/4 PASS dla paska, menu wiersza, DISM 740 i glifów. MouseRange poza pomiarem. Akcje dokładnego korzenia w TUI pozostają otwarte. |
| 03A–C | Pierwszy skan bez oferty Main, scenariusz PENDING. 19 korzeni, 68 węzłów, 64 krawędzie, 90 rejestracji. Według raportu 28/28 zapytań FE3, 204 rekordy rewizji, 65 par identity/SHA, osiem zweryfikowanych plików, 1 380 243 813 B. Trzy przygotowane aplikacje rozpoznane. |
| 03D–F projekcja | CatalogVariants PASS dla Dolby Access i Terminal. App Installer Full ma funkcjonalne potwierdzenie main 1.30.310.0 → 1.30.320.0, trybu Full oraz trzech dry-runów. Formalny FAIL wywołania WinRT przez PS7 i brak receipt projekcji zachowane. |
| 04 Dolby | Przygotowanie zmieniło cache i zachowało rejestrację. Próba po TTL została wstrzymana. Po odświeżeniu instalacja, VariantAfter i stan installed PASS dla 3.27.12250.0. |
| 05 Terminal | Prepare PASS. Otwarte okno, item FAIL 0x80073D02, następnie registration_pending. Po aktywacji o 20:02:21 dokładny root installed, Main 1.25.3131.0, oba pending false, nadal jedna próba. installed_deferred i niezależny VariantAfter PASS. |
| 06 App Installer Full | Pierwsze wywołanie zwróciło orcSucceeded dla całości i pozycji, HRESULT 0, cached=true, installed=false i stary Main. Wynik WuMgr partial/5, próba instalacji FAIL. Według właściciela ponowne wymuszone przygotowanie zgłosiło 0 B i 66 callbacków, po czym docelowe Bundle i Main były staged. Druga instalacja i niezależny odczyt Full 1.30.320.0 PASS. Źródło lokalnych bajtów nieustalone. |
| 07 App Installer Stub | Wybrano 1.30.309.0 → 1.30.319.0, native_preference_stub, exact_display_and_fe3. Właściciel potwierdził plany i wymuszone przygotowanie. Instalacja FAIL, exit 4 offer_changed, nativeJobStarted=false. Formalny PASS odczytu statusu i stan registration_unknown dotyczą nadal starej pary Full. |
| exact_fe3 | Nadal PENDING_MANUAL_VALIDATION dla rzeczywistej oferty i tej wersji WuMgr. |

Dla Full i Stub WUA oferował ten sam korzeń `2ac7cd4c-fa05-422e-9811-da1b3f9457df/1` i liść `cd30030d-3ae4-4ee7-9d2c-07c37c5fa21e/1`. Skrót grafu `48a1e48e9b0a110cd14037d1b245723f2d6b823f4edc76467798ec657f2a02f0`. Dziennik z dwiema wcześniejszymi próbami Full nadal wskazywał 310 → 320 po instalacji starszego Stub 309. Guard zatrzymał operację przed uruchomieniem WUA.

## Pochodzenie dowodów

Poniższe archiwa odczytano dla tej zmiany. Sprawdzono CRC i SHA-256 względem raportu. Pełny SID, katalogi użytkownika i surowe archiwa nie są częścią repozytorium.

| Zakres / końcówka nazwy ZIP | SHA-256 |
|---|---|
| 03D CatalogVariants 153328-555-6eb7da | `9c1879b9006f107b2192990dba31324c2994412ea628e98686bfecfd27af2e26` |
| 04 TTL CatalogInstallRoot 194322-670-8825a5 | `1926c4529e29980006faac0a3e329161d72ebe0238be0d41d4f734a76373655b` |
| 06 Full CatalogInstallRoot 200727-181-38d9c3 | `038dabc04af07028be8fcd1723070333f64d296c6465951d8a4d888a0e820619` |
| 07 CatalogVariants 202642-604-afcf54 | `4ef38420fc5e48a2601465b2acdd1238ab7382d18ca90cb286e966a13080e01f`; skan bez przekazanej referencji, formalnie PENDING |
| 07 Stub CatalogInstallRoot 203058-604-206929 | `7a2ad3857cfd9c2785a4bef51d5a6463006a12cacd7b16e357d7a06a766f4d8c` |
| 07 DeferredStatus 203115-862-699c32 | `12a9eeb0befb30d20b3b43de33593cd841f89b3cb57b8f7691ebfa4a7f89d2e8` |

Pozostałe pomiary przypisano do raportu właściciela. Odczyty konsolowe PS5.1, wymuszone przygotowania i AllUsers zostały opisane jako takie. Dawne błędy, także pierwsza niepotwierdzona instalacja Full, zachowują swoje wyniki.
