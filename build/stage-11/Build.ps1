#requires -Version 7.4
[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-11')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dest = [IO.Path]::GetFullPath($OutputDirectory, $root)
$evidence = Join-Path $dest 'evidence'
$distribution = Join-Path $dest 'distribution'

function Invoke-DotNet([string]$Log, [string[]]$Arguments) {
    $path = Join-Path $evidence "$Log.txt"
    & dotnet @Arguments *> $path
    if ($LASTEXITCODE -ne 0) {
        Get-Content -LiteralPath $path -Tail 40 | Write-Host
        throw "dotnet failed with exit $LASTEXITCODE ($Log)"
    }
}

function Test-ManagedInputs([string]$Source) {
    $previous = Get-Content 'validation/stage-10/remediation/ci-ltsc-r2.json' -Raw | ConvertFrom-Json
    $paths = @('WuMgr.Cli','WuMgr.Core','WuMgr.Tui','WuMgr.UnitTests','interop','global.json',
        'Directory.*','.editorconfig','wumgr.sln','wumgr/wu.ico','wumgr/app.manifest','NuGet.Config')
    & git diff --quiet $previous.source $Source -- @paths
    if ($LASTEXITCODE -eq 0) {
        $prior = [ordered]@{
            status = 'prior_evidence'
            source = $previous.source
            run = $previous.workflowUrl
            result = $previous.unitTests
            comparedPaths = $paths
        }
        $prior | ConvertTo-Json | Set-Content (Join-Path $evidence 'prior-units.json') -Encoding utf8NoBOM
        Write-Host "Unchanged managed inputs. Prior evidence $($previous.workflowRun), $($previous.unitTests)."
        return
    }
    if ($LASTEXITCODE -ne 1) { throw 'Use a full checkout including the previous verified commit.' }
    $project = 'WuMgr.UnitTests/WuMgr.UnitTests.csproj'
    Invoke-DotNet 'restore-tests' @('restore',$project,'--locked-mode','-r','win-x64')
    Invoke-DotNet 'build-tests' @('build',$project,'-c','Release','--no-restore','-p:Platform=x64')
    $units = 'WuMgr.UnitTests/bin/x64/Release/net11.0-windows10.0.28000.0/win-x64/WuMgr.UnitTests.dll'
    Invoke-DotNet 'unit-tests' @($units)
    Get-Content (Join-Path $evidence 'unit-tests.txt') | Write-Host
}

Push-Location $root
try {
    if (!$IsWindows) { throw 'The production build requires Windows x64.' }
    $source = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -or $source -notmatch '^[0-9a-f]{40}$') { throw 'Missing source identity.' }
    $changes = & git status --porcelain --untracked-files=normal
    if ($LASTEXITCODE -or $changes) { throw 'Build the release from a clean working tree.' }
    if ((Test-Path -LiteralPath $dest) -and (Get-ChildItem -LiteralPath $dest -Force)) {
        throw "Use an empty output directory: $dest"
    }
    $null = New-Item -ItemType Directory -Force -Path $distribution,$evidence
    $sdk = (& dotnet --version).Trim()
    if ($LASTEXITCODE -or $sdk -notmatch '^11\.0\.1\d\d$') { throw "Unexpected .NET SDK $sdk" }
    $dotnetRoot = Split-Path -Parent (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    $provenance = Get-Content 'interop/provenance.json' -Raw | ConvertFrom-Json
    foreach ($lib in 'WUApiLib','TaskScheduler') {
        $wrapper = $provenance.libraries.$lib.wrapper
        $actual = Get-FileHash -LiteralPath (Join-Path 'interop' $wrapper.file) -Algorithm SHA256
        if ($actual.Hash -ne $wrapper.sha256) { throw "Interop hash mismatch for $lib" }
    }
    $tokens = $null
    $syntax = $null
    $owner = Join-Path $PSScriptRoot 'Confirm-Portable.ps1'
    [void][Management.Automation.Language.Parser]::ParseFile($owner, [ref]$tokens, [ref]$syntax)
    if ($syntax.Count) { throw ($syntax.Message -join [Environment]::NewLine) }
    Write-Host "Source $source, SDK $sdk, interop SHA-256 and owner script syntax verified."
    & python -B (Join-Path $PSScriptRoot 'test_package.py') -v 2>&1 |
        Tee-Object -FilePath (Join-Path $evidence 'archive-tests.txt') | Write-Host
    if ($LASTEXITCODE) { throw 'Packaging tests failed.' }
    Test-ManagedInputs $source

    $project = 'WuMgr.Cli/WuMgr.Cli.csproj'
    foreach ($mode in 'framework-dependent','self-contained') {
        $app = Join-Path $dest "staging/$mode/app"
        $standalone = ($mode -eq 'self-contained').ToString().ToLowerInvariant()
        Write-Host "Publishing $mode"
        Invoke-DotNet "restore-$mode" @('restore',$project,'--locked-mode','-r','win-x64',"-p:SelfContained=$standalone")
        Invoke-DotNet "publish-$mode" @('publish',$project,'-c','Release','-r','win-x64','--no-restore',
            '--self-contained',$standalone,'-p:Platform=x64','-p:ContinuousIntegrationBuild=true',
            '-p:DebugType=None','-p:DebugSymbols=false',"-p:SourceRevisionId=$source",'-o',$app)
        & ./build/stage-07/Inspect-PE.ps1 -Production -App $app -Report (Join-Path $evidence "pe-$mode.json")
        & python -B (Join-Path $PSScriptRoot 'package.py') $dest $mode $source $sdk $dotnetRoot
        if ($LASTEXITCODE) { throw "Package verification failed for $mode" }
    }
    Copy-Item -LiteralPath $owner,(Join-Path $PSScriptRoot 'OWNER.md') -Destination $distribution
    Copy-Item -LiteralPath (Join-Path $distribution 'SHA256SUMS.txt') -Destination $evidence
    if ($env:GITHUB_STEP_SUMMARY) {
        "### WuMgr win-x64 · $source" | Add-Content $env:GITHUB_STEP_SUMMARY
        Get-Content (Join-Path $distribution 'SHA256SUMS.txt') | ForEach-Object { "    $_" } |
            Add-Content $env:GITHUB_STEP_SUMMARY
    }
} finally {
    Pop-Location
}
