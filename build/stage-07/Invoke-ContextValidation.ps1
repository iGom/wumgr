#requires -Version 7.2
[CmdletBinding()]
param([string]$OtherSid, [ValidateRange(15, 3600)][int]$TimeoutSeconds = 600)
$ErrorActionPreference = 'Stop'
$kit = $PSScriptRoot
$build = Get-Content -LiteralPath (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json -AsHashtable
if ($build.validationProfile -ne 'stage07-token-access' -or $build.rid -ne 'win-x64') { throw 'Expected the Stage 07 token access correction kit.' }
$who = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $sid = $who.User.Value
    $admin = ([Security.Principal.WindowsPrincipal]::new($who)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
} finally { $who.Dispose() }
if ($OtherSid) {
    $OtherSid = ([Security.Principal.SecurityIdentifier]::new($OtherSid)).Value
    if ($OtherSid -eq $sid) { throw '-OtherSid must identify a different existing account.' }
}
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$out = (New-Item -ItemType Directory (Join-Path $kit "results-context-$stamp")).FullName
$work = (New-Item -ItemType Directory (Join-Path $kit "workspace-context-$stamp")).FullName
$os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$steps = [Collections.Generic.List[object]]::new()
$report = [ordered]@{ stage=7; profile=$build.validationProfile; source=$build.source; utc=[DateTimeOffset]::UtcNow
    build="$($os.CurrentBuild).$($os.UBR)"; edition=$os.EditionID; filesystem=(Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))).FileSystem
    actorSid=$sid; otherSid=$OtherSid; administrator=$admin; sessionId=[Diagnostics.Process]::GetCurrentProcess().SessionId
    executableSha256=(Get-FileHash -LiteralPath (Join-Path $kit 'app/wumgr.exe')).Hash; results=$steps }
if ($report.executableSha256 -ne $build.files['app/wumgr.exe']) { throw 'Installed executable differs from the source manifest.' }

$report.managedSha256 = [ordered]@{}
foreach ($file in 'app/wumgr.dll','app/WuMgr.Core.dll') {
    $actual = (Get-FileHash -LiteralPath (Join-Path $kit $file) -Algorithm SHA256).Hash
    if ($actual -ne $build.files[$file]) { throw "Assembly differs from the source manifest: $file" }
    $report.managedSha256[$file] = $actual
}

function Read-OwnerElevation {
    if (!('WuMgr.Validation.OwnerToken' -as [type])) {
        Add-Type -Namespace WuMgr.Validation -Name OwnerToken -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
private static extern bool GetTokenInformation(Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token,
    int field, out int value, int size, out int written);
public static int Read(Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token, int field)
{
    int value, written;
    if (!GetTokenInformation(token, field, out value, sizeof(int), out written))
        throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
    if (written != sizeof(int)) throw new System.IO.InvalidDataException("Unexpected token field size.");
    return value;
}
'@
    }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent([Security.Principal.TokenAccessLevels]::Query)
    try {
        $type = [WuMgr.Validation.OwnerToken]::Read($identity.AccessToken, 18)
        $name = @{1='Default';2='Full';3='Limited'}[$type]
        if (!$name) { throw "Unrecognized TokenElevationType in owner token: $type" }
        return [ordered]@{elevationType=$name; elevated=([WuMgr.Validation.OwnerToken]::Read($identity.AccessToken, 20) -ne 0)}
    } finally { $identity.Dispose() }
}

function Record($Name,$Result,$Detail) {
    $steps.Add([ordered]@{name=$Name;result=$Result;detail=$Detail})
    $report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $out 'manual.json') -Encoding utf8NoBOM
    Write-Host "$Result $Name - $Detail"
}
function Assert-That([bool]$Value,[string]$Message) { if (!$Value) { throw $Message } }
function Probe([string]$Name,[scriptblock]$Test) {
    try { $detail = & $Test; Record $Name PASS ($detail -join ' ') }
    catch { Record $Name FAIL $_.Exception.Message }
}
function Run-Wu([string]$Name,[string[]]$Words,[int]$Expected = 0) {
    $psi = [Diagnostics.ProcessStartInfo]::new((Join-Path $kit 'app/wumgr.exe'))
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $psi.RedirectStandardOutput = $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $psi.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
    foreach ($w in ($Words + @('--workspace',$work,'--json','--non-interactive'))) { $psi.ArgumentList.Add($w) }
    $p = [Diagnostics.Process]::new()
    $p.StartInfo = $psi
    try {
        [void]$p.Start()
        $p.StandardInput.Close()
        $stdout = $p.StandardOutput.ReadToEndAsync()
        $stderr = $p.StandardError.ReadToEndAsync()
        $late = !$p.WaitForExit(1000 * $TimeoutSeconds)
        if ($late) { $p.Kill($true); $p.WaitForExit() }
        $json = $stdout.GetAwaiter().GetResult()
        [IO.File]::WriteAllText((Join-Path $out "$Name.stdout.json"),$json)
        [IO.File]::WriteAllText((Join-Path $out "$Name.stderr.txt"),$stderr.GetAwaiter().GetResult())
        Assert-That (!$late) "$Name timed out"
        $r = ConvertFrom-Json -InputObject $json -Depth 64 -AsHashtable
        if ($p.ExitCode -ne $Expected -or $r.exitCode -ne $Expected) {
            $hr = if ($r.data -is [Collections.IDictionary]) { $r.data['hResult'] }
            $errorCode = if ($hr) { "$($r.code), HRESULT $hr" } else { $r.code }
            throw "Expected $Expected, got $($p.ExitCode) ($errorCode): $($r.message)"
        }
        Assert-That ($r.context.actorSid -eq $sid) 'Different executing SID.'
        return $r
    } finally { $p.Dispose() }
}
function Check-Scopes([string]$Area) {
    $r = Run-Wu "$Area-both" @($Area,'search','--local','--scope','both')
    Assert-That ($r.searches.Count -eq 2) 'Expected both native searches.'
    $scopes = @($r.searches | ForEach-Object { $_.scope })
    Assert-That (($scopes -join ',') -ceq 'MachineOnly,CurrentUserOnly') 'Missing, duplicate or unordered scopes.'
    foreach ($leg in $r.searches) {
        $subject = if ($leg.scope -eq 'MachineOnly') { 'machine' } else { $sid }
        Assert-That ($leg.actorSid -eq $sid -and $leg.subject -eq $subject -and $leg.exitCode -eq 0 -and $null -ne $leg['count']) "Wrong native result: $($leg.scope)"
        if ($Area -eq 'apps') { Assert-That ($leg.catalog.search.scope -eq $leg.scope -and !$leg.catalog.search.online) 'DCAT scope/metadata source differs.' }
    }
    $ids = [Collections.Generic.HashSet[string]]::new()
    foreach ($row in $r.data) {
        $parts = $row.id.Split('/')
        Assert-That ($ids.Add($row.id) -and $parts.Count -eq 5 -and $parts[4] -eq $sid -and $parts[3] -eq $row.scope -and $row.scope -in $scopes) 'Invalid or duplicate scoped offer identity.'
    }
    if ($Area -eq 'apps') {
        foreach ($pair in @(@('dcat.v1.json','CurrentUserOnly'),@('dcat.machine.v1.json','MachineOnly'))) {
            $g = Get-Content -LiteralPath (Join-Path $work "Applications/$sid/$($pair[0])") -Raw | ConvertFrom-Json -AsHashtable -Depth 64
            Assert-That ($g.sid -eq $sid -and $g.value.plan.scope -eq $pair[1]) 'Wrong cached scope or actor.'
        }
    }
    return (($r.searches | ForEach-Object { "$($_.scope)=$($_['count'])" }) -join ', ')
}

Probe 'token' {
    $r = Run-Wu 'token' @('context')
    $ref = Read-OwnerElevation
    $report.referenceElevation = $ref
    Assert-That ($null -eq $r.context.initiatingSid -and $r.context.sessionId -eq $report.sessionId -and
        $r.context.administrator -eq $admin -and $r.context.elevationType -eq $ref.elevationType -and
        $r.context.elevated -eq $ref.elevated) 'Token fields differ from the calling PowerShell process.'
    $role = if ($sid -eq 'S-1-5-18') { 'SYSTEM' } elseif ($ref.elevationType -eq 'Limited') { 'FilteredAdministrator' }
        elseif ($admin -and $ref.elevated) { 'ElevatedAdministrator' } elseif ($admin) { 'Administrator' } else { 'StandardUser' }
    Assert-That ($r.context.role -eq $role) "Expected role $role."
    if ($ref.elevationType -eq 'Limited') { Assert-That (!$r.context.elevated -and !$r.context.administrator) 'Expected a filtered token.' }
    $report.token = $r.context
    "$($r.context.role), $($r.context.elevationType), session $($r.context.sessionId)"
}
Probe 'wua-native-scopes' { Check-Scopes 'updates' }
Probe 'dcat-native-scopes' { Check-Scopes 'apps' }
Probe 'expected-user-guard' {
    $different = if ($sid -eq 'S-1-5-18') { 'S-1-5-19' } else { 'S-1-5-18' }
    $r = Run-Wu 'foreign-token' @('apps','search','--local','--expect-user',$different) 3
    Assert-That ($r.code -eq 'context_mismatch' -and !$r.searches) 'Expected refusal before search.'
    'Actor guard refused the query.'
}
if ($OtherSid) {
    Probe 'explicit-other-registration' {
        $expected = if ($admin) { 0 } else { 3 }
        $r = Run-Wu 'other-registration' @('apps','registered','--user',$OtherSid) $expected
        if (!$admin) { Assert-That ($r.code -eq 'elevation_required') 'Expected a privilege refusal.'; return $r.code }
        $ref = @(Get-AppxPackage -User $OtherSid -PackageTypeFilter Main,Framework,Resource,Bundle,Optional | ForEach-Object PackageFullName | Sort-Object -Unique)
        $actual = @($r.data | ForEach-Object { Assert-That ($_.context -eq $OtherSid -and $_.state -eq 'Registered') 'Wrong registration owner.'; $_.id.Split('/')[-1] } | Sort-Object -Unique)
        $diff = @(Compare-Object -ReferenceObject $ref -DifferenceObject $actual)
        Assert-That ($diff.Count -eq 0) "Registration differences: $($diff.Count)"
        "$($actual.Count) registrations for requested SID, zero differences."
    }
} else { Record 'explicit-other-registration' PENDING_MANUAL_VALIDATION 'Supply the SID of another existing account for this case.' }
$observedStates = [Collections.Generic.List[object]]::new()
Probe 'package-user-states' {
    $expected = if ($admin) { 0 } else { 3 }
    $r = Run-Wu 'users' @('apps','users') $expected
    if (!$admin) { Assert-That ($r.code -eq 'elevation_required') 'Expected a privilege refusal.'; return $r.code }
    foreach ($row in $r.data) {
        Assert-That ($row.context -match '^S-1-' -and $row.id.StartsWith("state/$($row.context)/") -and
            ($row.state -eq $row.nativeInstallState -or ($row.state -eq 'Registered' -and $row.nativeInstallState -eq 'Installed'))) 'Invalid user/native state mapping.'
        $observedStates.Add($row)
    }
    "$($observedStates.Count) native per-SID state rows."
}
$staged = @($observedStates | Where-Object state -eq 'Staged')
if ($staged.Count) {
    Probe 'staged-positive' {
        $reference = @(Get-AppxPackage -AllUsers -PackageTypeFilter Main,Framework,Resource,Bundle,Optional | ForEach-Object {
            $package = $_
            foreach ($u in $package.PackageUserInformation) {
                if ($u.InstallState -eq 'Staged') { "state/$($u.UserSecurityId)/$($package.PackageFullName)" }
            }
        })
        Assert-That (@($staged | Where-Object { $_.id -in $reference }).Count -gt 0) 'No matching staged SID and full name in the independent reference.'
        "$($staged.Count) staged rows; native positive corroborated."
    }
} else { Record 'staged-positive' PENDING_MANUAL_VALIDATION 'No positive staged row with this token.' }
Probe 'machine-provisioning' {
    $expected = if ($admin) { 0 } else { 3 }
    $r = Run-Wu 'provisioned' @('apps','provisioned') $expected
    if (!$admin) { Assert-That ($r.code -eq 'elevation_required') 'Expected a privilege refusal.'; return $r.code }
    $fromDism = @(Get-AppxProvisionedPackage -Online | ForEach-Object { $p = $_.PackageName.Split('_'); "$($p[0])_$($p[-1])" } | Sort-Object -Unique)
    $fromAppx = @($r.data | ForEach-Object { Assert-That ($_.state -eq 'Provisioned' -and $_.context -eq 'machine') 'Unexpected scope.'; $_.family } | Sort-Object -Unique)
    $diff = @(Compare-Object -ReferenceObject $fromDism -DifferenceObject $fromAppx)
    ConvertTo-Json -InputObject $diff | Set-Content -LiteralPath (Join-Path $out 'provisioning-differences.json')
    Assert-That ($diff.Count -eq 0) "DISM family differences: $($diff.Count)"
    "$($fromAppx.Count) families, zero differences against online-image DISM inventory."
}
@('TUI-token-and-scope','UAC-same-account','UAC-different-account') | ForEach-Object {
    [pscustomobject]@{name=$_;result='PENDING_MANUAL_VALIDATION';observed=''}
} | Export-Csv -LiteralPath (Join-Path $out 'interactive.csv') -NoTypeInformation
Write-Host "Results: $out"
if (@($steps | Where-Object result -eq 'FAIL').Count) { exit 1 }
