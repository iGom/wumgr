[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$SystemDirectory = [Environment]::SystemDirectory,
    [string]$Importer
)
$ErrorActionPreference = 'Stop'
if (![Environment]::Is64BitProcess -or [Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Use x64 PowerShell on Windows.' }
if (!$Importer) {
    $kits = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft SDKs\Windows'
    $Importer = (Get-ChildItem "$kits\*\bin\NETFX * Tools\x64\TlbImp.exe" | Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending | Select-Object -First 1).FullName
}
if (!$Importer) { throw 'Pass the x64 .NET Framework SDK TlbImp.exe via -Importer.' }
$null = New-Item -ItemType Directory -Force -Path $OutputDirectory
$output = (Resolve-Path $OutputDirectory).Path
function Describe([string]$Path) {
    $item = Get-Item -LiteralPath $Path
    [ordered]@{ file = $item.Name; version = $item.VersionInfo.FileVersion; sha256 = (Get-FileHash $item.FullName).Hash.ToLowerInvariant() }
}
$sources = [ordered]@{
    WUApiLib = @{ dll = 'wuapi.dll'; guid = 'b596cc9f-56e5-419e-a622-e01bb457431e'; typelib = '2.0' }
    TaskScheduler = @{ dll = 'taskschd.dll'; guid = 'e34cb9f1-c7f7-424c-be29-027dcc09363a'; typelib = '1.0' }
}
$report = [ordered]@{ os = [Environment]::OSVersion.Version.ToString(); machine = 'X64'; importer = Describe $Importer; libraries = [ordered]@{} }
foreach ($name in $sources.Keys) {
    $spec = $sources[$name]
    $file = Join-Path $SystemDirectory $spec.dll
    $wrapper = Join-Path $output "Interop.$name.dll"
    & $Importer $file "/out:$wrapper" "/namespace:$name" /machine:X64 /nologo
    if ($LASTEXITCODE) { throw "TlbImp failed for $file (exit $LASTEXITCODE)." }
    $report.libraries[$name] = [ordered]@{ guid = $spec.guid; typeLibraryVersion = $spec.typelib; input = Describe $file; wrapper = Describe $wrapper }
}
$report | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $output 'provenance.json') -Encoding utf8NoBOM
