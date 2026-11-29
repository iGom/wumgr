#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('WuMgr-Baseline-' + [guid]::NewGuid())),
    [string]$MSBuildPath,
    [string]$ReferenceRoot,
    [switch]$Scan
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

function Invoke-WuMgrProbe([string]$Name, [string]$Arguments, [int]$TimeoutSeconds) {
    # A console parent lets the original WinExe attach and write its own messages.
    $log = Join-Path $results "$Name.log"
    $batch = Join-Path $results "$Name.cmd"
    @('@echo off', ('"%~dp0Release\wumgr.exe" ' + $Arguments + ' >"%~dp0' + $Name + '.log" 2>&1'), 'exit /b %errorlevel%') |
        Set-Content -LiteralPath $batch -Encoding Ascii
    $process = Start-Process $env:ComSpec -ArgumentList "/d /c $Name.cmd" -WorkingDirectory $results -WindowStyle Hidden -PassThru
    $answer = [ordered]@{ status = 'inconclusive'; log = "$Name.log" }
    try {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        do {
            $done = $process.WaitForExit(500)
            $lines = if (Test-Path $log) { @(Get-Content -LiteralPath $log) } else { @() }
            if ($Name -eq 'help' -and $done) {
                $answer.exitCode = $process.ExitCode
                $answer.sawHelp = [bool]($lines -match 'Available command line options')
                if ($answer.exitCode -ne 0) { $answer.status = 'fail' }
                elseif ($answer.sawHelp) { $answer.status = 'pass' }
                break
            }
            if ($Name -eq 'scan') {
                $started = $lines -match 'LOG: Searching for updates'
                if ($started) {
                    $err = $lines | Select-String -Pattern '0x[0-9a-fA-F]{8}' | Select-Object -Last 1
                    if ($err) { $answer.status = 'fail'; $answer.hresult = $err.Matches[0].Value; break }
                    $found = $lines | Select-String -Pattern 'LOG: Found (\d+) pending updates\.' | Select-Object -Last 1
                    if ($found) {
                        $answer.status = 'observed'
                        $answer.pendingCount = [int]$found.Matches[0].Groups[1].Value
                        break
                    }
                }
            }
        } while (!$done -and $timer.Elapsed.TotalSeconds -lt $TimeoutSeconds)
        if ($answer.status -eq 'inconclusive') {
            $answer.reason = if ($done) { 'Expected output was not observed.' } else { 'Probe timed out.' }
        }
    } finally {
        if (!$process.HasExited) {
            # Only the probe's cmd.exe and its own child processes.
            & taskkill.exe /PID $process.Id /T /F | Out-Null
            [void]$process.WaitForExit(5000)
        }
        $process.Dispose()
        Remove-Item -LiteralPath $batch
    }
    return $answer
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
        $report.help = Invoke-WuMgrProbe 'help' '-console -help' 30
        if ($Scan -and $admin) { $report.scan = Invoke-WuMgrProbe 'scan' '-console -update' 180 }
        elseif ($Scan) { $report.scan.reason = 'Original interactive startup requests elevation. Run the scan in an elevated test VM.' }
    }
    if ($report.builds.Debug.status -ne 'pass' -or $report.builds.Release.status -ne 'pass') { throw 'A baseline build failed. See the Debug and Release logs.' }
    if ($report.help.status -ne 'pass') { throw 'Runtime help could not be verified. See help.log.' }
} catch {
    $report.error = $_.Exception.Message
    throw
} finally {
    $report.finishedUtc = [datetime]::UtcNow.ToString('o')
    $report | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $results 'baseline.json') -Encoding UTF8
    Write-Host "Stage 02 evidence: $results"
}
