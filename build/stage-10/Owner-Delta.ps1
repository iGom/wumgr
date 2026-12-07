# Owner-only live observations. CI only parses this script.
function Measure-CatalogUpdates {
    Probe 'fix-dcat-installed-updates' {
        $argsRegion=@('--market',$Market,'--locale',$Locale)
        $r=Wu 'application-updates' (@('apps','updates')+$argsRegion)
        Assert ($r.exitCode -in 0,5) "Metadata scan failed: $($r.code)."
        $cache=Wu 'application-updates-cached' (@('apps','updates','--cached')+$argsRegion)
        Assert ($cache.exitCode -in 0,5) 'Cached observation failed.'
        if (!$CatalogFamily -or !$Reference) { Pending 'Supply a currently offered PFN and independent WUA/FE3/DisplayCatalog probe JSON. Captured all current rows.' }
        $referenceData=Get-Content -LiteralPath $Reference -Raw | ConvertFrom-Json -AsHashtable
        $candidate=@($r.data | Where-Object family -eq $CatalogFamily)
        if (!$candidate.Count) { Pending 'Selected installed family has no current WUA offer.' }
        Assert ($candidate.Count -eq 1) 'Expected one application row for the PFN.'
        $row=$candidate[0]
        if ($row.appUpdate.nativeState -in 'Installed','Hidden' -or !$row.appUpdate) { Pending 'No eligible live offer in this observation. Native rows and reference are retained.' }
        Assert ($row.state -eq 'Pending' -and $row.appUpdate.confidence -eq 'confirmed') 'No confirmed applicable projection.'
        $leaf=@($row.appUpdate.leaves | Where-Object offerId -eq $row.id)
        Assert ($row.appUpdate.nativeState -eq 'Offered' -and $null -ne $row.appUpdate.installOfferId) 'Missing applicable exact native install root.'
        Assert ($leaf.Count -eq 1) 'Selected content is absent from its own graph.'
        Assert ($leaf[0].installed -eq $false) 'Content leaf already installed or state unknown.'
        if ($null -eq $leaf[0].cached -or $leaf[0].cached) { Pending 'Choose a previously uncached exact leaf.' }
        $matches=@($referenceData.MatchedPackages | Where-Object { $_.UpdateId -eq $leaf[0].revision.updateId -and $_.Revision -eq $leaf[0].revision.revision })
        Assert ($matches.Count -eq 1) 'Independent FE3 exact match missing or ambiguous.'
        $ref=$matches[0]
        $digest=if ($ref.Sha256 -match '^[0-9a-fA-F]{64}$') { $ref.Sha256 } else { [Convert]::ToHexString([Convert]::FromBase64String($ref.Sha256)) }
        Assert ($ref.Identity -eq $leaf[0].package.fullName -and $ref.Size -eq $leaf[0].fileBytes -and $digest -eq $leaf[0].sha256) 'Identity, bytes or SHA-256 differs.'
        $main=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object PackageFamilyName -eq $CatalogFamily)
        Assert ($main.Count -eq 1 -and [string]$main[0].Version -eq $row.currentVersion) 'Local Main version differs.'
        $mainReference=@($ref.MainPackages | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" })
        if ($ref.Identity -notmatch '_neutral_~_') { $mainReference=@($ref.Identity | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" }) }
        Assert ($mainReference.Count -eq 1) 'Independent Main architecture/version differs.'
        $downloadPlan=Wu 'leaf-download-plan' @('apps','download',$row.id,'--dry-run')
        $installPlan=Wu 'root-install-plan' @('apps','install',$row.appUpdate.installOfferId,'--dry-run')
        Success $downloadPlan;Success $installPlan
        Assert ($downloadPlan.data.ids.Count -eq 1 -and $downloadPlan.data.ids[0] -ceq $row.id -and !$downloadPlan.data.installs -and
            $installPlan.data.ids.Count -eq 1 -and $installPlan.data.ids[0] -ceq $row.appUpdate.installOfferId -and $installPlan.data.installs -and
            $row.id -cne $row.appUpdate.installOfferId) 'Leaf and root plan mismatch.'
        $after=Native-Item (Wu 'post-metadata-resources' @('apps','urls',$row.id))
        Assert ($after.cached -eq $false) 'Cached state changed during the metadata-only probe.'
        Assert (@($cache.data|Where-Object { $_.id -eq $row.id -and $_.availableVersion -eq $row.availableVersion }).Count -eq 1) 'Offline replay differs.'
        Evidence 'catalog-reference' @{id=$row.id;family=$CatalogFamily;sha256=$digest;bytes=$ref.Size;referenceSha256=(Get-FileHash -LiteralPath $Reference).Hash;current=$row.currentVersion;offered=$row.availableVersion}
        "Exact applicable content matched with no observed cache transition."
    }
}
function Measure-InstallRoot([switch]$Install) {
    $scenario=if ($Install) { 'fix19-install-root' } else { 'fix19-prepare-root' }
    Probe $scenario {
        Offer
        $snapshot=Wu 'root-snapshot' @('apps','updates','--cached','--market',$Market,'--locale',$Locale)
        Assert ($snapshot.exitCode -in 0,5) 'No readable metadata snapshot in this workspace.'
        $found=@($snapshot.data | Where-Object { $_.appUpdate.installOfferId -ceq $OfferId -and $_.appUpdate.confidence -eq 'confirmed' -and $_.state -eq 'Pending' })
        if ($found.Count -ne 1) { Pending 'Select one exact applicable installation root in this account and workspace.' }
        $row=$found[0]
        Assert ($row.id -cne $OfferId -and $row.context -eq $sid) 'Content/root or SID mismatch.'
        $before=@(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFamilyName -eq $row.family)
        Evidence 'registration-before' @($before | Select-Object PackageFullName,Version,Architecture)
        if ($before.Count -ne 1 -or [string]$before[0].Version -ne $row.currentVersion) { Pending 'Main registration changed since the snapshot.' }
        $argsRoot=if ($Install) { @('apps','install',$OfferId) } else { @('apps','download',$OfferId,'--install-root') }
        $plan=Wu 'installation-root-plan' ($argsRoot+@('--dry-run'))
        Success $plan
        Assert ($plan.data.ids.Count -eq 1 -and $plan.data.ids[0] -ceq $OfferId -and
            $plan.data.installs -eq [bool]$Install -and $plan.data.payload.installRoot -eq (!$Install)) 'Wrong native action or target.'
        Confirm-Apply
        $result=Wu 'native-root' ($argsRoot+@('--yes')+@($licence | Where-Object { $_ }))
        $data=Native-Item $result
        Check-Native $data
        $after=@(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFamilyName -eq $row.family)
        Evidence 'registration-after' @($after | Select-Object PackageFullName,Version,Architecture)
        if ($Install) {
            Assert ($data.cachedBefore -eq $true -and $data.installedAfter -eq $true -and $after.Count -eq 1 -and
                [string]$after[0].Version -eq $row.availableVersion -and $before[0].Architecture -eq $after[0].Architecture) 'Exact root installation or independent Main readback missing.'
            'Explicit native installation and independent registration confirmed.'
        } else {
            Assert ($data.cachedAfter -eq $true -and $after.Count -eq 1 -and $before[0].PackageFullName -eq $after[0].PackageFullName) 'Root cache or unchanged registration not confirmed.'
            if ($data.cachedBefore -ne $false) { Pending 'Root already cached or prior cache state unknown; no observed preparation transition.' }
            'Exact uncached root prepared by WUA; original Main registration preserved.'
        }
    }
}
function Measure-CbsRestart {
    Probe 'fix-cbs-after-restart' {
        if (!$Reference) { Pending 'Supply the WuMgr raw/cbs-remove.stdout.json and adjacent cbs-remove-binding.json from before restart.' }
        $bindingPath=Join-Path (Split-Path -Parent (Resolve-Path -LiteralPath $Reference)) 'cbs-remove-binding.json'
        if (!(Test-Path -LiteralPath $bindingPath -PathType Leaf)) { Pending 'The WuMgr pre-reboot binding is unavailable.' }
        $stamp=Get-Content -Raw -LiteralPath $bindingPath | ConvertFrom-Json -AsHashtable
        if (!$CbsIdentity) { $CbsIdentity=$stamp.identity }
        $original=Get-Content -Raw -LiteralPath $Reference|ConvertFrom-Json -AsHashtable
        $sha=(Get-FileHash -LiteralPath $Reference).Hash
        Assert (Test-WuMgrRestartReceipt $original $stamp $m.source $sha $CbsIdentity) 'WuMgr receipt source, SHA, servicing code or exact identity mismatch.'
        Assert ($stamp.actorSid -and $original.context.actorSid -eq $stamp.actorSid) 'Pre-reboot session identity differs from its receipt.'
        Assert (!$CbsKb -or $original.data.servicing.before.kb -eq $CbsKb) 'Receipt KB differs.'
        $boot=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime
        Assert ($boot.ToUniversalTime() -gt ([datetimeoffset]$stamp.capturedUtc).UtcDateTime -and $boot.ToUniversalTime() -gt ([datetimeoffset]$stamp.bootUtc).UtcDateTime) 'A later boot and original receipt timestamps are required.'
        $native=Wu 'post-restart-cbs' @('cbs','show',$CbsIdentity)
        Assert (($native.code -eq 'identity_missing') -or ($native.exitCode -eq 0 -and $native.data.state -in 'Removed','Superseded','NotPresent')) 'Exact target still active.'
        $packages=Get-WindowsPackage -Online -ErrorAction Stop
        $ref=@($packages | Where-Object PackageName -ceq $CbsIdentity)
        Assert (!$ref.Count -or [string]$ref[0].PackageState -in 'Removed','Superseded','NotPresent') 'Independent CBS state differs.'
        $pending=@($packages|Where-Object { [string]$_.PackageState -in 'InstallPending','UninstallPending' })
        $rebootFlag=Test-Path 'HKLM:/SOFTWARE/Microsoft/Windows/CurrentVersion/Component Based Servicing/RebootPending'
        Evidence 'post-restart-independent' @{boot=$boot;build=$envInfo.windowsBuild;previousBuild=$stamp.windowsBuild;pending=$pending.Count;rebootPending=$rebootFlag;receiptSha=$sha;related=@($packages|Where-Object { $_.PackageName.Split('~')[0] -eq $CbsIdentity.Split('~')[0] }|Select-Object PackageName,PackageState)}
        if ($rebootFlag -or $pending.Count) { Pending 'Exact readback saved, servicing still has pending work.' }
        'Independent post-restart read and WuMgr agree.'
    }
}
function Measure-Interaction {
    $hostName=if ($HostLabel) { "$terminalKind · $HostLabel" } else { $terminalKind }
    $previousWorkspace=$env:WUMGR_WORKSPACE
    $env:WUMGR_WORKSPACE=$Workspace
    try { & (Join-Path $kit 'app/wumgr.exe') } finally { [Environment]::SetEnvironmentVariable('WUMGR_WORKSPACE',$previousWorkspace,'Process') }
    $matrix=Import-Csv (Join-Path $kit 'interaction.csv')
    foreach($test in $matrix) {
        Probe $test.id {
            $result=Read-Host "$hostName, $($test.views), $($test.expected) [pass/fail/pending]"
            if ($result -notin 'pass','fail') { Pending 'Not observed on this host.' }
            Evidence $test.id @{host=$hostName;views=$test.views;observation=(Read-Host 'Briefly record what you saw');result=$result}
            Assert ($result -eq 'pass') 'Owner reported a functional mismatch.'
            'Observed by owner in this terminal session.'
        }
    }
}
