# Owner-only, read-only WinRT reference. Launched in the inbox x64 Windows PowerShell process.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Family,[Parameter(Mandatory)][string]$FullName)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
$sample=[ordered]@{ok=$false;engine=$PSVersionTable.PSEdition;version=$PSVersionTable.PSVersion.ToString()
    x64=[Environment]::Is64BitProcess;sid=$null;family=$null;fullName=$null;isStub=$null;preference=$null;error=$null}
try {
    if ($sample.engine -ne 'Desktop' -or $PSVersionTable.PSVersion.Major -ne 5 -or !$sample.x64) { throw 'Requires x64 Windows PowerShell 5.1.' }
    $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
    try { $sample.sid=$identity.User.Value } finally { $identity.Dispose() }
    Add-Type -AssemblyName 'System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089'
    $manager=[Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]::new()
    $package=$manager.FindPackageForUser('',$FullName)
    if (!$package -or $package.IsFramework -or $package.IsBundle -or $package.IsResourcePackage -or $package.IsOptional) { throw 'The exact registered Main was not found.' }
    $sample.family=$package.Id.FamilyName
    $sample.fullName=$package.Id.FullName
    if ($sample.family -cne $Family -or $sample.fullName -cne $FullName) { throw 'The observed package identity differs from the requested Main.' }
    $sample.isStub=$package.IsStub
    $sample.preference=$manager.GetPackageStubPreference($Family).ToString()
    if ($sample.isStub -isnot [bool] -or $sample.preference -cnotin 'Full','Stub') { throw 'Unrecognized WinRT package state or preference.' }
    $sample.ok=$true
} catch {
    $sample.error=[ordered]@{message=$_.Exception.Message;hResult=('0x{0:X8}' -f $_.Exception.HResult)}
}
[Console]::WriteLine(($sample | ConvertTo-Json -Depth 5 -Compress))
if (!$sample.ok) { exit 1 }
