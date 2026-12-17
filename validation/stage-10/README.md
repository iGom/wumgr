# Stage 10 · wyniki kompilacji i odbiór

**Dokument historyczny.** Rozliczenie z 17 grudnia obejmuje retesty na LTSC i Enterprise N. Pozostały dwa przypadki zależne od dostępności oferty. [Końcowy wynik Stage 10](FINAL.md)

Aktualną macierz, wyniki właściciela i poprawki po r4 zestawiono w [raporcie implementacji](remediation/README.md). [Macierz r4](remediation/owner-r4.csv) · [Ukierunkowana walidacja](../../build/stage-10/RETEST.md)

Lokalny locked restore użył SDK 11.0.100, kompilacja Release x64 z analizatorami zakończyła się bez ostrzeżeń i błędów. Przenośny zestaw uruchomił 100 przypadków. Sześć z nich kończy proces **testu jednostkowego** z plikowym dostawcą testowym i sprawdza odzyskanie z dysku w nowym kontekście. Próby Windows z prawdziwym LocalGPO, WUA, AppX, SCM i terminalem są przypisane właścicielowi. Status każdej nowej integracji to `PENDING_MANUAL_VALIDATION`.

Windows CI publikuje jeden pakiet właściciela i osobne małe dowody. Raport obejmuje zestaw jednostkowy, PE/AMD64 produkcji i sondy, zależności, kontrolę granic hostów, parser PowerShell, listę plików, CRC każdego wpisu oraz SHA-256 wewnętrznego ZIP. [Próby i oczekiwane wyniki](../../build/stage-10/MANUAL.md) · [Definicje scenariuszy](../../build/stage-10/scenarios.json) · [Częściowy odbiór Stage 09](../stage-09/owner-26300.10075/README.md)

## Pierwszy opublikowany pakiet · zapis historyczny

| Pomiar | Wynik |
|---|---|
| Źródła | [aee06dd40579a7327262364909faaf4167614559](https://github.com/iGom/wumgr/commit/aee06dd40579a7327262364909faaf4167614559) |
| Windows CI | **SUCCESS**, Release x64 na SDK 11.0.100, 0 ostrzeżeń i 0 błędów, **100/100 PASS**. [Przebieg](https://github.com/iGom/wumgr/actions/runs/46672539078) · [Lista testów](ci-unit-tests.txt) |
| ZIP wewnętrzny | `WuMgr-Stage10-win-x64.zip`, 49423605 B, SHA-256 `65f5dec816ee3cc090343ee6ec6d2e50da7e85fdd7b6434164b4bcd197420edf`. [Pakiet właściciela](https://github.com/iGom/wumgr/actions/runs/46672539078/artifacts/15501901089) |
| Kontrole statyczne | 248 wpisów zgodnych z CRC i SHA-256 manifestu, sześć obrazów AMD64. [Mały artefakt CI](https://github.com/iGom/wumgr/actions/runs/46672539078/artifacts/15502180432) · [Raport i metadane Actions](results.json) |
| Walidacja Windows na źródłach Stage 10 | 42 zdefiniowane scenariusze, w tym opcjonalne odzyskanie markera. Pomiary właściciela oczekują. [Rejestr odbioru](owner-matrix.csv) |
