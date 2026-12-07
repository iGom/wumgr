[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-07', [ValidateSet(7,8,9,10)][int]$Stage = 7)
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
    $ownerScripts = if ($Stage -eq 10) { @('Invoke-Validation.ps1','Owner-Scenarios.ps1','DefenderEvidence.ps1','Test-DefenderEvidence.ps1','CatalogComparison.ps1','Owner-Delta.ps1','RetestEvidence.ps1','Test-RetestEvidence.ps1') } elseif ($Stage -eq 9) { @('Invoke-PolicyValidation.ps1') } elseif ($Stage -eq 8) { @('Invoke-Validation.ps1','Read-PackageReference.ps1') } else { @('Invoke-ContextValidation.ps1') }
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
    $inspect = @{App=$app;Report=(Join-Path $logs 'pe.json')}
    if ($Stage -eq 10) {
        Copy-Item (Join-Path $stageFolder 'scenarios.json'),(Join-Path $stageFolder 'MATRIX.md') $kit
        Copy-Item (Join-Path $stageFolder 'RETEST.md'),(Join-Path $stageFolder 'supplemental.json') $kit
        Copy-Item (Join-Path $stageFolder 'Owner-Delta.ps1'),(Join-Path $stageFolder 'interaction.csv') $kit
        Copy-Item (Join-Path $stageFolder 'defender-history.fixture.json') $kit
        Copy-Item (Join-Path $stageFolder 'RetestEvidence.ps1') $kit
        & (Join-Path $stageFolder 'Test-RetestEvidence.ps1') | Tee-Object -FilePath (Join-Path $logs 'retest-predicates.txt') | Write-Host
        $ownerReports=Join-Path $root 'validation/stage-10/remediation'
        foreach ($report in 'owner-r4.csv','owner-r5.md','owner-fix13-wpn.md','owner-20261206-r6.md','owner-xboxidentity-20261206.md','owner-a04e166-r5.md') {
            Copy-Item (Join-Path $ownerReports $report) $kit
        }
        & (Join-Path $stageFolder 'Test-DefenderEvidence.ps1') | Tee-Object -FilePath (Join-Path $logs 'defender-predicates.txt') | Write-Host
        $diag = (New-Item -ItemType Directory (Join-Path $kit 'diagnostics')).FullName
        $tempPublish = Join-Path $dest 'diagnostic-publish'
        Invoke-DotNet 'publish-diagnostic.txt' @('publish','WuMgr.Tests/WuMgr.Tests.csproj','--no-restore','-c','Release',
            '-r','win-x64','--self-contained','true','-p:Platform=x64','-o',$tempPublish)
        $layout = foreach ($file in Get-ChildItem -LiteralPath $tempPublish -Recurse -File) {
            $rel = [IO.Path]::GetRelativePath($tempPublish,$file.FullName).Replace('\','/')
            $shared = Join-Path $app $rel
            $from = 'app'
            if (!(Test-Path -LiteralPath $shared -PathType Leaf) -or (Get-FileHash $shared).Hash -ne (Get-FileHash $file.FullName).Hash) {
                $from = 'diagnostics'
                $to = Join-Path $diag $rel
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
                [IO.File]::Copy($file.FullName,$to)
            }
            @{name=$rel;from=$from}
        }
        ConvertTo-Json -InputObject @($layout) | Set-Content (Join-Path $diag 'layout.json') -Encoding utf8NoBOM
        $inspect.Diagnostic = $diag
    }
    & (Join-Path $PSScriptRoot 'Inspect-PE.ps1') @inspect
    & python (Join-Path $PSScriptRoot 'package.py') $dest $source (& dotnet --version).Trim() --stage $Stage
    if ($LASTEXITCODE) { throw 'Package certification failed.' }
} finally { Pop-Location }
