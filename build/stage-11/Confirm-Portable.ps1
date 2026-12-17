#requires -Version 7.4
# Owner only. This script is parsed, never executed, during packaging.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{40}$')][string]$Source,
    [ValidateSet('self-contained','framework-dependent')][string[]]$Mode = @('self-contained','framework-dependent')
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'Windows x64 is required.'
}
$previousWorkspace = $env:WUMGR_WORKSPACE
$base = Join-Path $PSScriptRoot ('results-11-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$null = New-Item -ItemType Directory -Path $base
$sums = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256SUMS.txt')
$os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$volume = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($base))
$system = [IO.DriveInfo]::new($env:SystemDrive)
foreach ($variant in $Mode) {
    $name = "WuMgr-win-x64-$variant.zip"
    $zip = Join-Path $PSScriptRoot $name
    $dest = Join-Path $base $variant
    $result = [ordered]@{
        scenario = "11-launch-$variant"
        source = $Source
        archive = $name
        windows = "$($os.CurrentBuildNumber).$($os.UBR)"
        edition = $os.EditionID
        systemVolume = $system.DriveFormat
        packageVolume = $volume.DriveFormat
        terminal = if ($env:WT_SESSION) { 'Windows Terminal' } else { 'other' }
        utc = [DateTimeOffset]::UtcNow
        expected = 'Intact distribution, context for the current token, interactive Overview and F10 exit 0'
        integrity = 'PENDING_MANUAL_VALIDATION'
        cli = 'PENDING_MANUAL_VALIDATION'
        tui = 'PENDING_MANUAL_VALIDATION'
    }
    try {
        $result.sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ("$($result.sha256)  $name" -cnotin $sums) { throw 'ZIP checksum mismatch.' }
        Expand-Archive -LiteralPath $zip -DestinationPath $dest
        $manifest = Get-Content (Join-Path $dest 'build.json') -Raw | ConvertFrom-Json -AsHashtable
        if ($manifest.source -ne $Source -or $manifest.mode -cne $variant -or $manifest.rid -cne 'win-x64') {
            throw 'Unexpected build identity.'
        }
        $files = @(Get-ChildItem -LiteralPath $dest -File -Recurse -Force)
        if ($files.Count -ne $manifest.files.Count + 1) { throw 'Unexpected file count.' }
        foreach ($file in $files) {
            $key = [IO.Path]::GetRelativePath($dest, $file.FullName).Replace('\','/')
            if ($key -ceq 'build.json') { continue }
            if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $manifest.files[$key]) {
                throw "File checksum mismatch for $key"
            }
        }
        $result.integrity = 'PASS'
        $exe = Join-Path $dest 'app/wumgr.exe'
        $env:WUMGR_WORKSPACE = Join-Path $base "workspace-$variant"
        $stdout = Join-Path $base "$variant.stdout.json"
        $stderr = Join-Path $base "$variant.stderr.txt"
        & $exe context --non-interactive --json > $stdout 2> $stderr
        $result.cliExit = $LASTEXITCODE
        $reply = Get-Content -LiteralPath $stdout -Raw | ConvertFrom-Json
        if ($result.cliExit -ne 0 -or $reply.code -ne 'ok' -or $reply.exitCode -ne 0 -or
            !$reply.data.role -or $reply.data.actorSid -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value) {
            throw 'Check the CLI exit, JSON and local stderr.'
        }
        $result.role = $reply.data.role
        $result.cli = 'PASS'
        Write-Host "$variant - check Overview, then F10."
        & $exe
        $result.tuiExit = $LASTEXITCODE
        if ($result.tuiExit -ne 0) { throw 'TUI exit was not zero.' }
        $answer = Read-Host 'Overview readable and exited with F10? PASS / FAIL / Enter to defer'
        if ($answer -in 'PASS','FAIL') { $result.tui = $answer.ToUpperInvariant() }
    } catch {
        $step = if ($result.integrity -ne 'PASS') { 'integrity' } elseif ($result.cli -ne 'PASS') { 'cli' } else { 'tui' }
        $result[$step] = 'FAIL'
        $result.error = $_.Exception.Message
        Write-Warning "$variant - $($result.error)"
    } finally {
        $env:WUMGR_WORKSPACE = $previousWorkspace
        $result | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $base "$variant.result.json") -Encoding utf8NoBOM
    }
}
Write-Host "Owner reports: $base\*.result.json"
