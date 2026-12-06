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
        Assert ($row.state -eq 'Pending' -and $row.appUpdate.confidence -eq 'confirmed') 'No confirmed applicable projection.'
        $leaf=@($row.appUpdate.leaves | Where-Object offerId -eq $row.id)
        Assert ($leaf.Count -eq 1) 'Selected content is absent from its own graph.'
        if ($null -eq $leaf[0].cached -or $leaf[0].cached) { Pending 'Choose a previously uncached exact leaf.' }
        $matches=@($referenceData.MatchedPackages | Where-Object { $_.UpdateId -eq $leaf[0].revision.updateId -and $_.Revision -eq $leaf[0].revision.revision })
        Assert ($matches.Count -eq 1) 'Independent FE3 exact match missing or ambiguous.'
        $ref=$matches[0]
        $digest=[Convert]::ToHexString([Convert]::FromBase64String($ref.Sha256))
        Assert ($ref.Identity -eq $leaf[0].package.fullName -and $ref.Size -eq $leaf[0].fileBytes -and $digest -eq $leaf[0].sha256) 'Identity, bytes or SHA-256 differs.'
        $main=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object PackageFamilyName -eq $CatalogFamily)
        Assert ($main.Count -eq 1 -and [string]$main[0].Version -eq $row.currentVersion) 'Local Main version differs.'
        $mainReference=@($ref.MainPackages | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" })
        if ($ref.Identity -notmatch '_neutral_~_') { $mainReference=@($ref.Identity | Where-Object { $_ -like "*_$($row.availableVersion)_$($main[0].Architecture)_*" }) }
        Assert ($mainReference.Count -eq 1) 'Independent Main architecture/version differs.'
        $after=Native-Item (Wu 'post-metadata-resources' @('apps','urls',$row.id))
        Assert ($after.cached -eq $false) 'Cached state changed during the metadata-only probe.'
        Assert (@($cache.data|Where-Object { $_.id -eq $row.id -and $_.availableVersion -eq $row.availableVersion }).Count -eq 1) 'Offline replay differs.'
        Evidence 'catalog-reference' @{id=$row.id;family=$CatalogFamily;sha256=$digest;bytes=$ref.Size;referenceSha256=(Get-FileHash -LiteralPath $Reference).Hash;current=$row.currentVersion;offered=$row.availableVersion}
        "Exact applicable content matched with no observed cache transition."
    }
}
function Measure-CbsRestart {
    Probe 'fix-cbs-after-restart' {
        if (!$CbsIdentity -or !$Reference) { Pending 'Supply exact CBS identity and raw/cbs-remove.stdout.json from the pre-reboot session.' }
        $original=Get-Content -Raw -LiteralPath $Reference|ConvertFrom-Json -AsHashtable
        Assert ($original.rebootRequired -and $original.data.servicing.before.identity -ceq $CbsIdentity) 'Prior servicing receipt mismatch.'
        $boot=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime
        Assert ($boot.ToUniversalTime() -gt (Get-Item -LiteralPath $Reference).LastWriteTimeUtc) 'A later boot and original receipt timestamps are required.'
        $native=Wu 'post-restart-cbs' @('cbs','show',$CbsIdentity)
        Assert (($native.code -eq 'identity_missing') -or ($native.exitCode -eq 0 -and $native.data.state -in 'Removed','Superseded','NotPresent')) 'Exact target still active.'
        $packages=Get-WindowsPackage -Online -ErrorAction Stop
        $ref=@($packages | Where-Object PackageName -ceq $CbsIdentity)
        Assert (!$ref.Count -or [string]$ref[0].PackageState -in 'Removed','Superseded','NotPresent') 'Independent CBS state differs.'
        Evidence 'post-restart-independent' @{boot=$boot;receiptSha=(Get-FileHash $Reference).Hash;related=@($packages|Where-Object { $_.PackageName.Split('~')[0] -eq $CbsIdentity.Split('~')[0] }|Select-Object PackageName,PackageState)}
        'Independent post-restart read and WuMgr agree.'
    }
}
function Measure-Interaction {
    $hostName=Read-Host 'Host name and version (Windows Terminal / Canary or conhost)'
    if (!$hostName) { throw 'Identify the host.' }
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
