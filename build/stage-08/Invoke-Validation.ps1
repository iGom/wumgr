#requires -Version 7.2
[CmdletBinding()]
param([switch]$Focus07, [switch]$Download, [switch]$ForceDownload, [switch]$Renew, [switch]$Export, [switch]$AcceptEula,
    [string]$ContentId, [string]$ArchiveDirectory, [string]$BlockMap, [string]$VerifyFile, [string]$Sha256,
    [Nullable[long]]$Size, [string]$DeployFile, [string[]]$Dependencies=@(), [string]$InstallOffer,
    [ValidateRange(30,14400)][int]$TimeoutSeconds=1800)
$ErrorActionPreference='Stop'
$kit=$PSScriptRoot
$build=Get-Content -LiteralPath (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json -AsHashtable
if ($build.validationProfile -ne 'stage08-payloads' -or $build.rid -ne 'win-x64') { throw 'Expected the Stage 08 win-x64 kit.' }
$who=[Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $sid=$who.User.Value
    $admin=([Security.Principal.WindowsPrincipal]::new($who)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
} finally { $who.Dispose() }
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$out=(New-Item -ItemType Directory (Join-Path $kit "results-stage08-$stamp")).FullName
$work=(New-Item -ItemType Directory (Join-Path $kit "workspace-stage08-$stamp")).FullName
if (!$ArchiveDirectory) { $ArchiveDirectory=Join-Path $kit 'archive' }
$os=Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$steps=[Collections.Generic.List[object]]::new()
$report=[ordered]@{stage=8; profile=$build.validationProfile; source=$build.source; utc=[DateTimeOffset]::UtcNow; actorSid=$sid
    administrator=$admin; build="$($os.CurrentBuild).$($os.UBR)"; edition=$os.EditionID; architecture=$env:PROCESSOR_ARCHITECTURE
    systemFilesystem=(Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))).FileSystem; archiveDirectory=$ArchiveDirectory
    fileHashes=[ordered]@{}; results=$steps}
foreach ($name in 'app/wumgr.exe','app/wumgr.dll','app/WuMgr.Core.dll','app/WuMgr.Tui.dll') {
    $hash=(Get-FileHash -LiteralPath (Join-Path $kit $name)).Hash
    if ($hash -ne $build.files[$name]) { throw "Hash mismatch: $name" }
    $report.fileHashes[$name]=$hash
}
function Record($Name,$Status,$Detail) {
    $steps.Add([ordered]@{name=$Name;result=$Status;detail=$Detail})
    $report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $out 'manual.json') -Encoding utf8NoBOM
    Write-Host "$Status $Name - $Detail"
}
function Check([bool]$Condition,[string]$Message) { if (!$Condition) { throw $Message } }
function Pending([string]$Why) { throw [System.ComponentModel.WarningException]::new($Why) }
function Probe([string]$Name,[scriptblock]$Body) {
    try { $detail=& $Body; Record $Name PASS ($detail -join ' ') }
    catch [System.ComponentModel.WarningException] { Record $Name PENDING_MANUAL_VALIDATION $_.Exception.Message }
    catch { Record $Name FAIL $_.Exception.Message }
}
function Run-Wu([string]$Name,[string[]]$Words,[int[]]$Expected=@(0)) {
    $psi=[Diagnostics.ProcessStartInfo]::new((Join-Path $kit 'app/wumgr.exe'))
    $psi.UseShellExecute=$false
    $psi.RedirectStandardInput=$psi.RedirectStandardOutput=$psi.RedirectStandardError=$true
    $psi.StandardOutputEncoding=$psi.StandardErrorEncoding=[Text.UTF8Encoding]::new($false)
    foreach ($word in ($Words+@('--workspace',$work,'--json','--non-interactive'))) { $psi.ArgumentList.Add($word) }
    $p=[Diagnostics.Process]::new()
    $p.StartInfo=$psi
    try {
        [void]$p.Start()
        $p.StandardInput.Close()
        $stdout=$p.StandardOutput.ReadToEndAsync()
        $stderr=$p.StandardError.ReadToEndAsync()
        $late=!$p.WaitForExit(1000*$TimeoutSeconds)
        if ($late) { $p.Kill($true); $p.WaitForExit() }
        $json=$stdout.GetAwaiter().GetResult()
        [IO.File]::WriteAllText((Join-Path $out "$Name.stdout.json"),$json)
        [IO.File]::WriteAllText((Join-Path $out "$Name.stderr.txt"),$stderr.GetAwaiter().GetResult())
        Check (!$late) "$Name timed out"
        $r=ConvertFrom-Json -InputObject $json -AsHashtable -Depth 80
        Check ($p.ExitCode -eq $r.exitCode -and $p.ExitCode -in $Expected) "Expected $Expected, got $($p.ExitCode) ($($r.code)): $($r.message)"
        if ($r.context) { Check ($r.context.actorSid -eq $sid) 'Unexpected executing SID.' }
        return $r
    } finally { $p.Dispose() }
}
function Read-Reference([string]$View,[string]$HostName,[string]$Targets) {
    $path=Join-Path $out "$View-$HostName.json"
    $script=Join-Path $kit 'Read-PackageReference.ps1'
    if ($HostName -eq 'pwsh') { & $script -View $View -OutputPath $path -TargetList $Targets }
    else {
        $exe=Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
        & $exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $script -View $View -OutputPath $path -TargetList $Targets
        if ($LASTEXITCODE) { throw "Windows PowerShell reference failed. Exit $LASTEXITCODE." }
    }
    return (Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable)
}
function Compare-Reference([string]$View,$Native) {
    $targets=Join-Path $out 'native-staged-names.txt'
    if ($View -eq 'Staged') {
        $actual=@($Native | Where-Object state -eq 'Staged' | ForEach-Object id | Sort-Object -Unique)
        if ($actual.Count -eq 0) { Pending 'No native staged rows are present.' }
        @($actual | ForEach-Object { $_.Split('/')[-1] }) | Set-Content -LiteralPath $targets
    } else {
        $actual=@($Native | ForEach-Object family | Sort-Object -Unique)
        if (!(Test-Path -LiteralPath $targets)) { [IO.File]::WriteAllText($targets,'') }
    }
    $sawComparable=$false
    foreach ($hostName in 'pwsh','winps') {
        $reference=Read-Reference $View $hostName $targets
        if (!$reference.succeeded) { continue }
        $rows=@($reference.rows)
        $unresolved=0
        if ($View -eq 'Staged') {
            $unresolved=@($rows | Where-Object { $_.state -eq 'Staged' -and !$_.sid }).Count
            $expected=@($rows | Where-Object { $_.state -eq 'Staged' -and $_.sid } | ForEach-Object { "state/$($_.sid)/$($_.fullName)" } | Sort-Object -Unique)
        } else { $expected=@($rows | ForEach-Object family | Sort-Object -Unique) }
        $delta=@(foreach ($key in $expected) { if ($key -notin $actual) { [ordered]@{side='referenceOnly';key=$key} } }
            foreach ($key in $actual) { if ($key -notin $expected) { [ordered]@{side='wuMgrOnly';key=$key} } })
        [ordered]@{reference=$expected;native=$actual;unresolved=$unresolved;differences=$delta} | ConvertTo-Json -Depth 8 |
            Set-Content -LiteralPath (Join-Path $out "$View-$hostName-differences.json")
        $sawComparable=$true
        if (!$delta.Count -and !$unresolved) { return "$($actual.Count) complete keys match $hostName; zero differences." }
    }
    if (!$sawComparable) { Pending 'Native WuMgr succeeded; neither reference provider returned an inventory. See both host error records.' }
    throw 'Reference inventory differs or contains an unresolved SID. See both raw projections and complete set differences.'
}
if ($Focus07) {
    if ($sid -eq 'S-1-5-18') {
        foreach ($area in 'updates','apps') {
            Probe "07-system-$area-scope" {
                $r=Run-Wu "scope-$area" @($area,'search','--scope','both','--local') 5
                $machine=@($r.searches | Where-Object scope -eq 'MachineOnly')
                $user=@($r.searches | Where-Object scope -eq 'CurrentUserOnly')
                Check ($r.code -eq 'partial' -and $machine.Count -eq 1 -and $machine[0].exitCode -eq 0 -and $null -ne $machine[0].count) 'Machine observation missing.'
                Check ($user.Count -eq 1 -and $user[0].exitCode -eq 4 -and $user[0].code -eq 'unsupported_search_scope' -and
                    $user[0].hResult -eq -2145124283 -and $null -eq $user[0].count) 'Wrong failed scope/HRESULT.'
                "Machine count $($machine[0].count); rejected CurrentUserOnly, preserved HRESULT."
            }
        }
    }
    if ($admin) {
        Probe '07-staged-reference' { $native=Run-Wu 'native-states' @('apps','users'); Compare-Reference 'Staged' $native.data }
        if ($sid -ne 'S-1-5-18') {
            Probe '07-administrator-provisioning-reference' { $native=Run-Wu 'native-provisioned' @('apps','provisioned'); Compare-Reference 'Provisioned' $native.data }
        }
    } else { Record '07-privileged-references' PENDING_MANUAL_VALIDATION 'Use the targeted administrator or SYSTEM context.' }
} else {
    $service='855e8a7c-ecb4-4ca3-b045-1dfa50104289'
    $r1="$service/cff62ecb-d462-49e8-b855-731da2cd6b0b/1/CurrentUserOnly/$sid"
    if (!$ContentId) { $ContentId=$r1 }
    $report.contentId=$ContentId
    $terms=if ($AcceptEula) { @('--accept-eula') } else { @() }
    $refs=@()
    if ($Sha256) { $refs+=@('--sha256',$Sha256) }
    if ($null -ne $Size) { $refs+=@('--size',[string]$Size) }
    if ($BlockMap) { $refs+=@('--block-map',(Resolve-Path -LiteralPath $BlockMap).Path) }
    Probe '08-side-effect-free-plan' {
        $r=Run-Wu 'export-plan' @('apps','export',$ContentId,'--out',$ArchiveDirectory,'--no-network','--dry-run')
        $p=$r.data.operation
        Check ($p.copiesFromCache -and $p.verifiesArchive -and !$p.transfersPayloads -and !$p.installs) 'Export plan has unexpected effects.'
        $r=Run-Wu 'offline-refusal' @('apps','renew',$ContentId,'--no-network','--dry-run') 4
        Check ($r.code -eq 'network_disabled') 'Wrong refusal for offline renewal.'
        'Cache export only; network renewal refused before transfer.'
    }
    function Item($Response,[string]$Selected) {
        $rows=@($Response.data)
        Check ($rows.Count -eq 1) 'Expected one exact result.'
        $k=$rows[0].identity
        Check ("$($k.service)/$($k.updateId)/$($k.revision)/$($k.scope)/$($k.userSid)" -eq $Selected) 'Returned another identity.'
        return $rows[0].result
    }
    Probe '08-before-resources' {
        $r=Run-Wu 'resources-before' @('apps','urls',$ContentId,'--no-network') @(0,4)
        if ($r.code -eq 'identity_missing') { Pending 'Exact revision unavailable in local WUA metadata.' }
        Check ($r.exitCode -eq 0) $r.message
        $item=Item $r $ContentId
        foreach ($x in $item.data.resources) { Check (!$x.url) 'Signed URL leaked into ordinary output.' }
        "Local resource count $(@($item.data.resources).Count); no transfer."
    }
    function Transfer([string]$Verb,[bool]$Forced) {
        $words=@('apps',$Verb,$ContentId,'--yes')+$terms
        if ($Verb -eq 'download' -and $Forced) { $words+='--force' }
        $r=Run-Wu "$Verb-$Forced" $words @(0,4,5)
        if ($r.code -eq 'identity_missing') { Pending 'Selected revision unavailable before native transfer.' }
        Check ($r.exitCode -ne 4) $r.message
        $item=Item $r $ContentId
        $d=$item.data
        Check ($d.native.item -eq 'orcSucceeded' -and $d.native.overall -eq 'orcSucceeded' -and $d.native.itemHResult -ge 0 -and $d.native.overallHResult -ge 0 -and
            $d.forced -eq $Forced) "Native transfer did not succeed: $($item.code)."
        foreach ($x in @($d.before)+@($d.after)) { Check (!$x.url) 'Signed URL leaked into ordinary output.' }
        if ($Forced) { $script:forcedTransfer=$d }
        if ($Forced -and $ContentId -eq $r1) { $script:r1Transfer=$d }
        if ($Verb -eq 'renew' -and $d.renewal -ne 'extended_expiry') { Pending "Forced download succeeded. Signed expiry change: $($d.renewal)." }
        Check ($item.exitCode -eq 0) 'Transfer result contains partial metadata or warnings; inspect JSON.'
        "$($d.native.item), forced=$Forced, installedBefore=$($d.installedBefore), renewal=$($d.renewal)"
    }
    if ($Download) { Probe '08-download-only' { Transfer 'download' $false } } else { Record '08-download-only' PENDING_MANUAL_VALIDATION 'Use -Download on a selected revision.' }
    if ($ForceDownload) { Probe '08-forced-download' { Transfer 'download' $true } }
    if ($Renew) { Probe '08-renew-expiry' { Transfer 'renew' $true } } else { Record '08-renew-expiry' PENDING_MANUAL_VALIDATION 'Use -Renew when meaningful to compare expiries.' }
    Probe '08-installed-redownload' {
        if (!$script:forcedTransfer) { Pending 'Requires one explicitly forced transfer or renewal.' }
        if (!$script:forcedTransfer.installedBefore) { Pending 'Selected revision was not already installed.' }
        Check ($script:forcedTransfer.native.item -eq 'orcSucceeded' -and $script:forcedTransfer.cachedAfter) 'Forced transfer lacks native success or cache observation.'
        'Forced transfer of an installed revision succeeded and the exact item is cached.'
    }
    Probe '13-r1-resource-metadata' {
        if (!$script:r1Transfer) { Pending 'Requires a successful forced transfer on the exact R1 revision.' }
        $resources=@($script:r1Transfer.after | ForEach-Object resource)
        if (!$resources.Count) { Pending 'WUA still omits DownloadContents after the forced transfer.' }
        Check (@($resources | Where-Object { $_.kind -eq 'AppxBundle' -and $_.resource -eq 'b2b26bce-e375-489a-81dd-76bfd58c0357' }).Count -eq 1) 'R1 original archive resource missing.'
        Check (@($resources | Where-Object { $_.kind -eq 'WUBlockMap' -and $_.resource -eq '98a10cef-19fe-4791-b9d0-55a7b3937903' }).Count -eq 1) 'R1 external map resource missing.'
        'Both original R1 resource identities exposed on the exact revision.'
    }
    if ($Export) {
        Probe '08-cache-export' {
            $r=Run-Wu 'cache-export' (@('apps','export',$ContentId,'--out',$ArchiveDirectory,'--no-network','--yes')+$refs) @(0,4)
            if ($r.code -eq 'identity_missing') { Pending 'Selected revision unavailable before CopyFromCache.' }
            Check ($r.exitCode -eq 0) $r.message
            $archive=(Item $r $ContentId).data.archive
            Check ((Test-Path -LiteralPath (Join-Path $archive.directory 'archive.v1.json')) -and @($archive.verifiedPayloads).Count -gt 0) 'Published archive missing.'
            foreach ($p in $archive.verifiedPayloads) {
                $path=Join-Path $archive.directory $p.fileName
                Check ($p.verified -and $p.trustStatus -eq 0 -and $p.integrity.zipEntries -gt 0 -and $p.sha256 -eq (Get-FileHash -LiteralPath $path).Hash -and $p.bytes -eq (Get-Item -LiteralPath $path).Length) 'Independent hash, size or trust field mismatch.'
                if ($ContentId -eq $r1) {
                    Check ($p.bytes -eq 205431552 -and $p.sha256 -eq 'ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab' -and
                        $p.structure.identity.family -eq 'Microsoft.GamingServices_8wekyb3d8bbwe' -and $p.structure.identity.version -eq '39.119.20001.0' -and
                        @($p.structure.members).Count -eq 102) 'R1 bytes, identity or bundle members mismatch.'
                    if ($BlockMap) { Check ($p.verifiedExternalBlocks -eq 6270) 'R1 map must verify all 6270 blocks.' }
                }
                if (!$script:firstFile) { $script:firstFile=$path }
            }
            "Verified original payloads in $($archive.directory)"
        }
    } else { Record '08-cache-export' PENDING_MANUAL_VALIDATION 'Use -Export after selecting a cached content revision.' }
    if (!$VerifyFile) { $VerifyFile=$script:firstFile }
    if ($VerifyFile) {
        Probe '08-local-verify' {
            $r=Run-Wu 'verify' (@('apps','verify','--file',$VerifyFile,'--no-network')+$refs)
            Check ($r.data.verified -and $r.data.sha256 -eq (Get-FileHash -LiteralPath $VerifyFile).Hash) 'Local byte verification failed.'
            "Verified $($r.data.sha256)"
        }
        Probe '08-reject-wrong-digest' {
            $r=Run-Wu 'wrong-digest' @('apps','verify','--file',$VerifyFile,'--sha256',('0'*64)) 1
            Check ($r.code -eq 'verification_failed') 'Wrong digest must fail verification.'
            'Digest mismatch refused.'
        }
    } else { Record '08-local-verify' PENDING_MANUAL_VALIDATION 'Supply -VerifyFile or produce an export.' }
    if ($DeployFile) { Probe '08-local-deployment' {
        $words=@('apps','deploy','--yes','--file',$DeployFile)
        foreach ($dep in $Dependencies) { $words+=@('--dependency',$dep) }
        $r=Run-Wu 'deploy' $words
        Check ($r.data.observed -and @($r.data.registered).Count -gt 0) 'Exact registration missing after deployment.'
        "Activity $($r.data.activityId), registration confirmed."
    } } else { Record '08-local-deployment' PENDING_MANUAL_VALIDATION 'Opt in with -DeployFile and explicit -Dependencies.' }
    if ($InstallOffer) { Probe '08-wua-install' {
        $r=Run-Wu 'wua-install' (@('apps','install',$InstallOffer,'--yes')+$terms)
        $d=(Item $r $InstallOffer).data
        Check ($d.native.item -eq 'orcSucceeded' -and ($d.installedAfter -or $d.native.reboot)) 'Installation result unconfirmed.'
        "WUA installedAfter=$($d.installedAfter), reboot=$($d.native.reboot)"
    } } else { Record '08-wua-install' PENDING_MANUAL_VALIDATION 'Opt in with -InstallOffer for a cached installation revision.' }
}
$observations=if ($Focus07) { @('07-elevated-windows-terminal-readability','07-fallback-console-readability') } else {
    @('08-tui-leaf-selection-and-operations','08-interrupt-and-retry','08-existing-archive-retry','08-mixed-item-result','08-rejected-install-dependency','08-volume-service-and-concurrent-operation') }
$observations | ForEach-Object { [ordered]@{name=$_;result='PENDING_MANUAL_VALIDATION';observed=''} | ForEach-Object { [pscustomobject]$_ } } |
    Export-Csv -LiteralPath (Join-Path $out 'observations.csv')
Write-Host "Results: $out"
if (@($steps | Where-Object result -eq 'FAIL').Count) { exit 1 }
