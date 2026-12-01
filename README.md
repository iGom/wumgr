# WuMgr

## Windows terminal edition

This branch builds the x64 terminal edition for Windows 11 24H2 / LTSC 2024 and later supported builds. Launch `app\wumgr.exe` to open the keyboard-driven terminal interface. Arguments select the CLI. Both use the native WuMgr backend. The primary deployment has a ReFS system volume and runs without Microsoft Store or Store Purchase App.

```powershell
.\app\wumgr.exe
.\app\wumgr.exe sources list --json
.\app\wumgr.exe drivers list --cached --sort available --desc
.\app\wumgr.exe context --json
.\app\wumgr.exe updates search --local --scope both --json
.\app\wumgr.exe apps users --json
.\app\wumgr.exe apps list --json
.\app\wumgr.exe apps search --local --product-id 9MWPM2CQNLHN --json
```

[Stage 09 policies, rollback and A/B/A procedure](build/stage-09/MANUAL.md) · [Stage 08 commands, export and owner kit](build/stage-08/MANUAL.md) · [Commands and keyboard controls](build/stage-06/CLI.md) · [Stage 07 scopes, package states and owner procedure](build/stage-07/MANUAL.md) · [Build checkpoints and binaries](RESUME.md) · [Compatibility and measured results](COMPATIBILITY.md)

GitHub Actions publishes the self-contained win-x64 kit and a small verification report. The report records the source commit, SHA-256 of the inner ZIP, file manifest, ZIP CRC checks and static PE inspection. [Stage 09 win-x64 kit](https://github.com/iGom/wumgr/actions/runs/46645121475/artifacts/15487491924) · [CI verification and inner ZIP SHA-256](validation/stage-09/results.json) · [Stage 08 owner results](validation/stage-08/owner-26300.10075/README.md) · [Checkpoints and owner results](RESUME.md)

To build the same kit locally, run the following from the repository root with PowerShell 7, .NET SDK 11.0.100 and Python 3.11 or later on Windows x64.

```powershell
.\build\stage-09\Build.ps1 -OutputDirectory artifacts/stage-09
```

## Original WuMgr

WuMgr (Update Manager for Windows) is a tool to manage updates of Microsoft products on the Windows operating system.
It uses the ["Windows Update Agent API"](https://docs.microsoft.com/en-us/windows/win32/wua_sdk/portal-client) to identify as well as download and install missing updates.
It allows the user fine control of updates on modern (Windows 10) operating system versions, comparable to what windows 7 and 8.1 offered.

This tool is inspired by the [Windows Update Mini Tool (WUMT)](https://www.majorgeeks.com/files/details/windows_update_minitool.html), however in comparison to WUMT it is written in pure .NET instead of C/C++, and it is open source. 

Here are my official donation options:
* ETH: `0xBf08c3c47C5175015cEF4E32fB2315c9111F5305`
* LTC: `LTqXK1UEri1FCv7fNn9bcFhsrh78SaNdSM`
* BTC: `18tQgfoog4VyespgskpNiaNFMTdcm6j5Gd`

And if you preffer more legit payment methods, here is [my pateron page](https://www.patreon.com/DavidXanatos): https://www.patreon.com/DavidXanatos

Icons provided by: 
* Icons8-com (http://icons8.com/)
