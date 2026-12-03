# Owner-only. Compare identical WUA search parameters with the saved graph and focused projection.
function Read-ComparisonGraph($plan) {
    $session=New-Object -ComObject Microsoft.Update.Session
    $session.ClientApplicationID='WuMgr.Stage10.Reference'
    $searcher=$session.CreateUpdateSearcher()
    $searcher.ServerSelection=3
    $searcher.ServiceID=$plan.service
    $searcher.SearchScope=2
    $searcher.Online=[bool]$plan.online
    $searcher.IncludePotentiallySupersededUpdates=[bool]$plan.includeSuperseded
    $result=$searcher.Search($plan.criteria)
    $roots=[Collections.Generic.HashSet[string]]::new()
    $nodes=[Collections.Generic.Dictionary[string,bool]]::new()
    $edges=[Collections.Generic.HashSet[string]]::new()
    function Visit($update,[string]$parent) {
        $id="$($update.Identity.UpdateID.ToLowerInvariant()).$($update.Identity.RevisionNumber)"
        if ($parent) { [void]$edges.Add("$parent>$id") } else { [void]$roots.Add($id) }
        if (!$nodes.TryAdd($id,[bool]$update.IsDownloaded)) { return }
        foreach ($child in $update.BundledUpdates) { Visit $child $id }
    }
    foreach ($root in $result.Updates) { Visit $root '' }
    @{roots=@($roots | Sort-Object);nodes=@($nodes.Keys | Sort-Object);edges=@($edges | Sort-Object);
        downloaded=$nodes;resultCode=[int]$result.ResultCode;warnings=[int]$result.Warnings.Count}
}
function Compare-DCAT {
    Probe 'dcat-selector-diagnostic' {
        Offer
        $k=$OfferId.Split('/')
        Assert ($k.Count -eq 5 -and $k[0] -eq '855e8a7c-ecb4-4ca3-b045-1dfa50104289' -and
            $k[4] -eq $sid -and $k[3] -eq 'CurrentUserOnly') 'Supply a current-user DCAT revision from this account.'
        $target="$($k[1].ToLowerInvariant()).$($k[2])"
        $cells=[Collections.Generic.List[object]]::new()
        foreach ($online in $false,$true) { foreach ($exact in $false,$true) { foreach ($old in $false,$true) {
            $label="online-$online-exact-$exact-superseded-$old"
            $argsForSearch=@('apps','search','--scope','current')
            if (!$online) { $argsForSearch+='--local' }
            if ($exact) { $argsForSearch+=@('--update-id',$k[1],'--revision',$k[2]) }
            $argsForSearch+=$(if ($old) { '--superseded' } else { '--no-superseded' })
            $reply=Wu $label $argsForSearch
            if ($reply.exitCode -ne 0) {
                $cells.Add(@{label=$label;error=$reply.code});continue
            }
            $plan=$reply.applications.search
            Assert ($plan.online -eq $online -and $plan.includeSuperseded -eq $old) 'Product search flags differ from requested cell.'
            $snapshot=(Get-Content (Join-Path $Workspace "Applications/$sid/dcat.v1.json") -Raw | ConvertFrom-Json).value
            function KeyOf($id) { "$($id.updateId.ToLowerInvariant()).$($id.revision)" }
            $product=@{roots=@($snapshot.roots | ForEach-Object { KeyOf $_ } | Sort-Object);
                nodes=@($snapshot.nodes | ForEach-Object { KeyOf $_.id } | Sort-Object);
                edges=@($snapshot.edges | ForEach-Object { "$(KeyOf $_.parent)>$(KeyOf $_.child)" } | Sort-Object)}
            try { $native=Read-ComparisonGraph $plan }
            catch { $cells.Add(@{label=$label;error=$_.Exception.Message;hResult=$_.Exception.HResult;plan=$plan});continue }
            $difference=@{}
            foreach ($field in 'roots','nodes','edges') {
                $referenceSet=[Collections.Generic.HashSet[string]]::new([string[]]$native[$field])
                $productSet=[Collections.Generic.HashSet[string]]::new([string[]]$product[$field])
                $difference[$field]=@(
                    foreach ($key in $referenceSet) { if (!$productSet.Contains($key)) { @{id=$key;only='reference'} } }
                    foreach ($key in $productSet) { if (!$referenceSet.Contains($key)) { @{id=$key;only='product'} } }
                )
            }
            $row=$snapshot.nodes | Where-Object { (KeyOf $_.id) -eq $target }
            $focused=$OfferId -in @($reply.data.id)
            $cells.Add(@{label=$label;plan=$plan;rawOwner=$native;rawProduct=$product;differences=$difference;
                rawTarget=$target -in $product.nodes;focusedTarget=$focused;focusedCount=$reply.applications.directMatchCount;
                cachedProduct=$row.metadata.downloaded;cachedReference=$(if ($native.downloaded.ContainsKey($target)) { $native.downloaded[$target] });issues=$reply.applications.issues})
        } } }
        Evidence 'selector-cells' $cells
        if (@($cells | Where-Object { $_.error -or $_.rawOwner.resultCode -ne 2 -or $_.rawOwner.warnings -or $_.issues.Count }).Count) { Pending 'Some native reads were unavailable; inspect each recorded cell.' }
        foreach($cell in $cells) {
            foreach ($field in 'roots','nodes','edges') {
                if ($cell.differences[$field].Count) { Pending "Raw native observations differ at $($cell.label). Compare dates and exact revision sets." }
            }
            if ($cell.rawTarget -and $cell.cachedProduct -ne $cell.cachedReference) { Pending "Native cache flags differ at $($cell.label). Preserve the timestamped observations." }
            if ($cell.label -like '*-exact-True-*') { Assert ($cell.rawTarget -eq $cell.focusedTarget) 'Focused presence differs from the exact raw match.' }
        }
        'Eight independent cells captured with exact roots, revisions, edges, flags and local cache evidence.'
    }
}
