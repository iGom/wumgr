# Owner-only live observations. CI only parses this script.
function Read-StubReference([string]$Pfn,[string]$FullName) {
    $exe=Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
    $scriptPath=Join-Path $kit 'Read-StubPreference51.ps1'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Independent Windows PowerShell 5.1 host unavailable.' }
    $psi=[Diagnostics.ProcessStartInfo]::new($exe)
    $psi.UseShellExecute=$false
    $psi.RedirectStandardOutput=$psi.RedirectStandardError=$true
    $psi.StandardOutputEncoding=$psi.StandardErrorEncoding=[Text.UTF8Encoding]::new($false)
    foreach ($arg in @('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',$scriptPath,'-Family',$Pfn,'-FullName',$FullName)) { $psi.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($psi)
    try {
        $stdout=$child.StandardOutput.ReadToEndAsync();$stderr=$child.StandardError.ReadToEndAsync()
        if (!$child.WaitForExit(30000)) { $child.Kill($true);throw 'Independent Windows PowerShell 5.1 read timed out.' }
        $outText=$stdout.GetAwaiter().GetResult();$errText=$stderr.GetAwaiter().GetResult()
        Evidence 'stub-reference-host' @{exit=$child.ExitCode;stderr=$errText;stdout=$outText}
        if ($child.ExitCode -ne 0) { throw "Independent PS5.1 WinRT reference failed with exit $($child.ExitCode). See raw/stub-reference-host.json." }
        return ($outText | ConvertFrom-Json -AsHashtable)
    } finally { $child.Dispose() }
}

function Measure-CatalogUpdates {
    $variants=$Phase -eq 'CatalogVariants'
    $caseId=if ($variants) { 'fix21-catalog-variant' } else { 'fix-dcat-installed-updates' }
    Probe $caseId {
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
        if ($null -eq $leaf[0].cached -or (!$variants -and $leaf[0].cached)) { Pending 'Choose a previously uncached exact leaf.' }
        $matches=@($referenceData.MatchedPackages | Where-Object { $_.UpdateId -eq $leaf[0].revision.updateId -and $_.Revision -eq $leaf[0].revision.revision })
        Assert ($matches.Count -eq 1) 'Independent FE3 exact match missing or ambiguous.'
        $ref=$matches[0]
        $digest=if ($ref.Sha256 -match '^[0-9a-fA-F]{64}$') { $ref.Sha256 } else { [Convert]::ToHexString([Convert]::FromBase64String($ref.Sha256)) }
        Assert ($ref.Identity -eq $leaf[0].package.fullName -and $ref.Size -eq $leaf[0].fileBytes -and $digest -eq $leaf[0].sha256) 'Identity, bytes or SHA-256 differs.'
        $main=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object PackageFamilyName -eq $CatalogFamily)
        Assert ($main.Count -eq 1 -and [string]$main[0].Version -eq $row.currentVersion) 'Local Main version differs.'
        $mainReference=@($ref.MainPackages | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" })
        if ($ref.Identity -notmatch '_neutral_~_') { $mainReference=@($ref.Identity | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" }) }
        if (!$variants) { Assert ($mainReference.Count -eq 1) 'Independent Main architecture/version differs.' }
        if ($variants) {
            if (!$ExpectedMain -or !$IdentitySource) { Pending 'Supply independently expected Main full name and identity source.' }
            Assert ($row.appUpdate.targetMain.fullName -ceq $ExpectedMain -and $ExpectedMain -cin $mainReference -and
                $row.appUpdate.identitySource -ceq $IdentitySource -and $row.appUpdate.selectionReason) 'Exact Main, selection reason or metadata provenance differs.'
            if ($row.appUpdate.selectionReason -like 'native_preference_*') {
                $sample=Read-StubReference $CatalogFamily $main[0].PackageFullName
                Assert (Test-StubReference $sample $sid $CatalogFamily $main[0].PackageFullName $row.appUpdate.selectionReason) 'Independent PS5.1 Full/Stub preference, account or Main differs.'
            }
        }
        $downloadPlan=Wu 'leaf-download-plan' @('apps','download',$row.id,'--dry-run')
        $installPlan=Wu 'root-install-plan' @('apps','install',$row.appUpdate.installOfferId,'--dry-run')
        Success $downloadPlan;Success $installPlan
        Assert ((Test-ExactAppPlan $downloadPlan $row.id Leaf) -and
            (Test-ExactAppPlan $installPlan $row.appUpdate.installOfferId Install) -and $row.id -cne $row.appUpdate.installOfferId) 'Leaf and root plan mismatch.'
        $prepare=Wu 'root-prepare-plan' @('apps','download',$row.appUpdate.installOfferId,'--install-root','--dry-run')
        Assert (Test-ExactAppPlan $prepare $row.appUpdate.installOfferId Prepare) 'Preparation must use the exact root and download only.'
        $after=Native-Item (Wu 'post-metadata-resources' @('apps','urls',$row.id))
        Assert ($after.cached -is [bool] -and $after.cached -eq $leaf[0].cached) 'Cached state changed during the metadata-only probe.'
        Assert (@($cache.data|Where-Object { $_.id -eq $row.id -and $_.availableVersion -eq $row.availableVersion }).Count -eq 1) 'Offline replay differs.'
        Evidence 'catalog-reference' @{id=$row.id;family=$CatalogFamily;sha256=$digest;bytes=$ref.Size;referenceSha256=(Get-FileHash -LiteralPath $Reference).Hash;current=$row.currentVersion;offered=$row.availableVersion}
        if ($variants) {
            Evidence 'variant-projection' @{source=$m.source;exe=$m.files['app/wumgr.exe'];sid=$sid;family=$CatalogFamily;root=$row.appUpdate.installOfferId;leaf=$row.id;target=$ExpectedMain;old=$main[0].PackageFullName;identitySource=$IdentitySource;reason=$row.appUpdate.selectionReason;observed=[datetimeoffset]::UtcNow}
        }
        "Exact applicable content matched with no observed cache transition."
    }
}
function Measure-VariantAfter {
    Probe 'fix21-main-readback' {
        if (!$Reference) { Pending 'Supply the raw/variant-projection.json from CatalogVariants.' }
        $prediction=Get-Content -Raw -LiteralPath $Reference | ConvertFrom-Json -AsHashtable
        Assert ($prediction.source -ceq $m.source -and $prediction.exe -eq $m.files['app/wumgr.exe'] -and $prediction.sid -ceq $sid -and
            $prediction.target -and $prediction.old -cne $prediction.target -and $prediction.root -and $prediction.leaf) 'Wrong binary, account or incomplete projection receipt.'
        $registrations=@(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFamilyName -ceq $prediction.family)
        Evidence 'current-main' @($registrations | Select-Object PackageFullName,PackageFamilyName,Version,Architecture)
        if ($prediction.target -cin @($registrations.PackageFullName)) { return 'Independently observed the predicted full Main registered.' }
        try {
            $all=@(Get-AppxPackage -AllUsers -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFullName -ceq $prediction.target)
            $states=@(foreach ($p in $all) { foreach ($u in $p.PackageUserInformation) { [string]$u.InstallState } })
            Evidence 'staged-readback' @{target=$prediction.target;states=$states}
        } catch { Pending "All-users staged evidence unavailable. $($_.Exception.Message)" }
        if ('Staged' -notin $states) { Pending 'The expected Main is not observable as staged or registered in the available readback.' }
        'The exact predicted Main is present as Staged in machine inventory. This readback does not establish user registration or staging time.'
    }
}

function Measure-DeferredStatus {
    if (!$OfferId) { foreach ($id in 'fix22-status','fix22-deferred') { Probe $id { Pending 'Supply an exact current-user installation root from this workspace.' } }; return }
    $response=Wu 'exact-install-status' @('apps','install-status',$OfferId,'--no-network')
    $item=@($response.data)[0]
    $observation=$item.result.data.status
    Probe 'fix22-status' {
        if ($item.result.code -in 'identity_missing','catalog_scan_error','catalog_incomplete') { Pending "Root observation: $($item.result.code). See native HRESULT and history." }
        Assert ($item.result.exitCode -eq 0 -and $observation.offer.userSid -ceq $sid -and $observation.offer.scope -ceq 'CurrentUserOnly') 'Exact current-user status missing.'
        $key=$observation.offer
        Assert ("$($key.service)/$($key.updateId)/$($key.revision)/$($key.scope)/$($key.userSid)" -eq $OfferId) 'Returned a different root.'
        $binding=$observation.record.binding
        if (!$binding) { Pending 'No confirmed before/target Main binding in this workspace.' }
        $independent=@(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFamilyName -eq $binding.family | ForEach-Object PackageFullName)
        Evidence 'independent-registration' @{fullNames=$independent;historyCount=@($observation.record.attempts).Count}
        Assert ($observation.registration.state -eq 'observed' -and ($independent.Count -eq @($observation.registration.currentMains).Count) -and
            !(Compare-Object @($independent | Sort-Object) @($observation.registration.currentMains | Sort-Object))) 'Registered Mains differ.'
        if ($null -eq $observation.registration.oldPending.value -or $null -eq $observation.registration.targetPending.value) { Pending 'Pending API returned unknown. Raw per-SID readback retained.' }
        Assert ($observation.wua.graph -ceq $binding.graph -and $observation.registration.processes.state -in 'verified','not_found','unavailable') 'Graph or process evidence missing.'
        'Bound exact root, native registration and process observations.'
    }
    Probe 'fix22-deferred' {
        $attempts=@($observation.record.attempts)
        if (!$attempts.Count -or !$attempts[-1] -or $attempts[-1].operation -ne 'packages_in_use') { Pending 'No recorded packages_in_use attempt for this offer and kit.' }
        $failed=$attempts[-1]
        Assert ($failed.native.item -ceq 'orcFailed' -and $failed.native.itemHResult -eq -2147009278 -and $failed.observedAt) 'Native item failure not preserved.'
        if ($observation.state -ne 'installed_deferred') { Pending "Current observation $($observation.state). Retain this file, then reread after normal owner activity if appropriate." }
        Assert ($observation.wua.installed -eq $true -and $observation.registration.oldPending.value -is [bool] -and !$observation.registration.oldPending.value -and
            $observation.registration.targetPending.value -is [bool] -and !$observation.registration.targetPending.value -and
            $observation.record.binding.targetMain -cin @($observation.registration.currentMains) -and
            $observation.record.binding.targetMain -cin @(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | ForEach-Object PackageFullName)) 'Exact deferred completion unavailable.'
        'Original WUA failure and independent subsequent registration coexist in the receipt.'
    }
}
function Measure-InstallRoot([switch]$Install) {
    $scenario=if ($Install) { 'fix19-install-root' } else { 'fix19-prepare-root' }
    Probe $scenario {
        Offer
        $snapshot=Wu 'root-snapshot' @('apps','updates','--cached','--market',$Market,'--locale',$Locale)
        Assert ($snapshot.exitCode -in 0,5) 'No readable metadata snapshot in this workspace.'
        $found=@($snapshot.data | Where-Object { $_.appUpdate.installOfferId -ceq $OfferId -and $_.appUpdate.confidence -eq 'confirmed' -and $_.state -eq 'Pending' })
        if ($found.Count -ne 1) {
            $why=Get-CatalogRootUnavailable $snapshot $OfferId $sid
            Evidence 'root-availability' $why
            Pending $why.message
        }
        $row=$found[0]
        Assert ($row.id -cne $OfferId -and $row.context -eq $sid) 'Content/root or SID mismatch.'
        $before=@(Get-AppxPackage -PackageTypeFilter Main -ErrorAction Stop | Where-Object PackageFamilyName -eq $row.family)
        Evidence 'registration-before' @($before | Select-Object PackageFullName,Version,Architecture)
        if ($before.Count -ne 1 -or [string]$before[0].Version -ne $row.currentVersion) { Pending 'Main registration changed since the snapshot.' }
        $argsRoot=if ($Install) { @('apps','install',$OfferId) } else { @('apps','download',$OfferId,'--install-root') }
        $plan=Wu 'installation-root-plan' ($argsRoot+@('--dry-run'))
        Success $plan
        $purpose=if ($Install) { 'Install' } else { 'Prepare' }
        Assert (Test-ExactAppPlan $plan $OfferId $purpose) 'Wrong native action or target.'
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
