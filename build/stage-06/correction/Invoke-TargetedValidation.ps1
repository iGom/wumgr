#requires -Version 7.2
[CmdletBinding()]
param([string]$PreviousWorkspace, [switch]$Online, [ValidateRange(5,3600)][int]$TimeoutSeconds = 600)
$ErrorActionPreference = 'Stop'
$kit = $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $kit 'build.json') -Raw | ConvertFrom-Json -AsHashtable
if ($manifest.validationProfile -ne 'stage06-projection-correction' -or $manifest.rid -ne 'win-x64') { throw 'Expected the Stage 06 correction kit.' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$out = (New-Item -ItemType Directory (Join-Path $kit "results-fix-$stamp")).FullName
$work = (New-Item -ItemType Directory (Join-Path $kit "workspace-fix-$stamp")).FullName
$who = [Security.Principal.WindowsIdentity]::GetCurrent()
$sid = $who.User.Value
$os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$results = [Collections.Generic.List[object]]::new()
$report = [ordered]@{ stage=6; validationProfile=$manifest.validationProfile; source=$manifest.source; utc=[DateTimeOffset]::UtcNow
    edition=$os.EditionID; build="$($os.CurrentBuild).$($os.UBR)"; osArchitecture=[Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    systemVolume=$env:SystemDrive; fileSystem=(Get-Volume -DriveLetter ($env:SystemDrive.TrimEnd(':'))).FileSystem
    callerSid=$sid; elevated=([Security.Principal.WindowsPrincipal]::new($who)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    kitHashes=[ordered]@{}; inputHashes=[ordered]@{}; results=$results }
function Assert-That([bool]$Condition,[string]$Reason) { if (!$Condition) { throw $Reason } }
foreach ($file in $manifest.files.Keys) {
    $hash = (Get-FileHash -LiteralPath (Join-Path $kit $file) -Algorithm SHA256).Hash
    Assert-That ($hash -eq $manifest.files[$file]) "Manifest mismatch for $file"
    $report.kitHashes[$file] = $hash
}
function Record([string]$Name,[string]$Status,[string]$Detail) {
    $results.Add([ordered]@{name=$Name;result=$Status;detail=$Detail})
    $report | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath (Join-Path $out 'manual.json') -Encoding utf8NoBOM
    Write-Host "$Status $Name - $Detail"
}
$service = '855e8a7c-ecb4-4ca3-b045-1dfa50104289'
$category = 'f2ea4abe-4e1e-48ff-9022-a8a758303181'
$pfn = 'Microsoft.GamingServices_8wekyb3d8bbwe'
$gs = '9MWPM2CQNLHN'
$exact = '0ff1150e-2bfc-44b8-b792-0140d0f503c8'
$relative = Join-Path 'Applications' $sid
$folder = Join-Path $work $relative
if ($PreviousWorkspace) {
    $prior = Join-Path (Resolve-Path -LiteralPath $PreviousWorkspace).Path $relative
    [void](New-Item -ItemType Directory -Force $folder)
    foreach ($file in 'packages.v1.json','dcat.v1.json') {
        $original = Join-Path $prior $file
        $snapshot = Get-Content -LiteralPath $original -Raw | ConvertFrom-Json -AsHashtable -Depth 64
        Assert-That ($snapshot.version -eq 1 -and $snapshot.sid -eq $sid -and $snapshot.value.sid -eq $sid) "Snapshot scope mismatch: $file"
        Copy-Item -LiteralPath $original -Destination (Join-Path $folder $file)
        $report.inputHashes[$file] = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
    }
}
function Invoke-Wu([string]$Name,[string[]]$Words) {
    $psi = [Diagnostics.ProcessStartInfo]::new((Join-Path $kit 'app/wumgr.exe'))
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $psi.RedirectStandardOutput = $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $psi.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
    $psi.Environment['WUMGR_WORKSPACE'] = $work
    foreach ($word in ($Words + @('--json','--non-interactive','--verbose'))) { [void]$psi.ArgumentList.Add($word) }
    $proc = [Diagnostics.Process]::new(); $proc.StartInfo = $psi
    try {
        [void]$proc.Start(); $proc.StandardInput.Close()
        $stdout = $proc.StandardOutput.ReadToEndAsync(); $stderr = $proc.StandardError.ReadToEndAsync()
        $timedOut = !$proc.WaitForExit(1000*$TimeoutSeconds)
        if ($timedOut) { $proc.Kill($true); $proc.WaitForExit() }
        $text = $stdout.GetAwaiter().GetResult()
        [IO.File]::WriteAllText((Join-Path $out "$Name.stdout.json"),$text)
        [IO.File]::WriteAllText((Join-Path $out "$Name.stderr.txt"),$stderr.GetAwaiter().GetResult())
        Assert-That (!$timedOut) "$Name timed out"
        $reply = ConvertFrom-Json -InputObject $text -AsHashtable -Depth 64
        Assert-That ($proc.ExitCode -eq 0 -and $reply.exitCode -eq 0 -and $reply.schemaVersion -eq 1) "$Name exited $($proc.ExitCode): $($reply.message)"
        Assert-That ($reply.applications.sid -eq $sid -and $reply.applications.scope -eq 'CurrentUserOnly') "$Name wrong account/scope"
        return $reply
    } finally { $proc.Dispose() }
}
function FullId($revision) { "$service/$($revision.updateId)/$($revision.revision)/CurrentUserOnly/$sid" }
function Same-Set([object[]]$Actual,[object[]]$Expected,[string]$Reason) {
    $set = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($item in $Actual) { Assert-That ($set.Add([string]$item)) "$Reason (duplicate)" }
    Assert-That ($set.Count -eq $Expected.Count) "$Reason (counts $($set.Count)/$($Expected.Count))"
    foreach ($item in $Expected) { Assert-That ($set.Contains([string]$item)) "$Reason (missing: $item)" }
}
function Native-Snapshot { (Get-Content -LiteralPath (Join-Path $folder 'dcat.v1.json') -Raw | ConvertFrom-Json -AsHashtable -Depth 64).value }
function Check-Raw($raw,$native) {
    Assert-That ($raw.rawCounts.nodes -eq $native.nodes.Count -and $raw.rawCounts.edges -eq $native.edges.Count -and $raw.rawCounts.roots -eq $native.roots.Count) 'Incorrect unfiltered counts'
    Same-Set @($raw.roots) @($native.roots | ForEach-Object { FullId $_ }) 'Raw roots'
    Same-Set @($raw.edges | ForEach-Object { "$($_.parent)>$($_.child)" }) @($native.edges | ForEach-Object { "$(FullId $_.parent)>$(FullId $_.child)" }) 'Raw edges'
    $ids = @{}
    foreach ($n in $native.nodes) { $ids[(FullId $n.id)] = $n }
    Same-Set @($raw.nodes | ForEach-Object { $_.id }) @($ids.Keys) 'Raw nodes'
    foreach ($n in $raw.nodes) {
        $original = $ids[$n.id]
        Assert-That ((FullId $n.revision) -eq $n.id -and ($original.metadata | ConvertTo-Json -Depth 32 -Compress) -ceq
            ($n.metadata | ConvertTo-Json -Depth 32 -Compress)) "Changed WUA metadata for $($n.id)"
    }
}
function Check-Closure($graph,$raw,[string[]]$direct) {
    Same-Set @($graph.directMatches) $direct 'Direct graph matches'
    $wanted = [Collections.Generic.HashSet[string]]::new()
    $todo = [Collections.Generic.Stack[string]]::new()
    foreach ($id in $direct) { $todo.Push($id) }
    while ($todo.Count) {
        $id = $todo.Pop()
        if ($wanted.Add($id)) {
            foreach ($edge in $raw.edges) { if ($edge.parent -eq $id) { $todo.Push($edge.child) } }
        }
    }
    Same-Set @($graph.nodes | ForEach-Object { $_.id }) @($wanted) 'Selected graph descendants'
    $expectedEdges = @($raw.edges | Where-Object { $wanted.Contains($_.parent) -and $wanted.Contains($_.child) } | ForEach-Object { "$($_.parent)>$($_.child)" })
    Same-Set @($graph.edges | ForEach-Object { "$($_.parent)>$($_.child)" }) $expectedEdges 'Selected graph edges'
}
try {
    if (!$PreviousWorkspace) { $null = Invoke-Wu 'local-acquire' @('apps','search','--local','--product-id',$gs) }
    $g = (Invoke-Wu 'local-graph' @('apps','graph','--cached','--product-id',$gs)).data
    $bundle = $g.nodes | Where-Object { $_.revision.updateId -eq '8a3c3a46-6e3f-43a3-b383-9e1aee056faf' -and $_.revision.revision -eq 1 } | Select-Object -First 1
    $localNative = Native-Snapshot
    $nativeBundle = $localNative.nodes | Where-Object { $_.id.updateId -eq '8a3c3a46-6e3f-43a3-b383-9e1aee056faf' -and $_.id.revision -eq 1 } | Select-Object -First 1
    if (!$nativeBundle) {
        Assert-That ($null -eq $bundle) 'R1 bundle appears only in projected data'
        Record 'R1-registered-frameworks' 'PENDING_MANUAL_VALIDATION' 'Historical bundle unavailable in the native observation.'
    } else {
        Assert-That ($null -ne $bundle) 'Historical R1 bundle was present in WUA and lost from the projected graph'
        $inv = (Get-Content -LiteralPath (Join-Path $folder 'packages.v1.json') -Raw | ConvertFrom-Json -AsHashtable -Depth 64).value
        $mains = @($inv.packages | Where-Object { $_.kind -eq 'Main' -and $_.identity.family -eq $pfn -and $_.identity.architecture -eq 'x64' })
        Assert-That ($mains.Count -gt 0) 'Missing registered x64 Main package for corroboration'
        $edges = @($g.edges | Where-Object { $_.parent -eq $bundle.id -and $_.relation -eq 'Dependency' })
        $names = [Collections.Generic.List[string]]::new()
        foreach ($edge in $edges) {
            $node = $g.nodes | Where-Object { $_.id -eq $edge.child } | Select-Object -First 1
            Assert-That ($node.packageKind -eq 'Framework' -and $node.metadata.title -ceq "$($node.productId)-$($node.packageName)") 'Framework identity/title'
            $names.Add($node.packageName)
            $matched = $false
            foreach ($binding in $edge.registeredDependencies) {
                foreach ($main in $mains) {
                    if ($binding.parentFullName -ne $main.identity.fullName) { continue }
                    foreach ($dep in $main.dependencies) {
                        if ($binding.identity.fullName -ceq $dep.fullName -and $node.family -ceq $dep.family -and
                            $binding.identity.version -ceq $dep.version -and $binding.identity.architecture -ceq $dep.architecture -and
                            $binding.identity.family -ceq $dep.family -and $binding.identity.name -ceq $dep.name) { $matched = $true }
                    }
                }
            }
            Assert-That $matched "No matching PackageManager declaration for $($node.packageName)"
            Assert-That ($null -eq $node.packageIdentity -and $null -eq $node.availableVersion) 'Local identity was copied to a catalog offer lacking a full package name'
        }
        Same-Set $names.ToArray() @('Microsoft.NET.Native.Framework.2.2','Microsoft.NET.Native.Runtime.2.2','Microsoft.VCLibs.140.00') 'R1 framework names'
        Record 'R1-registered-frameworks' 'PASS' 'Three dependency edges matched the registered Main x64 package by full identity, version and architecture.'
    }
} catch { Record 'R1-registered-frameworks' 'FAIL' $_.Exception.Message }

if ($Online) {
    try {
        $found = Invoke-Wu 'pfn-search' @('apps','search','--pfn',$pfn)
        $focused = (Invoke-Wu 'pfn-graph' @('apps','graph','--cached')).data
        $raw = (Invoke-Wu 'pfn-raw' @('apps','graph','--cached','--raw')).data
        $otherView = (Invoke-Wu 'product-same-snapshot' @('apps','graph','--cached','--product-id',$gs)).data
        $native = Native-Snapshot
        Assert-That ($native.plan.online -and $native.plan.service -eq $service -and $native.plan.criteria -eq "CategoryIDs contains '$category'" -and $native.plan.selector.pfn -eq $pfn) 'Wrong native PFN query'
        Check-Raw $raw $native
        $direct = @($native.nodes | Where-Object { $_.metadata.title -ceq "$gs-Microsoft.GamingServices" } | ForEach-Object { FullId $_.id })
        Same-Set @($found.data | ForEach-Object { $_.id }) $direct 'PFN search leaked or omitted rows'
        Assert-That (@($found.data | Where-Object { $_.family -ne $pfn -or $_.productId -ne $gs }).Count -eq 0) 'Unexpected direct family or product'
        Check-Closure $focused $raw $direct
        Check-Closure $otherView $raw $direct
        if (!$direct.Count) { Record 'PFN-product-focus' 'PENDING_MANUAL_VALIDATION' 'No Gaming Services label in the current native catalog. No unrelated results returned.' }
        else {
            $expectedRoots = @($native.roots | ForEach-Object { FullId $_ } | Where-Object { $direct -contains $_ })
            Same-Set @($focused.roots) $expectedRoots 'Unrelated PFN roots'
            Same-Set @($otherView.roots) $expectedRoots 'Unrelated product roots'
            Record 'PFN-product-focus' 'PASS' "$($direct.Count) direct, $($focused.nodes.Count) focus, $($raw.nodes.Count) native nodes; metadata and edges preserved."
        }
    } catch { Record 'PFN-product-focus' 'FAIL' $_.Exception.Message }

    try {
        $found = Invoke-Wu 'exact-search' @('apps','search','--update-id',$exact,'--revision','1')
        $focused = (Invoke-Wu 'exact-graph' @('apps','graph','--cached')).data
        $raw = (Invoke-Wu 'exact-raw' @('apps','graph','--cached','--raw')).data
        $native = Native-Snapshot
        Assert-That ($native.plan.online -and $native.plan.service -eq $service -and $native.plan.criteria -eq "UpdateID='$exact' and RevisionNumber=1") 'Wrong native exact query'
        Check-Raw $raw $native
        $direct = @($native.nodes | Where-Object { $_.id.updateId -eq $exact -and $_.id.revision -eq 1 } | ForEach-Object { FullId $_.id })
        Same-Set @($found.data | ForEach-Object { $_.id }) $direct 'Exact search leaked or omitted rows'
        Same-Set @($focused.roots) $direct 'Wrong exact graph roots'
        Check-Closure $focused $raw $direct
        if ($direct.Count -ne 1) { Record 'exact-revision-isolation' 'PENDING_MANUAL_VALIDATION' 'Historical exact revision absent. Exclusion was checked; no positive match observed.' }
        else {
            $n = $raw.nodes | Where-Object { $_.id -eq $direct[0] } | Select-Object -First 1
            $p = (Invoke-Wu 'generic-product' @('apps','graph','--cached','--product-id','9NBLGGH4SVJT')).data
            $ids = @($native.nodes | Where-Object { $_.metadata.title -ceq '9NBLGGH4SVJT-Microsoft.VCLibs.110.00.UWPDesktop' } | ForEach-Object { FullId $_.id })
            Check-Closure $p $raw $ids
            Assert-That ($ids.Count -gt 0 -and $n.role -ceq 'Install' -and $n.productId -ceq '9NBLGGH4SVJT' -and $n.packageKind -ceq 'Framework') 'Non-Gaming Services product classification'
            Assert-That (@($p.nodes | Where-Object { $_.role -eq 'Bundle' }).Count -gt 0 -and
                @($p.nodes | Where-Object { $_.role -eq 'Content' }).Count -gt 0) 'Missing corroborated bundle or content role'
            Record 'exact-revision-isolation' 'PASS' "1 exact match, $($focused.nodes.Count) focused nodes, $($raw.nodes.Count) native; non-R1 product/roles checked."
        }
    } catch { Record 'exact-revision-isolation' 'FAIL' $_.Exception.Message }
} else {
    foreach ($case in 'PFN-product-focus','exact-revision-isolation') { Record $case 'PENDING_MANUAL_VALIDATION' 'Supply -Online for the targeted catalog checks.' }
}
Write-Host "Results: $out"
if (@($results | Where-Object result -eq 'FAIL').Count) { exit 1 }
