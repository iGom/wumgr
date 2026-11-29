#requires -Version 7.2
[CmdletBinding()]
param([switch]$WithTui, [int]$ScanTimeoutSeconds = 600)
$ErrorActionPreference = 'Stop'
$kit = $PSScriptRoot
$product = Join-Path $kit 'app/wumgr.exe'
$manifest = Get-Content (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json -AsHashtable
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$out = (New-Item -ItemType Directory (Join-Path $kit "results-$stamp")).FullName
# The WUA cache may contain signed URLs. Keep it outside the directory sent back.
$work = (New-Item -ItemType Directory (Join-Path $kit "workspace-$stamp")).FullName
$steps = [Collections.Generic.List[object]]::new()
function Save-Json($Data, [string]$Path) {
    ConvertTo-Json -InputObject $Data -Depth 12 | Set-Content -LiteralPath $Path -Encoding utf8NoBOM
}
$hashes = [ordered]@{}
foreach ($path in $manifest.files.Keys) {
    $hashes[$path] = (Get-FileHash -Algorithm SHA256 (Join-Path $kit $path)).Hash
    if ($hashes[$path] -ne $manifest.files[$path]) { throw "Unexpected SHA-256 for $path" }
}
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$vol = Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$admin = ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$report = [ordered]@{ stage=5; source=$manifest.source; kitSha256=$hashes; build="$($cv.CurrentBuild).$($cv.UBR)"
    edition=$cv.EditionID; architecture=[Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    volume=$env:SystemDrive; fileSystem=$vol.FileSystem; elevated=$admin; results=$steps; tui='PENDING_MANUAL_VALIDATION' }
function Probe([string]$Name, [string[]]$Words, [int]$Exit, [scriptblock]$Validate, [switch]$Plain) {
    $p = [Diagnostics.ProcessStartInfo]::new($product)
    $p.UseShellExecute = $false
    $p.RedirectStandardInput = $p.RedirectStandardOutput = $p.RedirectStandardError = $true
    $p.StandardOutputEncoding = $p.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
    $p.Environment['WUMGR_WORKSPACE'] = $work
    foreach ($word in $Words) { [void]$p.ArgumentList.Add($word) }
    $proc = [Diagnostics.Process]::new()
    $proc.StartInfo = $p
    $data = $null
    $code = $null
    $stdout = $stderr = ''
    $errorText = $null
    try {
        [void]$proc.Start()
        $proc.StandardInput.Close()
        $outputTask = $proc.StandardOutput.ReadToEndAsync()
        $errorTask = $proc.StandardError.ReadToEndAsync()
        if (!$proc.WaitForExit($ScanTimeoutSeconds * 1000)) {
            $proc.Kill($true)
            $proc.WaitForExit()
            $errorText = 'Timeout'
        }
        $stdout = $outputTask.GetAwaiter().GetResult()
        $stderr = $errorTask.GetAwaiter().GetResult()
        $code = $proc.ExitCode
        if (!$Plain) { $data = ConvertFrom-Json -InputObject $stdout -AsHashtable -Depth 64 }
        if ($code -ne $Exit -or (!$Plain -and ($data.schemaVersion -ne 1 -or $data.exitCode -ne $Exit))) {
            throw "Expected exit $Exit, got $code."
        }
        if (!(& $Validate $data $stdout $stderr)) { throw 'Unexpected reply content.' }
    } catch { $errorText = $_.Exception.Message } finally { $proc.Dispose() }
    [IO.File]::WriteAllText((Join-Path $out "$Name.stdout.txt"),$stdout)
    [IO.File]::WriteAllText((Join-Path $out "$Name.stderr.txt"),$stderr)
    $status = if ($errorText) { 'FAIL' } else { 'PASS' }
    $steps.Add([ordered]@{ name=$Name; result=$status; exit=$code; expectedExit=$Exit; detail=$errorText })
    Save-Json $report (Join-Path $out 'manual.json')
    Write-Host "$status $Name (exit $code)"
}
$flags = @('--json','--non-interactive')
Probe '01-help' (@('--help')+$flags) 0 {param($d) $d.data.Count -gt 2}
Probe '02-invalid' (@('unknown-stage05-command')+$flags) 2 {param($d) $d.code -eq 'invalid_arguments'}
Probe '03-no-terminal' @() 2 {param($d,$o,$e) $e -match 'interactive terminal'} -Plain
Probe '04-policy-plan' (@('policies','plan','au','notify')+$flags) 0 {param($d) $d.data.operation.action -eq 'SetPolicy' -and $d.data.requiresAdministrator}
Probe '05-confirmation' (@('settings','set','notify','0')+$flags) 2 {param($d) $d.code -eq 'confirmation_required'}
Probe '06-settings-intact' (@('settings','get','notify')+$flags) 0 {param($d) $d.data.row.state -eq '1'}
Probe '07-apps-capability' (@('apps','list')+$flags) 4 {param($d) $d.code -eq 'stage06'}
Probe '08-sources' (@('sources','list')+$flags) 0 {param($d) @($d.data | Where-Object id -eq '9482f4b4-e343-43b6-b170-9a65bc822c77').Count -eq 1}
Probe '09-local-scan' (@('updates','search','--local','--source','9482f4b4-e343-43b6-b170-9a65bc822c77','--verbose')+$flags) 0 {param($d,$o,$e) $d.data -is [array] -and $e.Length -gt 0}
Probe '10-cache' (@('drivers','list','--cached','--sort','available','--desc')+$flags) 0 {param($d) $d.data -is [array]}
Probe '11-pipe' @('hidden','list','--cached','--non-interactive') 0 {param($d,$o) $o.StartsWith("ID" + [char]9 + "Title")} -Plain
Probe '12-history' (@('history','list','--cached')+$flags) 0 {param($d) $d.data -is [array]}
Probe '13-policy-read' (@('policies','list')+$flags) 0 {param($d) @($d.data | Where-Object id -eq 'store').Count -eq 1}
Probe '14-service-read' (@('service','status')+$flags) 0 {param($d) $d.data.service -eq 'wuauserv' -and $d.data.startMode}
Probe '15-overview' (@('overview','--cached')+$flags) 0 {param($d) @($d.data | Where-Object id -eq 'user').Count -eq 1}
@('navigation-resize','filter-sort-select','details-copy','confirmation-cancel','refresh-progress','exit-terminal') | ForEach-Object {
    [pscustomobject]@{case=$_;result='PENDING_MANUAL_VALIDATION';observation=''}
} | Export-Csv (Join-Path $out 'tui.csv') -NoTypeInformation -Encoding utf8NoBOM
if ($WithTui) {
    $previous = $env:WUMGR_WORKSPACE
    try {
        $env:WUMGR_WORKSPACE = $work
        Write-Host 'Stage 05 TUI: follow MANUAL.md, then exit with F10.'
        & $product
        $report['tuiProcessExit'] = $LASTEXITCODE
    } finally { $env:WUMGR_WORKSPACE = $previous }
}
Save-Json $report (Join-Path $out 'manual.json')
Write-Host "Results: $out"
Write-Host 'Record observed keyboard cases in tui.csv. Return only results-* from this run.'
if (@($steps | Where-Object result -eq 'FAIL').Count -gt 0) { exit 1 }
