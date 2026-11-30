#requires -Version 7.2
[CmdletBinding()]
param([switch]$Online, [switch]$WithTui, [ValidateRange(5,3600)][int]$ScanTimeoutSeconds = 600)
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
if ($manifest.stage -ne 6 -or $manifest.rid -ne 'win-x64') { throw 'Expected a Stage 06 win-x64 kit.' }
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$vol = Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$admin = ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$report = [ordered]@{ stage=6; source=$manifest.source; kitSha256=$hashes; build="$($cv.CurrentBuild).$($cv.UBR)"
    edition=$cv.EditionID; architecture=[Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    volume=$env:SystemDrive; fileSystem=$vol.FileSystem; elevated=$admin; results=$steps; scope='CurrentUserOnly'; callerSid=$identity.User.Value; utc=[DateTimeOffset]::UtcNow; tui='PENDING_MANUAL_VALIDATION' }
function Probe([string]$Name, [string[]]$Words, [int]$Exit, [scriptblock]$Validate) {
    $p = [Diagnostics.ProcessStartInfo]::new($product)
    $p.UseShellExecute = $false
    $p.RedirectStandardInput = $p.RedirectStandardOutput = $p.RedirectStandardError = $true
    $p.StandardOutputEncoding = $p.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
    $p.Environment['WUMGR_WORKSPACE'] = $work
    foreach ($word in ($Words + @('--json','--non-interactive','--verbose'))) { [void]$p.ArgumentList.Add($word) }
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
        $data = ConvertFrom-Json -InputObject $stdout -AsHashtable -Depth 64
        if ($code -ne $Exit -or ($data.schemaVersion -ne 1 -or $data.exitCode -ne $Exit)) {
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
    if (!$errorText) { return $data }
}
$service = '855e8a7c-ecb4-4ca3-b045-1dfa50104289'
$category = 'f2ea4abe-4e1e-48ff-9022-a8a758303181'
$pfn = 'Microsoft.GamingServices_8wekyb3d8bbwe'
$productId = '9MWPM2CQNLHN'
$scope = 'CurrentUserOnly'
function Record([string]$Name,[string]$Result,[string]$Detail) {
    $steps.Add([ordered]@{name=$Name;result=$Result;detail=$Detail})
    Write-Host "$Result $Name $Detail"
    Save-Json $report (Join-Path $out 'manual.json')
}
function Check-Scan($d, [bool]$ExpectedOnline) {
    $obs = $d.applications
    return ($d.data -is [array] -and $obs.provider -ceq 'DCAT' -and $obs.sid -ceq $identity.User.Value -and
        $obs.scope -ceq $scope -and $obs.search.service -eq $service -and $obs.search.online -eq $ExpectedOnline -and
        $obs.search.includeSuperseded -and $obs.search.criteria -eq "CategoryIDs contains '$category'" -and !$obs.fromSnapshot)
}
$packages = Probe '01-registered' @('apps','list') 0 {param($d)
    $d.data -is [array] -and $d.applications.provider -eq 'PackageManager' -and
    $d.applications.sid -eq $identity.User.Value -and !$d.applications.fromSnapshot -and
    @($d.data | Where-Object { $_.state -ne 'Registered' -or !$_.family -or !$_.currentVersion -or $_.context -ne $identity.User.Value }).Count -eq 0
}
$package = $null
if ($null -ne $packages) {
    $package = $packages.data | Where-Object family -eq $pfn | Select-Object -First 1
    if (!$package) { $package = $packages.data | Select-Object -First 1 }
}
if ($package) {
    $detail = Probe '02-package-details' @('apps','show',$package.id,'--cached') 0 {param($d)
        $d.data.row.id -eq $package.id -and $d.data.details.identity.family -eq $package.family -and
        $d.data.details.identity.version -eq $package.currentVersion -and $d.data.details.dependencies -is [array] -and $d.applications.fromSnapshot
    }
} else { Record '02-package-details' 'PENDING_MANUAL_VALIDATION' 'No registered package available for details.' }
if ($null -ne $packages) {
    $null = Probe '03-inventory-snapshot' @('apps','list','--cached','--filter',$pfn) 0 {param($d)
        $d.applications.fromSnapshot -and $d.applications.packageObservedAt -eq $packages.applications.packageObservedAt -and
        @($d.data | Where-Object family -ne $pfn).Count -eq 0 -and
        $d.data.Count -eq @($packages.data | Where-Object family -eq $pfn).Count
    }
    try {
        $reference = @(Get-AppxPackage -PackageTypeFilter Main,Framework,Resource,Bundle,Optional -ErrorAction Stop)
        $report['storeRegistered'] = @($reference | Where-Object Name -eq 'Microsoft.WindowsStore').Count -gt 0
        $report['purchaseAppRegistered'] = @($reference | Where-Object Name -eq 'Microsoft.StorePurchaseApp').Count -gt 0
        [string[]]$expect = @($reference | ForEach-Object { $_.PackageFullName } | Sort-Object -Unique)
        [string[]]$actual = @($packages.data | ForEach-Object { $_.id.Split('/')[-1] } | Sort-Object -Unique)
        $diff = @(Compare-Object -ReferenceObject $expect -DifferenceObject $actual)
        Save-Json $diff (Join-Path $out 'package-differences.json')
        Record '04-owner-appx-comparison' $(if ($diff.Count) {'FAIL'} else {'PASS'}) "$($expect.Count) reference, $($actual.Count) WuMgr, $($diff.Count) differences."
    } catch { Record '04-owner-appx-comparison' 'PENDING_MANUAL_VALIDATION' $_.Exception.Message }
} else {
    Record '03-inventory-snapshot' 'PENDING_MANUAL_VALIDATION' 'Registration inventory unavailable.'
    Record '04-owner-appx-comparison' 'PENDING_MANUAL_VALIDATION' 'Registration inventory unavailable.'
}
$null = Probe '05-category-plan' @('apps','search','--app-category',$category,'--local','--dry-run') 0 {param($d)
    $d.data.operation.search.criteria -eq "CategoryIDs contains '$category'" -and !$d.data.operation.search.online -and
    $d.data.operation.search.service -eq $service -and $d.data.operation.scope -eq $scope -and !$d.data.operation.transfersPayloads
}
$null = Probe '06-unmapped-product' @('apps','search','--product-id','UNMAPPED-TEST') 4 {param($d) $d.code -eq 'product_mapping_unknown'}
$local = Probe '07-dcat-local' @('apps','search','--local','--product-id',$productId) 0 {param($d) Check-Scan $d $false}
function Inspect-Graph([string]$Name,$scan) {
    if ($null -eq $scan) { Record $Name 'PENDING_MANUAL_VALIDATION' 'No successful search in this mode.'; return }
    return Probe $Name @('apps','graph','--cached') 0 {param($d)
        $g = $d.data
        $keys = [Collections.Generic.HashSet[string]]::new()
        foreach ($n in $g.nodes) {
            if (!$keys.Add($n.id) -or $n.id -ne "$service/$($n.revision.updateId)/$($n.revision.revision)/$scope/$($identity.User.Value)" -or !$n.roleEvidence) { return $false }
        }
        foreach ($e in $g.edges) { if (!$keys.Contains($e.parent) -or !$keys.Contains($e.child) -or !$e.evidence) { return $false } }
        foreach ($id in $g.roots) { if (!$keys.Contains($id)) { return $false } }
        return ($d.applications.fromSnapshot -and $g.observedAt -eq $scan.applications.catalogObservedAt -and
            $g.nodes.Count -eq $scan.data.Count -and $g.plan.online -eq $scan.applications.search.online -and $g.sid -eq $identity.User.Value)
    }
}
$localGraph = Inspect-Graph '08-local-graph' $local
$onlineGraph = $null
if ($Online) {
    $fresh = Probe '09-dcat-online' @('apps','search','--pfn',$pfn) 0 {param($d) Check-Scan $d $true}
    $onlineGraph = Inspect-Graph '10-online-graph' $fresh
} else {
    Record '09-dcat-online' 'PENDING_MANUAL_VALIDATION' 'Supply -Online for the online DCAT query.'
    Record '10-online-graph' 'PENDING_MANUAL_VALIDATION' 'Online search omitted.'
}
# Inspect both observations. An empty catalog does not validate any R1 identity.
$available = @(@($localGraph,$onlineGraph) | Where-Object { $null -ne $_ })
$install = '2d428cd9-07b5-427c-9d5b-1afc7f932fa5'
$bundle = '8a3c3a46-6e3f-43a3-b383-9e1aee056faf'
$content = 'cff62ecb-d462-49e8-b855-731da2cd6b0b'
function Exact($g,[string]$id) { $g.nodes | Where-Object { $_.revision.updateId -eq $id -and $_.revision.revision -eq 1 } | Select-Object -First 1 }
$r1Graph = $available | Where-Object { $null -ne (Exact $_.data $install) } | Select-Object -First 1
if ($r1Graph) {
    $g = $r1Graph.data
    $i = Exact $g $install; $b = Exact $g $bundle; $c = Exact $g $content
    $ok = $i.role -eq 'Install' -and $b.role -eq 'Bundle' -and $c.role -eq 'Content' -and $c.family -eq $pfn -and
        $c.productId -eq $productId -and $c.availableVersion -eq '39.119.20001.0' -and
        @($g.edges | Where-Object { $_.parent -eq $i.id -and $_.child -eq $b.id }).Count -eq 1 -and
        @($g.edges | Where-Object { $_.parent -eq $b.id -and $_.child -eq $c.id }).Count -eq 1
    Record '11-r1-topology' $(if ($ok) {'PASS'} else {'FAIL'}) "Observed historical revision 1, online=$($g.plan.online)."
    $deps = @($g.edges | Where-Object { $_.parent -eq $b.id -and $_.relation -eq 'Dependency' } | ForEach-Object { $_.child })
    $labels = @($g.nodes | Where-Object { $deps -contains $_.id -and $_.packageKind -eq 'Framework' } | ForEach-Object { $_.metadata.title })
    $missing = @('Microsoft.NET.Native.Framework.2.2','Microsoft.NET.Native.Runtime.2.2','Microsoft.VCLibs.140.00' | Where-Object {
        $name = $_; !@($labels | Where-Object { $_ -like "*$name*" }).Count })
    Record '12-r1-frameworks' $(if ($missing.Count) {'FAIL'} else {'PASS'}) "Missing observed framework names: $($missing -join ', ')"
    if ($c -and $c.metadata.contents.Count -gt 0) {
        $payload = @($c.metadata.contents | Where-Object { $_.resource -eq 'b2b26bce-e375-489a-81dd-76bfd58c0357' -and $_.kind -eq 'AppxBundle' })
        $map = @($c.metadata.contents | Where-Object { $_.resource -eq '98a10cef-19fe-4791-b9d0-55a7b3937903' -and $_.kind -eq 'WUBlockMap' })
        Record '13-r1-resource-metadata' $(if ($payload.Count -and $map.Count) {'PASS'} else {'FAIL'}) "Metadata entries: archive $($payload.Count), block map $($map.Count)."
    } else { Record '13-r1-resource-metadata' 'PENDING_MANUAL_VALIDATION' 'WUA did not expose content metadata.' }
} else {
    foreach ($case in '11-r1-topology','12-r1-frameworks','13-r1-resource-metadata') {
        Record $case 'PENDING_MANUAL_VALIDATION' 'Historical R1 install revision absent from observations.'
    }
}
$latest = if ($Online) { $onlineGraph } else { $localGraph }
if ($latest -and $latest.data.roots.Count -gt 0) {
    $rootId = $latest.data.roots[0]
    $root = $latest.data.nodes | Where-Object id -eq $rootId | Select-Object -First 1
    $null = Probe '14-offer-details' @('apps','show',$rootId,'--cached') 0 {param($d)
        $d.data.details.id -eq $rootId -and $d.applications.fromSnapshot -and $d.data.relations -is [array]
    }
    $words = @('apps','search','--update-id',$root.revision.updateId.ToString(),'--revision',$root.revision.revision.ToString())
    if (!$latest.data.plan.online) { $words += '--local' }
    $null = Probe '15-exact-revision' $words 0 {param($d)
        $d.applications.search.criteria -eq "UpdateID='$($root.revision.updateId)' and RevisionNumber=$($root.revision.revision)" -and
        @($d.data | Where-Object id -eq $rootId).Count -eq 1
    }
} else {
    Record '14-offer-details' 'PENDING_MANUAL_VALIDATION' 'The last saved graph has no roots.'
    Record '15-exact-revision' 'PENDING_MANUAL_VALIDATION' 'No observed root to look up.'
}
@('registered-package-details','local-dcat-filter','bundle-graph','catalog-node-details') | ForEach-Object {
    [pscustomobject]@{case=$_;result='PENDING_MANUAL_VALIDATION';observation=''}
} | Export-Csv (Join-Path $out 'tui.csv') -NoTypeInformation -Encoding utf8NoBOM
if ($WithTui) {
    $previous = $env:WUMGR_WORKSPACE
    try {
        $env:WUMGR_WORKSPACE = $work
        Write-Host 'Applications: follow MANUAL.md. Press F10 to exit, then complete tui.csv.'
        & $product
        $report['tuiProcessExit'] = $LASTEXITCODE
    } finally { $env:WUMGR_WORKSPACE = $previous }
}
Save-Json $report (Join-Path $out 'manual.json')
Write-Host "Results: $out"
if (@($steps | Where-Object result -eq 'FAIL').Count -gt 0) { exit 1 }
