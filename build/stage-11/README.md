# Stage 11 · kompilacja i dystrybucja

Kompiluj z czystego, pełnego checkoutu (historia obejmująca `f0c4dc9`). Wymagane są Windows 11 x64, Git, PowerShell 7.4+, Python 3.11+ i stabilny .NET SDK 11.0.1xx zgodny z `global.json`. Pliki lock i obie biblioteki interop z `interop/provenance.json` pochodzą z repozytorium. Restore pobiera zależności NuGet oraz przypięty targeting pack Windows SDK. Szczegóły konfiguracji, C# 15, wersję minimalną 26100 i CA1416 opisuje [architektura](../../ARCHITECTURE.md).

```powershell
.\build\stage-11\Build.ps1 -OutputDirectory artifacts/stage-11
```

Katalog wyjściowy musi być nowy albo pusty. Skrypt weryfikuje SHA-256 interop i parsuje skrypt właściciela. Testy formatu ZIP używają plików syntetycznych. Dla wejść aplikacji i zestawu jednostkowego zgodnych z `f0c4dc9` skrypt wskazuje [poprzednie 128/128](../../validation/stage-10/remediation/ci-ltsc-r2.json). Po zmianie wejść buduje i wykonuje jawnie `WuMgr.UnitTests.dll`. Pełna historia umożliwia porównanie obu drzew w Git.

Każdy wariant ma własny locked restore i publikację `WuMgr.Cli.csproj` w konfiguracji Release, `win-x64`. Kontrola statyczna sprawdza subsystem obu hostów, architekturę pięciu komponentów, odwołania zarządzane, interop oraz obecność runtime zależną od wariantu. Wewnętrzne ZIP zawierają program, przewodniki i licencje. `build.json` zawiera SHA źródeł i SHA-256 każdego pliku poza samym manifestem. Pakowarka odczytuje wszystkie wpisy do końca, sprawdza CRC, ponownie porównuje zawartość z manifestem i wylicza SHA-256 gotowego ZIP.

| Katalog | Artefakt Actions | Zawartość |
|---|---|---|
| `distribution` | `WuMgr-win-x64` | Oba ZIP, `SHA256SUMS.txt`, `OWNER.md` i `Confirm-Portable.ps1` |
| `evidence` | `stage11-evidence` | Logi buildów, dowód jednostkowy, raporty PE, manifesty, skróty, liczby wpisów i rozmiary |
| `staging` | lokalny | Pliki użyte do utworzenia archiwów |

Workflow budujący ma uprawnienia odczytu. Sumy wewnętrznych ZIP są w podsumowaniu zadania i w raporcie. Digest zewnętrznego artefaktu obejmuje również instrukcje odbioru. Potwierdzenie startu odbywa się na stanowisku właściciela. [Workflow](../../.github/workflows/stage-11-windows.yml) · [Procedura właściciela](OWNER.md) · [Zgodność](../../COMPATIBILITY.md)

## Promocja odebranych archiwów

Po odbiorze konkretnego przebiegu przez właściciela można oznaczyć dokładny commit budujący istniejącym lub nowym tagiem `vX.Y.Z`. Tag powinien wskazywać źródła z obu manifestów. Osobny workflow jest ręczny. Do wywołania przez GitHub Actions wymaga obecności definicji na domyślnej gałęzi `master` i wyboru tej gałęzi przy uruchomieniu.

Parametry `run_id`, `source` (pełne SHA), `tag` i `accepted` wiążą dowody z decyzją właściciela. Źródłem są zakończone sukcesem przebiegi push Windows z `feature/stage-11` lub `master` w tym repozytorium. Przepływ rozpoznaje tagi lekkie i adnotowane. W trakcie promocji pobiera z wybranego przebiegu dowody i gotowe bajty do wysłania jako zasoby Release. Obliczone skróty porównuje z dwoma raportami oraz obiema kopiami `SHA256SUMS.txt`. Wymagane są zachowane artefakty Actions.

Wynik to szkic z dwoma oryginalnymi archiwami, plikiem sum, zakresem wsparcia, znanymi ograniczeniami i linkami do dokładnych źródeł. Publikację stabilnego wydania zatwierdza właściciel. [Workflow tworzenia szkicu](../../.github/workflows/stage-11-release.yml)
