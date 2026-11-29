[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-04')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $dest = [IO.Path]::GetFullPath($OutputDirectory)
    $logs = (New-Item -Force -ItemType Directory (Join-Path $dest 'evidence')).FullName
    $kit = (New-Item -Force -ItemType Directory (Join-Path $dest 'kit')).FullName
    if (Get-ChildItem -LiteralPath $kit -Force) { throw "The output kit directory must be empty: $kit" }
    function Invoke-DotNet([string]$Log, [string[]]$Arguments) {
        $path = Join-Path $logs $Log
        & dotnet @Arguments *> $path
        if ($LASTEXITCODE -ne 0) {
            Get-Content -LiteralPath $path -Tail 40 | Write-Host
            throw "dotnet failed with exit $LASTEXITCODE ($Log)"
        }
    }
    Invoke-DotNet 'restore.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64')
    Invoke-DotNet 'build-release.txt' @('build','wumgr.sln','-c','Release','--no-restore','-p:Platform=x64')
    $units = 'WuMgr.UnitTests/bin/x64/Release/net11.0-windows10.0.28000.0/win-x64/WuMgr.UnitTests.dll'
    Invoke-DotNet 'unit-tests.txt' @($units)
    Get-Content (Join-Path $logs 'unit-tests.txt') | Write-Host
    Invoke-DotNet 'restore-publish.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64','-p:SelfContained=true')
    foreach ($pair in @(@('wumgr','app'), @('WuMgr.Tests','diagnostics'))) {
        $project, $folder = $pair
        Invoke-DotNet "publish-$project.txt" @('publish', "$project/$project.csproj", '--no-restore', '-c','Release',
            '-r','win-x64','--self-contained','true','-p:Platform=x64','-o',(Join-Path $kit $folder))
    }
    Copy-Item build/stage-04/MANUAL.md,build/stage-04/Invoke-ManualValidation.ps1 $kit
    $source = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'Cannot identify the source commit.' }
    $manifest = [ordered]@{ stage = 4; source = $source; sdk = (& dotnet --version).Trim()
        rid = 'win-x64'; runtimeValidation = 'PENDING_MANUAL_VALIDATION'; files = [ordered]@{} }
    foreach ($file in 'app/wumgr.exe','app/wumgr.dll','app/WuMgr.Core.dll','diagnostics/WuMgr.Tests.exe',
        'diagnostics/WuMgr.Tests.dll','diagnostics/WuMgr.Core.dll','Invoke-ManualValidation.ps1','MANUAL.md') {
        $manifest.files[$file] = (Get-FileHash -Algorithm SHA256 (Join-Path $kit $file)).Hash
    }
    if ($manifest.files['app/WuMgr.Core.dll'] -ne $manifest.files['diagnostics/WuMgr.Core.dll']) {
        throw 'The product and diagnostics contain different backend binaries.'
    }
    $manifest | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $kit 'build.json') -Encoding utf8
    Copy-Item (Join-Path $kit 'build.json') $logs
    $zip = Join-Path $dest 'WuMgr-Stage04-win-x64.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($kit, $zip)
    "$((Get-FileHash -Algorithm SHA256 $zip).Hash.ToLowerInvariant())  WuMgr-Stage04-win-x64.zip" |
        Set-Content (Join-Path $dest 'SHA256SUMS.txt') -Encoding ascii
} finally { Pop-Location }
