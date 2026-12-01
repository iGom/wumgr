# Stage 10 · wyniki kompilacji i odbiór

Lokalny locked restore użył SDK 11.0.100, kompilacja Release x64 z analizatorami zakończyła się bez ostrzeżeń i błędów. Przenośny zestaw uruchomił 100 przypadków. Sześć z nich kończy proces **testu jednostkowego** z plikowym dostawcą testowym i sprawdza odzyskanie z dysku w nowym kontekście. Próby Windows z prawdziwym LocalGPO, WUA, AppX, SCM i terminalem są przypisane właścicielowi. Status każdej nowej integracji to `PENDING_MANUAL_VALIDATION`.

Windows CI publikuje jeden pakiet właściciela i osobne małe dowody. Raport obejmuje zestaw jednostkowy, PE/AMD64 produkcji i sondy, zależności, kontrolę granic hostów, parser PowerShell, listę plików, CRC każdego wpisu oraz SHA-256 wewnętrznego ZIP. [Próby i oczekiwane wyniki](../../build/stage-10/MANUAL.md) · [Definicje scenariuszy](../../build/stage-10/scenarios.json) · [Częściowy odbiór Stage 09](../stage-09/owner-26300.10075/README.md)
