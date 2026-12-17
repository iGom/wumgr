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

[Przewodnik użytkownika](docs/USER.md) · [CLI Reference](docs/CLI.md) · [Build and release](build/stage-11/README.md) · [Compatibility](COMPATIBILITY.md) · [Stage 10 results](validation/stage-10/FINAL.md) · [Current checkpoint](RESUME.md)

Stage 11 prepares two portable win-x64 ZIPs per source commit. The self-contained archive includes .NET 11. The smaller framework-dependent archive uses the system's x64 .NET 11 runtime. Both include a file manifest, license notices and the user and command guides. Compare the inner ZIP against the SHA-256 in the run report before use. Owner launch checks precede stable release. [Portable ZIPs](https://github.com/iGom/wumgr/actions/runs/50095580556/artifacts/17135806880) · [CI report and checksums](validation/stage-11/README.md) · [GitHub Actions](https://github.com/iGom/wumgr/actions/workflows/stage-11-windows.yml)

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
