[CmdletBinding()]
param([switch]$WithGui)
$ErrorActionPreference = 'Stop'
$kit = $PSScriptRoot
$out = (New-Item -ItemType Directory (Join-Path $kit ('results-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))).FullName
$build = Get-Content -LiteralPath (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json
$report = [ordered]@{ stage = 4; source = $build.source; startedUtc = [DateTime]::UtcNow.ToString('o')
    checkedFiles = [ordered]@{}; hostInfo = $null; diagnosticExit = $null; diagnosticStatus = 'PENDING_MANUAL_VALIDATION'
    guiStatus = 'PENDING_MANUAL_VALIDATION'; failure = $null }
$diagnosticAttempted = $false
try {
    if ($build.stage -ne 4 -or $build.rid -ne 'win-x64') { throw 'Unexpected build manifest.' }
    foreach ($entry in $build.files.PSObject.Properties) {
        $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $kit $entry.Name)).Hash
        $report.checkedFiles[$entry.Name] = $actual
        if ($actual -ne $entry.Value) { throw "SHA-256 mismatch: $($entry.Name)" }
    }
    $nt = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $principal = New-Object Security.Principal.WindowsPrincipal($id)
        $report.hostInfo = [ordered]@{ edition = $nt.EditionID; installationType = $nt.InstallationType
            build = "$($nt.CurrentBuildNumber).$($nt.UBR)"; arch = $env:PROCESSOR_ARCHITECTURE
            process64 = [Environment]::Is64BitProcess; elevated = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) }
    } finally { $id.Dispose() }
    if ($nt.InstallationType -ne 'Client' -or [int]$nt.CurrentBuildNumber -lt 26100 -or
        $env:PROCESSOR_ARCHITECTURE -ne 'AMD64' -or ![Environment]::Is64BitProcess) { throw 'Requires a Windows 11 x64 client (26100+) and x64 PowerShell.' }
    $exe = Join-Path $kit 'diagnostics/WuMgr.Tests.exe'
    $probePath = Join-Path $out 'backend.json'
    $diagnosticAttempted = $true
    $process = Start-Process -FilePath $exe -ArgumentList @('--stage04',('"' + $probePath + '"')) -PassThru -NoNewWindow -WorkingDirectory $out
    try {
        $null = $process.Handle
        if (!$process.WaitForExit(600000)) {
            $process.Kill()
            $process.WaitForExit()
            throw 'Diagnostic process exceeded ten minutes.'
        }
        $report.diagnosticExit = $process.ExitCode
    } finally { $process.Dispose() }
    if ($report.diagnosticExit -ne 0 -or !(Test-Path -LiteralPath $probePath)) { throw 'The backend diagnostic failed. See backend.json if available.' }
    $steps = (Get-Content -LiteralPath $probePath -Raw | ConvertFrom-Json).Steps
    if (!$steps -or @($steps | Where-Object Status -ne 'PASS').Count) { throw 'A backend observation failed.' }
    $report.diagnosticStatus = 'PASS'
    if ($WithGui) {
        Write-Host 'Complete the selected MANUAL.md cases, then exit WuMgr from its tray menu.'
        $gui = Start-Process -FilePath (Join-Path $kit 'app/wumgr.exe') -WorkingDirectory (Join-Path $kit 'app') -Wait -PassThru -RedirectStandardOutput (Join-Path $out 'app.stdout.txt') -RedirectStandardError (Join-Path $out 'app.stderr.txt')
        $report.guiExit = $gui.ExitCode
        $gui.Dispose()
    }
} catch {
    $report.failure = $_.Exception.Message
    if ($diagnosticAttempted -and $report.diagnosticStatus -ne 'PASS') { $report.diagnosticStatus = 'FAIL' }
    throw
} finally {
    $report.finishedUtc = [DateTime]::UtcNow.ToString('o')
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $out 'manual.json') -Encoding utf8
    1..15 | ForEach-Object { [PSCustomObject]@{ Case = ('F{0:D2}' -f $_); Status = 'PENDING_MANUAL_VALIDATION'; Observation = '' } } |
        Export-Csv -NoTypeInformation -Encoding utf8 -LiteralPath (Join-Path $out 'observations.csv')
    Write-Host "Results: $out"
}
