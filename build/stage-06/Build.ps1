[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-06')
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
    $tokens = $null
    $syntax = $null
    [void][Management.Automation.Language.Parser]::ParseFile(
        (Join-Path $PSScriptRoot 'correction/Invoke-TargetedValidation.ps1'), [ref]$tokens, [ref]$syntax)
    if ($syntax.Count) { throw ($syntax.Message -join [Environment]::NewLine) }
    Invoke-DotNet 'restore.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64')
    Invoke-DotNet 'build-release.txt' @('build','wumgr.sln','-c','Release','--no-restore','-p:Platform=x64')
    $units = 'WuMgr.UnitTests/bin/x64/Release/net11.0-windows10.0.28000.0/win-x64/WuMgr.UnitTests.dll'
    Invoke-DotNet 'unit-tests.txt' @($units)
    Get-Content (Join-Path $logs 'unit-tests.txt') | Write-Host
    Invoke-DotNet 'restore-publish.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64','-p:SelfContained=true')
    $app = Join-Path $kit 'app'
    Invoke-DotNet 'publish-cli.txt' @('publish','WuMgr.Cli/WuMgr.Cli.csproj','--no-restore','-c','Release',
        '-r','win-x64','--self-contained','true','-p:Platform=x64','-o',$app)
    Copy-Item build/stage-06/correction/MANUAL.md,build/stage-06/CLI.md,build/stage-06/correction/Invoke-TargetedValidation.ps1 $kit
    Copy-Item LICENSE $kit
    $source = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'Cannot identify the source commit.' }
    $manifest = [ordered]@{ stage = 6; validationProfile = 'stage06-projection-correction'; source = $source; sdk = (& dotnet --version).Trim()
        rid = 'win-x64'; runtimeValidation = 'PENDING_MANUAL_VALIDATION'; files = [ordered]@{} }
    foreach ($file in 'app/wumgr.exe','app/wumgr.dll','app/WuMgr.Core.dll','app/WuMgr.Tui.dll','app/Terminal.Gui.dll',
        'app/Spectre.Console.dll','app/Microsoft.Windows.SDK.NET.dll','app/WinRT.Runtime.dll','app/wumgr.deps.json','app/wumgr.runtimeconfig.json','Invoke-TargetedValidation.ps1','MANUAL.md','CLI.md','LICENSE') {
        $manifest.files[$file] = (Get-FileHash -Algorithm SHA256 (Join-Path $kit $file)).Hash
    }
    $deps = Get-Content (Join-Path $app 'wumgr.deps.json') -Raw
    if ($deps -match 'Microsoft.WindowsDesktop.App|System.Windows.Forms|WuMgr.Tests') { throw 'Unexpected desktop or diagnostics dependency.' }
    foreach ($file in 'Interop.WUApiLib.dll','Interop.TaskScheduler.dll','System.Windows.Forms.dll','WuMgr.Tests.exe') {
        if (Test-Path (Join-Path $app $file)) { throw "Unexpected payload: $file" }
    }
    $manifest | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $kit 'build.json') -Encoding utf8
    Copy-Item (Join-Path $kit 'build.json') $logs
    $zip = Join-Path $dest 'WuMgr-Stage06-correction-win-x64.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($kit, $zip)
    "$((Get-FileHash -Algorithm SHA256 $zip).Hash.ToLowerInvariant())  WuMgr-Stage06-correction-win-x64.zip" |
        Set-Content (Join-Path $dest 'SHA256SUMS.txt') -Encoding ascii
} finally { Pop-Location }
