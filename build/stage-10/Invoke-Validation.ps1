#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('Plan','Contracts','History','Sources','Cab','NativeSettings','Scheduler','Interactive','PolicyFault','R1','Transfer','Renew',
        'Export','Archive','Install','Classic','ManualClassic','Uninstall','Deploy','Dependency','Resolution','Failure','Observe','StorageRead','ExportAccess','InstallerPaths','CatalogCompare','PowerRoles','HostInput','Notice','CatalogUpdates','CatalogVariants','BindingControl','AttemptHistory','VariantAfter','DeferredStatus','CatalogPrepare','CatalogInstallRoot','Interaction','CbsAfter')][string]$Phase='Plan',
    [ValidateSet('First','Warm','Disabled')][string]$NoticeCase='First',[string]$Workspace,[string]$SourceId,[string]$Cab,[string]$OfferId,[string]$ArchiveDirectory,
    [string]$PriorWorkspace,[switch]$ForcePrepare,[string]$Package,[string[]]$Dependency=@(),[ValidateSet('disk','network','service','stall')][string]$Failure='network',
    [string]$Family='Microsoft.GamingServices_8wekyb3d8bbwe',[string]$ControlFamily,
    [string]$CbsIdentity,[ValidatePattern('^KB[0-9]{6,8}$')][string]$CbsKb,[string]$HostLabel,[switch]$MouseRange,[string]$CatalogFamily,[string]$Reference,[string]$ExpectedMain,[ValidateSet('exact_display_and_fe3','exact_fe3')][string]$IdentitySource,[string]$Market='GB',[string]$Locale='en-GB',
    [ValidateSet('A','B','A2')][string]$Window='A',[ValidateSet('Before','After')][string]$Capture='Before',
    [datetimeoffset]$Since=[datetimeoffset]::UtcNow.AddHours(-2),
    [ValidateRange(30,14400)][int]$TimeoutSeconds=900,[switch]$Apply,[switch]$AcceptEula,[switch]$ObserveNotice,[ValidateSet('on','off')][string]$Notify='on',[guid]$RecoverJournal
)
$ErrorActionPreference='Stop'
$kit=$PSScriptRoot
$m=Get-Content -LiteralPath (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json -AsHashtable
if ($m.source -notmatch '^[0-9a-f]{40}$' -or $m.stage -ne 10 -or $m.validationProfile -ne 'stage10-ltsc-r2-20261210' -or $m.rid -ne 'win-x64') { throw 'Expected the Stage 10 win-x64 kit.' }
# The owner script and the collector share this manifest. Bind executable, script and fixture identities before use.
foreach ($f in 'app/wumgr.exe','app/wumgr.dll','app/WuMgr.Core.dll','app/WuMgr.Tui.dll','diagnostics/WuMgr.Tests.exe',
    'diagnostics/WuMgr.Tests.dll','diagnostics/layout.json','scenarios.json','supplemental.json','owner-r4.csv','owner-r5.md','owner-fix13-wpn.md','DefenderEvidence.ps1','Test-DefenderEvidence.ps1','CatalogComparison.ps1','app/wumgr-jobs.exe','Invoke-Validation.ps1','Owner-Scenarios.ps1','Owner-Delta.ps1','Read-StubPreference51.ps1','interaction.csv','owner-20261206-r6.md','owner-xboxidentity-20261206.md','owner-a04e166-r5.md','owner-e64263f-20261208.md','owner-981c27d-ltsc-r2.md','owner-plans.fixture.json','owner-sort.fixture.json','RetestEvidence.ps1','RETEST.md') {
    if ((Get-FileHash -LiteralPath (Join-Path $kit $f)).Hash -ne $m.files[$f]) { throw "Kit identity mismatch: $f" }
}
$cases=@(Get-Content -LiteralPath (Join-Path $kit 'scenarios.json') -Raw | ConvertFrom-Json -AsHashtable)
$cases+=@(Get-Content -Raw (Join-Path $kit 'supplemental.json') | ConvertFrom-Json | ForEach-Object { $_ })
$focus=@('fix22-binding-control','fix21-catalog-variant','ui-exact-root-actions','fix19-install-root','fix22-attempt-history','fix21-main-readback','fix22-force-root')
$prerequisites=@{'fix22-force-root'='optional explicit recovery for an independently observed cache/staging discrepancy';'fix22-binding-control'='original Full receipt, current different confirmed variant and independent Main';'fix22-attempt-history'='new generation containing an owner-initiated installation and readback';'ui-exact-root-actions'='one currently applicable installation root in Applications';'fix21-catalog-variant'='current exact scoped offer and independent Main and payload reference';'fix21-main-readback'='projection receipt and independent staging or registration';'fix22-status'='current-user exact root and shared workspace';'fix22-deferred'='retained item 0x80073D02 followed by independent system registration';'10-network'='available DCAT content with a controlled provider network failure';'10-stall'='controlled lack of byte progress';'10-uninstall'='owner-selected installed CBS candidate';'fix-cbs-after-restart'='original removal receipt with reboot required';'fix-dcat-installed-updates'='current uncached WUA leaf and independent metadata reference';'fix19-prepare-root'='current uncached Install root from this workspace';'fix19-install-root'='prepared exact Install root and owner approval';'fix07-host-input'='foreground Windows Terminal / Canary or conhost';'fix17-host-input'='same foreground session'}
. (Join-Path $kit 'RetestEvidence.ps1')
if (!('WuMgrOwnerConsole' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WuMgrOwnerConsole {
    [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
}
'@
}
$visibleConsole=[WuMgrOwnerConsole]::IsWindowVisible([WuMgrOwnerConsole]::GetConsoleWindow())
$terminalKind=Get-TerminalKind $visibleConsole ([bool]$env:WT_SESSION)
. (Join-Path $kit 'DefenderEvidence.ps1')
. (Join-Path $kit 'CatalogComparison.ps1')
$stamp=(Get-Date -Format 'yyyyMMdd-HHmmss-fff')+'-'+[guid]::NewGuid().ToString('N').Substring(0,6)
$out=(New-Item -ItemType Directory -Path (Join-Path $kit "results-stage10-$Phase-$stamp")).FullName
$raw=(New-Item -ItemType Directory -Path (Join-Path $out 'raw')).FullName
if (!$Workspace) { $Workspace=Join-Path $kit "workspace-stage10-$stamp" }
$Workspace=[IO.Path]::GetFullPath($Workspace)
if ($ForcePrepare -and $Phase -ne 'CatalogPrepare') { throw '-ForcePrepare applies only to CatalogPrepare.' }
if ($Phase -eq 'BindingControl' -and $PriorWorkspace) {
    $prior=[IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($PriorWorkspace))
    if ($Workspace -eq $prior -or $Workspace.StartsWith($prior+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Choose a validation workspace outside the original workspace.'
    }
}
$token=[Security.Principal.WindowsIdentity]::GetCurrent()
try { $sid=$token.User.Value } finally { $token.Dispose() }
$os=Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
function Volume([string]$path) {
    if (!$path) { return }
    $full=[IO.Path]::GetFullPath($path)
    $near=$full
    while ($near -and !(Test-Path -LiteralPath $near)) { $near=[IO.Path]::GetDirectoryName($near) }
    try { $vol=Get-Volume -FilePath $near -ErrorAction Stop; return @{path=$full;fileSystem=$vol.FileSystem;uniqueId=$vol.UniqueId} }
    catch { return @{path=$full;fileSystem=$null;error=$_.Exception.Message} }
}
$systemDrive=[IO.DriveInfo]::new($env:SystemDrive)
$envInfo=[ordered]@{windowsBuild="$($os.CurrentBuild).$($os.UBR)";edition=$os.EditionID;actorSid=$sid;role=$null;
    sessionId=(Get-Process -Id $PID).SessionId;psVersion="$($PSVersionTable.PSVersion)";systemVolume=@{root=$systemDrive.Name;fileSystem=$systemDrive.DriveFormat};
    destination=(Volume $ArchiveDirectory);packageVolume=(Volume $Package);workspace=$Workspace;host=$terminalKind;consoleWindowVisible=$visibleConsole;wtSessionPresent=[bool]$env:WT_SESSION;ownerHostLabel=$HostLabel}
$rows=[Collections.Generic.List[object]]::new()
$report=[ordered]@{stage=10;source=$m.source;phase=$Phase;utc=[datetimeoffset]::UtcNow;environment=$envInfo;results=$rows}
function Save($name,$value) { ConvertTo-Json -InputObject $value -Depth 95 | Set-Content -LiteralPath (Join-Path $out $name) -Encoding utf8NoBOM }
function Assert($ok,$message) { if (!$ok) { throw "$message" } }
function Pending($why) { throw [System.ComponentModel.WarningException]::new("$why") }
function Confirm-Apply { if (!$Apply) { Pending 'Supply -Apply for this selected owner operation.' } }
function Probe($id,[scriptblock]$body) {
    $spec=$cases | Where-Object id -eq $id | Select-Object -First 1
    if (!$spec) { throw "Missing scenario $id" }
    $script:proof=[Collections.Generic.List[string]]::new()
    try { $actual=(& $body) -join ' '; $status='PASS' }
    catch [System.ComponentModel.WarningException] { $status='PENDING_MANUAL_VALIDATION';$actual=$_.Exception.Message }
    catch { $status='FAIL';$actual=$_.Exception.Message }
    $rows.Add([ordered]@{id=$id;source=$m.source;build=$envInfo.windowsBuild;context=$envInfo.role;actorSid=$sid;
        volume=$envInfo.systemVolume;expected=$spec.expected;actual=$actual;status=$status;evidence=@($script:proof.ToArray())})
    Save 'manual.json' $report
    Write-Host "$status $id - $actual"
}
function Redact([string]$text) {
    [regex]::Replace($text,'(?i)(https?://[^\s"<>?]+)\?(?=[^\s"<>]*(?:P[1-4]|sig|se)=)[^\s"<>]+','$1?[redacted]')
}
function Evidence($file,$value) {
    $relative="raw/$file.json"
    Save $relative $value
    if ($null -ne $script:proof) { $script:proof.Add($relative) }
}
function Wu([string]$name,[string[]]$words,[switch]$NoGuard,[scriptblock]$WhileRunning,[string]$InWorkspace=$Workspace) {
    $psi=[Diagnostics.ProcessStartInfo]::new((Join-Path $kit 'app/wumgr.exe'))
    $psi.UseShellExecute=$false
    $psi.RedirectStandardInput=$psi.RedirectStandardOutput=$psi.RedirectStandardError=$true
    $psi.StandardOutputEncoding=$psi.StandardErrorEncoding=[Text.UTF8Encoding]::new($false)
    foreach ($arg in ($words+@('--workspace',$InWorkspace,'--json','--verbose','--non-interactive'))) { $psi.ArgumentList.Add($arg) }
    if (!$NoGuard) { $psi.ArgumentList.Add('--expect-user');$psi.ArgumentList.Add($sid) }
    $p=[Diagnostics.Process]::Start($psi)
    try {
        $p.StandardInput.Close()
        $a=$p.StandardOutput.ReadToEndAsync(); $b=$p.StandardError.ReadToEndAsync()
        $timer=[Diagnostics.Stopwatch]::StartNew()
        $timedOut=$false
        while (!$p.WaitForExit(750)) {
            if ($timer.Elapsed.TotalSeconds -ge $TimeoutSeconds) { $timedOut=$true; $p.Kill($true);$p.WaitForExit();break }
            if ($WhileRunning) { & $WhileRunning }
        }
        $stdout=$a.GetAwaiter().GetResult(); $stderr=$b.GetAwaiter().GetResult()
        [IO.File]::WriteAllText((Join-Path $raw "$name.stdout.json"),(Redact $stdout))
        [IO.File]::WriteAllText((Join-Path $raw "$name.stderr.txt"),(Redact $stderr))
        Evidence "$name.exit" @{exit=$p.ExitCode;command=$words;elapsedMs=$timer.ElapsedMilliseconds;watchdog=$timedOut}
        if ($null -ne $script:proof) { $script:proof.Add("raw/$name.stdout.json");$script:proof.Add("raw/$name.stderr.txt") }
        if ($timedOut) { throw [TimeoutException]::new("$name exceeded external watchdog ($TimeoutSeconds s). Streams retained.") }
        $r=ConvertFrom-Json -AsHashtable -Depth 96 -InputObject $stdout
        Assert ($r -is [System.Collections.IDictionary] -and $r.Contains('exitCode') -and $r.exitCode -eq $p.ExitCode) "$name process exit or JSON envelope mismatch"
        return $r
    } finally { $p.Dispose() }
}
function Success($r) { Assert ($r.exitCode -eq 0) "$($r.code) [$($r.exitCode)] $($r.message)" }
function Item($r) {
    $i=@($r.data)[0]
    if ($i.result.code -eq 'identity_missing' -or $r.code -eq 'identity_missing') { Pending 'Exact catalog revision unavailable. No transfer result.' }
    if (!$i.result) { throw "$($r.code) $($r.message)" }
    return $i.result
}
function Native-Item($r) { $i=Item $r; Success $i; return $i.data }
function Offer { if (!$OfferId) { Pending 'Supply the selected complete service/UpdateID/revision/scope/SID.' } }
function Empty-Workspace { if (Test-Path -LiteralPath $Workspace) { Pending 'Select a new, unused workspace for this fixture.' } }
$licence=if ($AcceptEula) { @('--accept-eula') } else { @() }
$script:proof=$null
try {
    $ctx=Wu 'identity' @('context')
    Success $ctx
    $envInfo.role=$ctx.context.role
    Assert ($ctx.context.actorSid -eq $sid) 'Token SID mismatch.'
    . (Join-Path $kit 'Owner-Delta.ps1')
    . (Join-Path $kit 'Owner-Scenarios.ps1')
    Invoke-OwnerPhase
} finally {
    Save 'manual.json' $report
    $obs=@(foreach ($case in $cases) {
        if (($Phase -eq 'Plan' -and $case.id -in $focus) -or
            (($case.phase -eq $Phase -or $case.id -in $rows.id) -and ($Phase -ne 'Interactive' -or $case.id -in 'fix07-f3','fix17-mouse'))) {
            if ($Phase -eq 'Interaction' -and $case.id -notin $focus) { continue }
            if ($Phase -eq 'CatalogPrepare' -and $case.id -notin $rows.id) { continue }
            if ($Phase -eq 'Scheduler' -and $ObserveNotice -and $case.id -eq '10-schedule') { continue }
            $measurement=$rows | Where-Object id -eq $case.id | Select-Object -Last 1
            [pscustomobject]@{id=$case.id;source=$m.source;build=$envInfo.windowsBuild;context=$envInfo.role;actorSid=$sid;
                systemVolume=$systemDrive.DriveFormat;when=$prerequisites[$case.id] ?? 'corrected build and owner-selected opportunity';expected=$case.expected;status=$measurement ? $measurement.status : 'PENDING_MANUAL_VALIDATION';
                actual=$measurement ? $measurement.actual : '';evidence=$measurement ? ($measurement.evidence -join ',') : ''}
        }
    })
    if ($obs.Count) { $obs | Export-Csv -LiteralPath (Join-Path $out 'observations.csv') -Encoding utf8NoBOM }
    $zip="$out.zip"
    Compress-Archive -LiteralPath $out -DestinationPath $zip
    Write-Host "Owner results: $zip"
}
if (@($rows | Where-Object status -eq FAIL).Count) { exit 1 }
