[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-03')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dest = [IO.Path]::GetFullPath($OutputDirectory)
$null = New-Item -ItemType Directory -Force $dest
$logs = (New-Item -ItemType Directory -Force (Join-Path $dest 'evidence')).FullName
$package = (New-Item -ItemType Directory -Force (Join-Path $dest 'manual-kit')).FullName
if (Test-Path (Join-Path $package 'app')) { throw "Use a fresh output directory: $dest" }
$savedCache = $env:NUGET_PACKAGES
Push-Location $root
try {
    # Use a fresh cache even on a runner with preinstalled workloads.
    $cache = Join-Path $dest 'nuget'
    if ((Test-Path $cache) -and (Get-ChildItem $cache -Force | Select-Object -First 1)) {
        throw 'The build requires an empty NuGet package directory.'
    }
    $env:NUGET_PACKAGES = $cache
    function Invoke-DotNet([string]$Log, [string[]]$Arguments) {
        & dotnet @Arguments *> (Join-Path $logs $Log)
        if ($LASTEXITCODE -ne 0) {
            Get-Content (Join-Path $logs $Log) -Tail 40 | Write-Host
            throw "dotnet $($Arguments[0]) failed ($LASTEXITCODE), see $Log."
        }
    }

    $wrappers = (Get-Content interop/provenance.json -Raw | ConvertFrom-Json).libraries
    foreach ($lib in $wrappers.PSObject.Properties.Value) {
        $actual = (Get-FileHash (Join-Path 'interop' $lib.wrapper.file)).Hash
        if ($actual -ne $lib.wrapper.sha256) { throw "Wrapper digest mismatch: $($lib.wrapper.file)" }
    }

    Invoke-DotNet 'sdk.txt' @('--info')
    Invoke-DotNet 'restore.txt' @('restore', 'wumgr.sln', '--locked-mode', '-r', 'win-x64', '-v:normal')
    $projects = @('wumgr', 'WuMgr.Tests')
    $pack = '10.0.28000.87'
    $dependencies = foreach ($name in $projects) {
        $assets = Get-Content "$name/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
        $target = @($assets.targets.Keys | Where-Object { $_.EndsWith('/win-x64') })
        if ($target.Count -ne 1) { throw "Unexpected RID target in $name." }
        $resolved = $assets.targets[$target[0]]
        $framework = @($assets.project.frameworks.Values)[0]
        $download = @($framework.downloadDependencies | Where-Object name -eq 'Microsoft.Windows.SDK.NET.Ref')
        # Windows runners can resolve an installed pack directly. Capture the actual reference below.
        $references = & dotnet msbuild "$name/$name.csproj" -nologo -v:q -t:ResolveReferences -getItem:ReferencePath
        if ($LASTEXITCODE) { throw "ResolveReferences failed for $name." }
        $referenced = ($references -join [Environment]::NewLine | ConvertFrom-Json).Items.ReferencePath
        $metadata = @($referenced | Where-Object { $_.FileName -eq 'Microsoft.Windows.SDK.NET' })
        $packPattern = '(?i)[\\/]microsoft\.windows\.sdk\.net\.ref[\\/]' + [regex]::Escape($pack) + '[\\/]'
        if (!$metadata -or $metadata[0].FullPath -notmatch $packPattern) { throw "Wrong SDK reference in $name." }
        $propsText = & dotnet msbuild "$name/$name.csproj" -nologo -getProperty:TargetFramework,TargetPlatformVersion,SupportedOSPlatformVersion,WindowsSdkPackageVersion,UseWindowsSDKPreview,LangVersion,PlatformTarget,RuntimeIdentifier,EnableNETAnalyzers,AnalysisLevel
        if ($LASTEXITCODE) { throw "Property evaluation failed for $name." }
        $props = ($propsText -join [Environment]::NewLine | ConvertFrom-Json).Properties
        if ($props.TargetFramework -ne 'net11.0-windows10.0.28000.0' -or $props.SupportedOSPlatformVersion -ne '10.0.26100.0' -or $props.RuntimeIdentifier -ne 'win-x64' -or $props.LangVersion -ne '15.0') {
            throw "Unexpected target in $name."
        }
        [ordered]@{
            project = $name; properties = $props; reference = $metadata[0].FullPath
            referenceSha256 = (Get-FileHash $metadata[0].FullPath).Hash
            requestedPack = @($download | ForEach-Object version)
            packages = @($resolved.Keys)
            native = @(foreach ($entry in $resolved.Values) { if ($entry.native) { $entry.native.Keys } })
        }
    }
    $dependencies | ConvertTo-Json -Depth 7 | Set-Content (Join-Path $logs 'dependencies.json')
    foreach ($config in 'Debug','Release') {
        Invoke-DotNet "build-$config.txt" @('build', 'wumgr.sln', '-c', $config, '--no-restore', '-p:Platform=x64', "-bl:$logs/$config.binlog")
    }

    # Add one unguarded annotated call to the real diagnostic project for this compilation only.
    $control = Join-Path $root 'WuMgr.Tests/Stage03.CA1416.control.cs'
    $null = New-Item -ItemType File -Path $control -ErrorAction Stop
    try {
        @'
using System.Runtime.Versioning;
internal static class Stage03AnalyzerControl
{
    [SupportedOSPlatform("windows10.0.28000")]
    private static void Requires28000() { }
    internal static void Unguarded() => Requires28000();
}
'@ | Set-Content $control
        $check = Join-Path $logs 'ca1416.txt'
        & dotnet build WuMgr.Tests/WuMgr.Tests.csproj --no-restore -c Release -p:Platform=x64 *> $check
        if ($LASTEXITCODE -eq 0 -or !(Select-String -Path $check -Pattern 'Stage03\.CA1416\.control\.cs.*error CA1416')) {
            throw 'The deliberately unguarded call did not fail with CA1416.'
        }
    } finally { Remove-Item -LiteralPath $control }
    Invoke-DotNet 'after-control.txt' @('build', 'WuMgr.Tests/WuMgr.Tests.csproj', '-c', 'Release', '--no-restore', '-p:Platform=x64')
    Invoke-DotNet 'restore-publish.txt' @('restore', 'wumgr.sln', '--locked-mode', '-r', 'win-x64', '-p:SelfContained=true')
    foreach ($pair in @(@('wumgr','app'),@('WuMgr.Tests','diagnostics'))) {
        $name, $folder = $pair
        Invoke-DotNet "publish-$name.txt" @('publish', "$name/$name.csproj", '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '--no-restore', '-p:Platform=x64', '-o', (Join-Path $package $folder))
    }
    Copy-Item build/stage-03/Invoke-ManualValidation.ps1,build/stage-03/MANUAL.md $package
    $files = @('app/wumgr.exe','app/wumgr.dll','diagnostics/WuMgr.Tests.exe','diagnostics/WuMgr.Tests.dll')
    $source = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'Cannot identify source commit.' }
    $manifest = [ordered]@{ source = $source; sdk = (& dotnet --version).Trim(); runtimeValidation = 'PENDING_MANUAL_VALIDATION'; files = [ordered]@{} }
    foreach ($file in $files) { $manifest.files[$file] = (Get-FileHash (Join-Path $package $file)).Hash }
    $manifest | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $package 'build.json')
    Copy-Item (Join-Path $package 'build.json') $logs
    $zip = Join-Path $dest 'WuMgr-Stage03-win-x64.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($package, $zip)
    "$((Get-FileHash $zip).Hash.ToLowerInvariant())  WuMgr-Stage03-win-x64.zip" | Set-Content (Join-Path $dest 'SHA256SUMS.txt') -Encoding ascii
} finally {
    $env:NUGET_PACKAGES = $savedCache
    Pop-Location
}
