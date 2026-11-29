[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $PSScriptRoot ('results-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))))
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitProcess) {
    throw 'Use 64-bit Windows PowerShell or pwsh in an interactive Windows console.'
}
$kit = $PSScriptRoot
$build = Get-Content (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json
foreach ($entry in $build.files.PSObject.Properties) {
    if ((Get-FileHash -LiteralPath (Join-Path $kit $entry.Name)).Hash -ne $entry.Value) {
        throw "The binary does not match build.json: $($entry.Name)"
    }
}
if (Test-Path $OutputDirectory) { throw 'Choose a new results directory for this run.' }
$out = (New-Item -ItemType Directory -Path $OutputDirectory).FullName
$os = Get-CimInstance Win32_OperatingSystem
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$ver = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$elevated = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
$result = [ordered]@{
    source = $build.source; sdk = $build.sdk; files = $build.files
    startedUtc = [DateTime]::UtcNow.ToString('o'); edition = $ver.EditionID; caption = $os.Caption
    build = [int]$os.BuildNumber; ubr = $ver.UBR; productType = $os.ProductType
    cpuArchitecture = $cpu.Architecture; elevated = $elevated
    client26100 = ($os.ProductType -eq 1 -and [int]$os.BuildNumber -eq 26100 -and $cpu.Architecture -eq 9)
    help = 'PENDING_MANUAL_VALIDATION'; probe = 'PENDING_MANUAL_VALIDATION'
}
$summary = Join-Path $out 'manual.json'
function Save-Result { $result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $summary -Encoding UTF8 }
function Wait-ProcessResult([Diagnostics.Process]$Process, [int]$Seconds) {
    if (!$Process.WaitForExit($Seconds * 1000)) {
        $Process.Kill()
        throw "Timed out after $Seconds seconds."
    }
    $Process.WaitForExit()
    return $Process.ExitCode
}
Save-Result
if ($os.ProductType -ne 1 -or $cpu.Architecture -ne 9 -or [int]$os.BuildNumber -lt 26100) {
    throw 'This manual package is intended for a Windows 11 24H2 or later x64 client.'
}
$helpFile = Join-Path $out 'help.txt'
try {
    $app = Start-Process -FilePath (Join-Path $kit 'app/wumgr.exe') -ArgumentList '-console','-help' -PassThru -NoNewWindow -RedirectStandardOutput $helpFile -RedirectStandardError (Join-Path $out 'help.stderr.txt')
    $result.helpExit = Wait-ProcessResult $app 30
    $help = Get-Content -LiteralPath $helpFile -Raw
    if ($result.helpExit -ne 0 -or $help -notmatch 'Available command line options' -or $help -notmatch '-tray' -or $help -notmatch '-help') {
        throw 'Help output or exit code differs from the expected result.'
    }
    $result.help = 'PASS'
} catch { $result.help = 'FAIL'; $result.helpError = $_.Exception.Message }
Save-Result
try {
    $trace = Join-Path $out 'probe.json'
    # Keep the caller's real console so the Windows Terminal.Gui driver can initialize.
    $diag = Start-Process -FilePath (Join-Path $kit 'diagnostics/WuMgr.Tests.exe') -ArgumentList ('"' + $trace + '"') -PassThru -NoNewWindow
    $result.probeExit = Wait-ProcessResult $diag 270
    $observed = Get-Content $trace -Raw | ConvertFrom-Json
    if ($result.probeExit -ne 0 -or !$observed.passed) { throw 'Inspect probe.json and probe.json.jsonl.' }
    $result.probe = 'PASS'
} catch { $result.probe = 'FAIL'; $result.probeError = $_.Exception.Message }
$result.finishedUtc = [DateTime]::UtcNow.ToString('o')
Save-Result
Write-Host "Results: $out"
if ($result.help -ne 'PASS' -or $result.probe -ne 'PASS') { exit 1 }
exit 0
