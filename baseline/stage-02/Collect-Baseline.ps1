#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('WuMgr-Baseline-' + [guid]::NewGuid())),
    [string]$MSBuildPath,
    [string]$ReferenceRoot,
    [switch]$Scan,
    [switch]$ExerciseStorePolicy
)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') {
    throw 'Stage 02 requires Windows, full MSBuild and the registered WUA and Task Scheduler type libraries.'
}
$revision = '2f02767cc1b7882cb2f913cc2a5ab5cfed733203'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$source = Join-Path $OutputDirectory 'source'
$results = Join-Path $OutputDirectory 'results'
if ((Test-Path $source) -or (Test-Path $results)) {
    throw "Choose a fresh output directory. Prior results are in $OutputDirectory."
}
New-Item -ItemType Directory -Path $results -Force | Out-Null
$report = [ordered]@{
    sourceCommit = $revision
    startedUtc = [datetime]::UtcNow.ToString('o')
    builds = [ordered]@{}
    help = @{ status = 'not run' }
    scan = @{ status = 'not run' }
}

$desktopShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
function Invoke-WuMgrProbe([string]$Name) {
    & $desktopShell -NoProfile -NonInteractive -File (Join-Path $PSScriptRoot 'Observe-WuMgr.ps1') -Results $results -Name $Name
    $resultPath = Join-Path $results "$Name.json"
    if (!(Test-Path $resultPath)) { throw "No evidence returned by the $Name probe." }
    Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
}

try {
    & git -C $repository cat-file -e "$revision^{commit}" 2>$null
    if ($LASTEXITCODE -ne 0) {
        & git -C $repository fetch --no-tags origin $revision
        if ($LASTEXITCODE -ne 0) { throw "Cannot fetch baseline $revision." }
    }
    & git -C $repository worktree add --detach $source $revision
    if ($LASTEXITCODE -ne 0) { throw 'Cannot create baseline worktree.' }
    $head = & git -C $source rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $head -ne $revision) { throw "Unexpected source revision: $head." }
    $report.sourceTree = & git -C $source rev-parse 'HEAD^{tree}'

    $os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    $admin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    $report.hostInfo = [ordered]@{
        product = $os.ProductName; edition = $os.EditionID; build = "$($os.CurrentBuild).$($os.UBR)"
        os64Bit = [Environment]::Is64BitOperatingSystem; collector64Bit = [Environment]::Is64BitProcess
        elevated = $admin; powershell = $PSVersionTable.PSVersion.ToString(); runnerImage = $env:ImageVersion
    }
    $pf86 = [Environment]::GetFolderPath('ProgramFilesX86')
    if (!$MSBuildPath) {
        $vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
        if (!(Test-Path $vswhere)) { throw 'Locate full MSBuild.exe from Visual Studio/Build Tools and pass -MSBuildPath.' }
        $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
            Select-Object -First 1
    }
    if (!$MSBuildPath -or !(Test-Path -LiteralPath $MSBuildPath)) { throw 'Full MSBuild.exe was not found.' }
    $report.msbuild = @{ path = $MSBuildPath; version = (& $MSBuildPath -nologo -version | Out-String).Trim() }
    $options = @()
    if (!$ReferenceRoot) {
        $ReferenceRoot = Join-Path $pf86 'Reference Assemblies\Microsoft\Framework'
        if (!(Test-Path (Join-Path $ReferenceRoot '.NETFramework\v4.6.1\mscorlib.dll'))) {
            $package = Join-Path $OutputDirectory 'net461.nupkg'
            $url = 'https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net461/1.0.3/microsoft.netframework.referenceassemblies.net461.1.0.3.nupkg'
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $package
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $pack = Join-Path $OutputDirectory 'net461'
            [IO.Compression.ZipFile]::ExtractToDirectory($package, $pack)
            $ReferenceRoot = Join-Path $pack 'build'
            $report.referencePackage = @{ url = $url; sha256 = (Get-FileHash $package).Hash }
        }
    }
    $refDll = Get-Item -LiteralPath (Join-Path $ReferenceRoot '.NETFramework\v4.6.1\mscorlib.dll')
    $report.referenceAssemblies = @{ path = $refDll.FullName; sha256 = (Get-FileHash $refDll.FullName).Hash }
    $options += "/p:TargetFrameworkRootPath=$ReferenceRoot"
    $sdkTools = @(Get-ChildItem (Join-Path $pf86 'Microsoft SDKs\Windows\*\bin\NETFX * Tools\tlbimp.exe') -ErrorAction SilentlyContinue |
        Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending)
    $report.tlbimp = @($sdkTools | ForEach-Object { @{ path = $_.FullName; version = $_.VersionInfo.FileVersion } })
    if ($sdkTools.Count) { $options += "/p:ResolveComReferenceToolPath=$($sdkTools[0].DirectoryName)" }
    $libs = @{ WUA = '{B596CC9F-56E5-419E-A622-E01BB457431E}'; TaskScheduler = '{E34CB9F1-C7F7-424C-BE29-027DCC09363A}' }
    foreach ($name in $libs.Keys) {
        foreach ($bits in 32,64) {
            $path = Join-Path $results "typelib-$name-$bits.log"
            & reg.exe query "HKCR\TypeLib\$($libs[$name])" /s "/reg:$bits" *> $path
        }
    }

    foreach ($cfg in 'Debug','Release') {
        $dir = Join-Path $source "wumgr\bin\$cfg"
        $log = Join-Path $results "$cfg.log"
        & $MSBuildPath (Join-Path $source 'wumgr.sln') /t:Build "/p:Configuration=$cfg" '/p:Platform=Any CPU' @options /nologo /v:minimal /fl "/flp:logfile=$log;verbosity=diagnostic"
        $exitCode = $LASTEXITCODE
        $build = [ordered]@{ status = 'fail'; exitCode = $exitCode; log = "$cfg.log" }
        $report.builds[$cfg] = $build
        if ($exitCode -ne 0) { continue }
        $exe = Get-Item -LiteralPath (Join-Path $dir 'wumgr.exe')
        Copy-Item -LiteralPath $dir -Destination (Join-Path $results $cfg) -Recurse
        $build.sha256 = (Get-FileHash $exe.FullName).Hash
        $build.fileVersion = $exe.VersionInfo.FileVersion
        $build.status = 'pass'
    }
    if ($report.builds.Release.status -eq 'pass') {
        $report.help = Invoke-WuMgrProbe 'help'
        if ($Scan -and $admin) { $report.scan = Invoke-WuMgrProbe 'scan' }
        elseif ($Scan) { $report.scan.reason = 'Original interactive startup requests elevation. Run the scan in an elevated test VM.' }
        $dataScript = Join-Path $PSScriptRoot 'Test-LegacyData.ps1'
        $dataArgs = '-STA -NoProfile -NonInteractive -File "{0}" -Results "{1}"' -f $dataScript, $results
        if ($ExerciseStorePolicy) { $dataArgs += ' -ExerciseStorePolicy' }
        $dataRun = Start-Process $desktopShell -ArgumentList $dataArgs -PassThru -NoNewWindow -RedirectStandardError (Join-Path $results 'legacy-stderr.log') -RedirectStandardOutput (Join-Path $results 'legacy-stdout.log')
        if (!$dataRun.WaitForExit(90000)) {
            $dataRun.Kill()
            throw 'The legacy data probe timed out. See legacy-data.json for completed cases.'
        }
        $dataPath = Join-Path $results 'legacy-data.json'
        if (Test-Path $dataPath) { $report.legacyData = Get-Content $dataPath -Raw | ConvertFrom-Json }
        if ($dataRun.ExitCode -ne 0 -or !$report.legacyData) { throw "Legacy data probe exited with $($dataRun.ExitCode). See legacy-data.json and legacy-stderr.log." }
    }
    if ($report.builds.Debug.status -ne 'pass' -or $report.builds.Release.status -ne 'pass') { throw 'A baseline build failed. See the Debug and Release logs.' }
    if ($report.help.status -ne 'pass') { throw 'Runtime help could not be verified. See help.log.' }
    if ($Scan -and $admin -and !$report.scan.hresult -and $report.scan.status -ne 'observed') { throw 'Scan was inconclusive. See scan.log and scan.json.' }
} catch {
    $report.error = $_.Exception.Message
    throw
} finally {
    $report.finishedUtc = [datetime]::UtcNow.ToString('o')
    $report | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $results 'baseline.json') -Encoding UTF8
    Write-Host "Stage 02 evidence: $results"
}
