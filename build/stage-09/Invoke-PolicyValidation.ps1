#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('Inspect','GlobalRoundTrip','Block','Restore','Observe','RevisionRoundTrip','Focus08')][string]$Phase='Inspect',
    [string]$Family='Microsoft.GamingServices_8wekyb3d8bbwe', [string]$ControlFamily, [guid]$JournalId,
    [ValidateSet('A','B','A2')][string]$Window='A', [ValidateSet('Before','After')][string]$Capture='Before',
    [string]$OfferId, [string]$MissingId, [string]$ExportId, [string]$ArchiveDirectory,
    [string]$Workspace, [switch]$OnlineCatalog, [switch]$Apply,
    [datetimeoffset]$Since=[datetimeoffset]::UtcNow.AddHours(-4), [ValidateRange(30,14400)][int]$TimeoutSeconds=900
)
$ErrorActionPreference='Stop'
$kit=$PSScriptRoot
$build=Get-Content -Raw -LiteralPath (Join-Path $kit 'build.json') | ConvertFrom-Json -AsHashtable
if ($build.validationProfile -ne 'stage09-policies' -or $build.rid -ne 'win-x64') { throw 'Expected Stage 09 win-x64.' }
if ($Phase -in 'GlobalRoundTrip','Block','Restore','RevisionRoundTrip' -and !$Apply) { throw 'This phase changes Windows. Supply -Apply to confirm.' }
if ($Phase -eq 'Restore' -and (!$PSBoundParameters.ContainsKey('JournalId') -or $JournalId -eq [guid]::Empty)) { throw 'Supply the journal GUID.' }
if ($Phase -eq 'RevisionRoundTrip' -and !$OfferId) { throw 'Choose an exact non-mandatory revision.' }
if ($Phase -in 'Block','Observe' -and (!$ControlFamily -or $ControlFamily -eq $Family)) { throw 'Choose a distinct control PFN.' }
foreach ($f in @($Family,$ControlFamily) | Where-Object { $_ }) {
    if ($f -notmatch '\A[A-Za-z0-9.-]{3,50}_[a-z0-9]{13}\z') { throw "Invalid PFN $f" }
}
if ($ExportId -and (!$ArchiveDirectory -or !$Apply)) { throw 'Targeted native export requires -ArchiveDirectory and -Apply.' }
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$out=(New-Item -ItemType Directory -Path (Join-Path $kit "results-stage09-$Phase-$stamp")).FullName
if (!$Workspace) { $Workspace=Join-Path $kit "workspace-stage09-$stamp" }
$token=[Security.Principal.WindowsIdentity]::GetCurrent()
try { $sid=$token.User.Value } finally { $token.Dispose() }
$os=Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$rows=[Collections.Generic.List[object]]::new()
$report=[ordered]@{stage=9;source=$build.source;profile=$build.validationProfile;utc=[datetimeoffset]::UtcNow;phase=$Phase
    window=$Window;capture=$Capture;family=$Family;control=$ControlFamily;actorSid=$sid;powershell="$($PSVersionTable.PSVersion)"
    build="$($os.CurrentBuild).$($os.UBR)";edition=$os.EditionID;systemFilesystem=[IO.DriveInfo]::new($env:SystemDrive).DriveFormat
    fileHashes=[ordered]@{};results=$rows}
function Save-Data($Name,$Data) {
    ConvertTo-Json -InputObject $Data -Depth 90 | Set-Content -LiteralPath (Join-Path $out $Name) -Encoding utf8NoBOM
}
function Record($Name,$Status,$Detail) {
    $rows.Add([ordered]@{name=$Name;result=$Status;detail="$Detail"})
    Save-Data 'manual.json' $report
    Write-Host "$Status $Name - $Detail"
}
function Check($Ok,$Detail) { if (!$Ok) { throw $Detail } }
function Pending($Why) { throw [System.ComponentModel.WarningException]::new($Why) }
function Probe($Name,[scriptblock]$Body) {
    try { $details=& $Body; Record $Name PASS ($details -join ' ') }
    catch [System.ComponentModel.WarningException] { Record $Name PENDING_MANUAL_VALIDATION $_.Exception.Message }
    catch { Record $Name FAIL $_.Exception.Message }
}
foreach ($file in 'app/wumgr.exe','app/wumgr.dll','app/WuMgr.Core.dll','app/WuMgr.Tui.dll') {
    $hash=(Get-FileHash -LiteralPath (Join-Path $kit $file)).Hash
    Check ($hash -eq $build.files[$file]) "Wrong kit file: $file"
    $report.fileHashes[$file]=$hash
}
function Wu([string]$Name,[string[]]$Words) {
    $start=[Diagnostics.ProcessStartInfo]::new((Join-Path $kit 'app/wumgr.exe'))
    $start.UseShellExecute=$false
    $start.RedirectStandardInput=$start.RedirectStandardOutput=$start.RedirectStandardError=$true
    $start.StandardOutputEncoding=$start.StandardErrorEncoding=[Text.UTF8Encoding]::new($false)
    foreach ($word in ($Words+@('--workspace',$Workspace,'--expect-user',$sid,'--non-interactive','--json'))) { $start.ArgumentList.Add($word) }
    $process=[Diagnostics.Process]::new()
    $process.StartInfo=$start
    try {
        [void]$process.Start()
        $process.StandardInput.Close()
        $stdout=$process.StandardOutput.ReadToEndAsync()
        $stderr=$process.StandardError.ReadToEndAsync()
        $late=!$process.WaitForExit(1000*$TimeoutSeconds)
        if ($late) { $process.Kill($true); $process.WaitForExit() }
        $json=$stdout.GetAwaiter().GetResult()
        [IO.File]::WriteAllText((Join-Path $out "$Name.json"),$json)
        [IO.File]::WriteAllText((Join-Path $out "$Name.stderr.txt"),$stderr.GetAwaiter().GetResult())
        Check (!$late) "$Name timed out. Inspect policies history for an interrupted write."
        $r=ConvertFrom-Json -InputObject $json -AsHashtable -Depth 95
        Check ($process.ExitCode -eq $r.exitCode) "$Name exit/JSON mismatch"
        if ($r.context) { Check ($r.context.actorSid -eq $sid) 'Unexpected token.' }
        return $r
    } finally { $process.Dispose() }
}
function Success($r) { Check ($r.exitCode -eq 0) "$($r.code) [$($r.exitCode)] $($r.message)" }
function Same($a,$b) { (ConvertTo-Json -Compress -Depth 15 -InputObject $a) -ceq (ConvertTo-Json -Compress -Depth 15 -InputObject $b) }
function Ref-Family([string]$f) {
    $objects=@(Get-CimInstance -Namespace 'root/cimv2/mdm/dmmap' -ClassName MDM_EnterpriseModernAppManagement_AppManagement01_02 -Filter "InstanceID='$f'" |
        Where-Object { $_.ParentID -in './Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/AppStore','./Device/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/AppStore' })
    Check ($objects.Count -eq 1) "Reference family instance count: $($objects.Count) ($f)"
    return $objects[0].DoNotUpdate
}
function Gpo-Read([string]$name) {
    $r=Wu $name @('policies','get','store')
    Check ($r.exitCode -in 0,5 -and $r.data.entries.Count -eq 1) "Incomplete global policy record: $($r.code)"
    return $r.data.entries[0]
}
function Ref-Global {
    $key=Get-Item -LiteralPath 'HKLM:\SOFTWARE\Policies\Microsoft\WindowsStore' -ErrorAction SilentlyContinue
    if ($key) { return $key.GetValue('AutoDownload',$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) }
    return $null
}
function Undo([string]$id,[string]$name) {
    $p=Wu "$name-plan" @('policies','restore',$id,'--dry-run'); Success $p
    $r=Wu $name @('policies','restore',$id,'--yes'); Success $r
    Check ($r.data.id -eq $id -and $r.data.status -eq 'restored') 'Missing verified rollback record.'
    return $r
}
function Save-Observations {
    $items=switch ($Phase) {
        'Focus08' { '08-input-visible-focused-blurred-resized-WT'; '08-input-visible-focused-blurred-resized-conhost' }
        'Observe' { "09-automatic-$Window-$Capture-target-and-control"; '09-source-and-comparable-offers' }
        'Inspect' { '09-TUI-policy-read-plan-cancel-history' }
    }
    @($items | ForEach-Object { [pscustomobject]@{name=$_;result='PENDING_MANUAL_VALIDATION';evidence=''} }) |
        Export-Csv -LiteralPath (Join-Path $out 'observations.csv')
}
Save-Data 'manual.json' $report
switch ($Phase) {
    'Inspect' {
        Probe '09-global-effective' {
            $v=Gpo-Read 'store'
            Check ($v.projectedHKLM.status -eq 'available') 'Registry projection unreadable.'
            $ref=Ref-Global
            if ($null -eq $ref) { Check ($v.projectedHKLM.value.type -eq 'Absent') 'Reference is unconfigured.' }
            else { Check ([string]$ref -ceq $v.projectedHKLM.value.data) 'Independent HKLM differs.' }
            "projection=$($v.projectedHKLM.value.type) local=$($v.configured.status) relationship=$($v.relationship) RSoP=$($v.rsop.status) MDM=$($v.mdmResult.status)"
        }
        Probe '09-device-partition' {
            $r=Wu 'family' @('policies','get','pfn','--pfn',$Family)
            if ($sid -ne 'S-1-5-18') { Check ($r.exitCode -eq 3 -and $r.code -eq 'system_required') 'Expected device-partition restriction.'; return 'LocalSystem requirement reported.' }
            if ($r.code -eq 'provider_unavailable') { Pending "$($r.message) No applicable instance for A/B/A." }
            Success $r
            $native=$r.data.entries[0].configured.value
            $ref=Ref-Family $Family
            Check (($null -eq $ref -and $native.type -eq 'Absent') -or ($null -ne $ref -and [string]$ref -eq $native.data)) 'CIM and WuMgr differ.'
            "Device leaf=$ref"
        }
        Probe '09-dry-run-confirmation' {
            $before=Wu 'history-before' @('policies','history'); Success $before
            $p=Wu 'au-plan' @('policies','plan','au','scheduled/7/23')
            if ($p.exitCode -eq 3 -and $sid -ne 'S-1-5-18') { Pending 'Read-only local GPO open denied in this token.' }
            Success $p
            Check (@($p.data.steps).Count -eq 4) 'Incomplete scheduled AU plan.'
            $reject=Wu 'no-confirm' @('policies','apply','au','scheduled/7/23')
            Check ($reject.exitCode -eq 2 -and $reject.code -eq 'confirmation_required') 'Unconfirmed mutation accepted.'
            $after=Wu 'history-after' @('policies','history'); Success $after
            Check (Same $before.data $after.data) 'Journal changed during read-only probes.'
            'Four typed plan steps, no mutation.'
        }
        Save-Observations
    }
    'GlobalRoundTrip' {
        Probe '09-global-save-restore' {
            $old=Gpo-Read 'baseline'
            Check ($old.configured.status -eq 'available') 'No comparable local GPO baseline.'
            $want=if ($old.configured.value.data -eq '2') { 'allow' } else { 'disable' }
            $n=if ($want -eq 'allow') { '4' } else { '2' }
            $p=Wu 'global-plan' @('policies','plan','store',$want); Success $p
            Check ($p.data.steps[0].desired.data -eq $n) 'Wrong GPO encoding.'
            $b=Wu 'global-apply' @('policies','apply','store',$want,'--yes')
            try {
                Success $b
                Check ($b.data.id -and $b.data.steps[0].observed.data -eq $n) 'Missing journal or configured read-back.'
                $live=Gpo-Read 'global-result'
                Check ($live.configured.value.data -eq $n) 'Reloaded local GPO differs.'
                $projection=Ref-Global
                Save-Data 'projection.json' @{utc=[datetimeoffset]::UtcNow;value=$projection;expected=$n}
                if ([string]$projection -eq $n) { Record '09-global-projection' PASS "HKLM=$n" }
                else { Record '09-global-projection' PENDING_MANUAL_VALIDATION 'Asynchronous refresh or external policy. See effective readings.' }
            } finally { if ($b.data.id) { $null=Undo $b.data.id 'global-restore' } }
            $last=Gpo-Read 'restored'
            Check (Same $last.configured.value $old.configured.value) 'Original local type/value/absence not restored.'
            'Local GPO round trip and native read-back.'
        }
    }
    'Block' {
        Probe '09-block-single-family' {
            Check ($sid -eq 'S-1-5-18') 'Use owner-controlled SYSTEM for this phase.'
            $target=Ref-Family $Family; $control=Ref-Family $ControlFamily
            Save-Data 'cim-before.json' @{target=$target;control=$control}
            if ($target -eq 1) { Pending 'Target was already blocked at baseline.' }
            $plan=Wu 'block-plan' @('policies','plan','pfn','block','--pfn',$Family); Success $plan
            Check ($plan.data.steps.Count -eq 1 -and $plan.data.steps[0].desired.data -eq '1') 'Unexpected PFN plan.'
            $b=Wu 'block-apply' @('policies','apply','pfn','block','--pfn',$Family,'--yes'); Success $b
            Check ($b.data.id -and $b.data.steps[0].observed.data -eq '1') 'Missing change ID or read-back.'
            $a=Ref-Family $Family; $c=Ref-Family $ControlFamily
            Save-Data 'cim-after.json' @{target=$a;control=$c;journalId=$b.data.id}
            Check ($a -eq 1 -and (Same $control $c)) 'Target/control read-back mismatch.'
            "Config read-back. Keep journal $($b.data.id) for Restore after window B."
        }
    }
    'Restore' {
        Probe '09-restore-by-id' {
            $r=Undo ($JournalId.ToString('D')) 'undo'
            if ($r.data.policy -eq 'pfn') {
                $v=Ref-Family $r.data.family
                $previous=$r.data.steps[0].before
                Check (($null -eq $v -and $previous.type -eq 'Absent') -or ($null -ne $v -and [string]$v -eq $previous.data)) 'Restored device CSP disagrees with independent CIM.'
            }
            "Restored $JournalId and checked configured values."
        }
    }
    'Observe' {
        Probe "09-$Window-$Capture-evidence" {
            $current=@(foreach ($pf in $Family,$ControlFamily) {
                $reg=Wu "registration-$pf" @('apps','registered','--filter',$pf); Success $reg
                $reg.data | Where-Object family -eq $pf | Select-Object family,id,currentVersion,state
            })
            Save-Data 'versions.json' $current
            $null=Gpo-Read 'global'
            foreach ($pair in @(@('target',$Family),@('control',$ControlFamily))) {
                $words=@('apps','search','--pfn',$pair[1],'--scope','current')
                if (!$OnlineCatalog) { $words+='--local' }
                $r=Wu "offers-$($pair[0])" $words
                if ($r.exitCode -ne 0) { Pending "Catalog $($pair[0]): $($r.code). See raw JSON." }
            }
            if (!@($current | Where-Object family -eq $Family).Count -or !@($current | Where-Object family -eq $ControlFamily).Count) { Pending 'Both baseline registrations are required.' }
            'Version and offer capture only. Record automatic origin and opportunity separately.'
        }
        $events=@()
        foreach ($log in 'Microsoft-Windows-AppXDeploymentServer/Operational','Microsoft-Windows-WindowsUpdateClient/Operational') {
            try { $events+=@(Get-WinEvent -FilterHashtable @{LogName=$log;StartTime=$Since.LocalDateTime} -ErrorAction Stop |
                Where-Object { $_.Message -match [regex]::Escape($Family.Split('_')[0]) -or $_.Message -match [regex]::Escape($ControlFamily.Split('_')[0]) } |
                Select-Object LogName,Id,RecordId,TimeCreated,Message) }
            catch { Save-Data ("event-status-"+$log.Split('/')[0]+'.json') @{message=$_.Exception.Message} }
        }
        Save-Data 'events.json' $events
        Record '09-automatic-behaviour' PENDING_MANUAL_VALIDATION 'Assess A/B/A2 using both comparable offers, version changes and automatic-source evidence. A read-back alone is insufficient.'
        Save-Observations
    }
    'RevisionRoundTrip' {
        Probe '09-exact-revision-hide' {
            $plan=Wu 'hide-plan' @('hide',$OfferId,'--dry-run'); Success $plan
            $before=Wu 'journal-before' @('policies','history'); Success $before
            $r=Wu 'hide' @('hide',$OfferId,'--yes')
            $after=Wu 'journal-after' @('policies','history'); Success $after
            $ids=@($before.data | ForEach-Object id)
            $match=@($after.data | Where-Object { $_.id -notin $ids -and $_.policy -eq 'revision' -and $_.steps[0].target.path -ieq $OfferId })
            try {
                if ($r.code -eq 'identity_missing') { Pending 'Exact offer unavailable.' }
                Success $r
                if (!$match.Count) { Pending 'No new change. Use a currently visible, applicable, non-mandatory offer.' }
                Check ($match.Count -eq 1 -and $match[0].steps[0].before.data -eq '0' -and $match[0].steps[0].observed.data -eq '1') 'Wrong revision or visibility.'
            } finally { if ($match.Count -eq 1) { $null=Undo $match[0].id 'unhide-original' } }
            'One exact WUA offer changed and restored.'
        }
    }
    'Focus08' {
        if (!$MissingId) { $MissingId="855e8a7c-ecb4-4ca3-b045-1dfa50104289/cff62ecb-d462-49e8-b855-731da2cd6b0b/1/CurrentUserOnly/$sid" }
        Probe '08-selected-revision' {
            $r=Wu 'selected-resources' @('apps','urls',$MissingId,'--no-network')
            if ($r.exitCode -eq 4 -and $r.code -eq 'identity_missing') { Pending 'Exact revision unavailable before transfer. No transfer attempted.' }
            Success $r
            'Revision is available for inspection; transfer remains a separate case.'
        }
        if ($ExportId) {
            Probe '08-export-phase-diagnostic' {
                $r=Wu 'cache-only-export' @('apps','export',$ExportId,'--out',$ArchiveDirectory,'--no-network','--yes')
                if ($r.exitCode -eq 4 -and $r.code -eq 'identity_missing') { Pending 'Selected revision unavailable before export.' }
                if ($r.exitCode -eq 0) { $item=$r.data[0].result; Check ($item.data.archive.verifiedPayloads.Count -gt 0) 'No verified archive.'; Record '08-new-export' PASS 'Verified archive returned.'; Pending 'Access denial did not occur in this attempt.' }
                Record '08-new-export' FAIL "$($r.code) $($r.message)"
                $d=$r.data[0].result.data
                Check ($r.exitCode -eq 3 -and $d.phase -eq 'IUpdate.CopyFromCache' -and $d.hResult -eq '0x80070005' -and $d.stagingCreated -eq $true -and $d.toExtractCabFiles -eq $false -and $d.offer.userSid -eq $sid) 'Unexpected native error or missing phase evidence.'
                Check (!@($d.resources | Where-Object { $_.url }).Count) 'Signed URL exposed.'
                'Confirmed location of native denial. Export remains FAIL.'
            }
        } else { Record '08-export-phase-diagnostic' PENDING_MANUAL_VALIDATION 'Use -ExportId on one cached, locally available leaf.' }
        Save-Observations
    }
}
Compress-Archive -Path (Join-Path $out '*') -DestinationPath "$out.zip"
Write-Host "Results: $out.zip"
