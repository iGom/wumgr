# Stage 11 · pierwszy build przenośny · 17 grudnia 2026

[Źródła 0a391e331865c39b1df3718443ab0359707fb953](https://github.com/iGom/wumgr/commit/0a391e331865c39b1df3718443ab0359707fb953) · [Windows CI 50095580556](https://github.com/iGom/wumgr/actions/runs/50095580556) · [Dwa pakiety i próba startu](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135806880) · [Dowody CI](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135841881)

## Wynik CI

Przebieg push na `feature/stage-11` zakończył się sukcesem w pierwszej próbie. Windows 2025, SDK 11.0.101, Release, win-x64, locked restore dla obu układów. Logi restore i publish są wolne od ostrzeżeń. Obie biblioteki interop odpowiadają sumom z repozytorium. Parser PowerShell przyjął skrypt odbioru.

| Wariant | Bajty ZIP | Pliki + build.json | SHA-256 wewnętrznego ZIP |
|---|---:|---:|---|
| [Framework-dependent](manifest-framework-dependent.json) | 10 546 402 | 45 + 1 | `919282c5ec0b36d902e2e35d99a636c336b355eaf283f1c4349c2dad57443f4f` |
| [Self-contained](manifest-self-contained.json) | 49 196 925 | 240 + 1 | `8e2483095d8ee1f17aa1881551fdcdb847e6954fd94b2a767882515e31a60125` |

Oba raporty potwierdzają CRC wszystkich wpisów, zgodność zbioru plików i SHA-256 z manifestem, zgodność konfiguracji runtime oraz statyczną analizę pięciu komponentów AMD64. Są to `wumgr.exe` (WindowsCui), `wumgr-jobs.exe` (WindowsGui), `wumgr.dll`, `WuMgr.Core.dll` i `WuMgr.Tui.dll`. Repozytorium zachowuje oba manifesty, wyniki inspekcji, identyfikator zadania, skróty artefaktów zewnętrznych oraz daty wygaśnięcia. [Szczegóły](results.json)

**Nowe testy jednostkowe 7/7 PASS**. Przypadki pokrywają warianty runtime, brak hosta zadań, obecność hosta diagnostycznego, błędną identyfikację źródeł, kolizję nazw Windows, uszkodzenie CRC i zmianę danych przy prawidłowym CRC. Próby dotyczyły syntetycznych plików testowych.

**Wcześniejszy zestaw C# 128/128**. Git potwierdził brak zmian wejść aplikacji i zestawu jednostkowego względem `f0c4dc9`. CI wykorzystało wcześniejszy wynik. [Przebieg 48734521947](https://github.com/iGom/wumgr/actions/runs/48734521947) · [Odbiór Stage 10](../stage-10/FINAL.md)

## Odbiór przez właściciela

Dla `11-launch-self-contained` i `11-launch-framework-dependent` obowiązuje `PENDING_MANUAL_VALIDATION`. Próby dotyczą uruchomienia nowych układów dystrybucji na głównym kliencie LTSC x64 z systemowym ReFS. Wynik powinien wskazać rzeczywisty build i konto. Z katalogu dystrybucji po porównaniu obu SHA-256 z tabelą uruchom w PowerShell 7.4+ jako zwykły użytkownik

```powershell
.\Confirm-Portable.ps1 -Source '0a391e331865c39b1df3718443ab0359707fb953'
```

Sprawdź Overview i zakończ przez F10 dla każdego wariantu. Dowody do przekazania to `results-11-*\*.result.json`. [Procedura i wariant bez systemowego runtime](../../build/stage-11/OWNER.md)

Odbiór startu i decyzja o oznaczeniu wersji pozostają przed wydaniem stabilnym. Workflow promocji przygotowuje szkic z oryginalnych archiwów po jawnej akceptacji. YAML i trzy bloki skryptów sprawdzono statycznie. Uruchomienie promocji pozostaje odłożone do wydania. [Zasady tworzenia szkicu](../../build/stage-11/README.md)
