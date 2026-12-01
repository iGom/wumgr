[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-07', [ValidateSet(7,8,9)][int]$Stage = 7)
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
    $stageFolder = Join-Path $root ('build/stage-{0:d2}' -f $Stage)
    $ownerScripts = if ($Stage -eq 9) { @('Invoke-PolicyValidation.ps1') } elseif ($Stage -eq 8) { @('Invoke-Validation.ps1','Read-PackageReference.ps1') } else { @('Invoke-ContextValidation.ps1') }
    foreach ($name in $ownerScripts) {
        $tokens = $null
        $syntax = $null
        [void][Management.Automation.Language.Parser]::ParseFile((Join-Path $stageFolder $name), [ref]$tokens, [ref]$syntax)
        if ($syntax.Count) { throw ($syntax.Message -join [Environment]::NewLine) }
    }
    Invoke-DotNet 'restore.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64')
    Invoke-DotNet 'build-release.txt' @('build','wumgr.sln','-c','Release','--no-restore','-p:Platform=x64')
    Get-Content (Join-Path $logs 'build-release.txt') -Tail 5 | Write-Host
    $units = 'WuMgr.UnitTests/bin/x64/Release/net11.0-windows10.0.28000.0/win-x64/WuMgr.UnitTests.dll'
    Invoke-DotNet 'unit-tests.txt' @($units)
    Get-Content (Join-Path $logs 'unit-tests.txt') | Write-Host
    Invoke-DotNet 'restore-publish.txt' @('restore','wumgr.sln','--locked-mode','-r','win-x64','-p:SelfContained=true')
    $app = Join-Path $kit 'app'
    Invoke-DotNet 'publish-cli.txt' @('publish','WuMgr.Cli/WuMgr.Cli.csproj','--no-restore','-c','Release',
        '-r','win-x64','--self-contained','true','-p:Platform=x64','-o',$app)
    foreach ($name in (@($ownerScripts) + @('MANUAL.md'))) { Copy-Item -LiteralPath (Join-Path $stageFolder $name) -Destination $kit }
    Copy-Item LICENSE $kit
    $source = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'Cannot identify the source commit.' }
    $deps = Get-Content (Join-Path $app 'wumgr.deps.json') -Raw
    if ($deps -match 'Microsoft.WindowsDesktop.App|System.Windows.Forms|WuMgr.Tests') { throw 'Unexpected output dependency.' }
    foreach ($file in 'Interop.WUApiLib.dll','Interop.TaskScheduler.dll','System.Windows.Forms.dll','WuMgr.Tests.exe') {
        if (Test-Path (Join-Path $app $file)) { throw "Unexpected payload: $file" }
    }
    & (Join-Path $PSScriptRoot 'Inspect-PE.ps1') -App $app -Report (Join-Path $logs 'pe.json')
    & python (Join-Path $PSScriptRoot 'package.py') $dest $source (& dotnet --version).Trim() --stage $Stage
    if ($LASTEXITCODE) { throw 'Package certification failed.' }
} finally { Pop-Location }
