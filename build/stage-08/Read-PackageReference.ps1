# Native Windows PowerShell 5.1 and PowerShell 7 may expose different Appx projections.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputPath, [Parameter(Mandatory)][ValidateSet('Staged','Provisioned')][string]$View,
    [string]$TargetList)
$ErrorActionPreference = 'Stop'
$output = [ordered]@{ hostVersion=$PSVersionTable.PSVersion.ToString(); edition=$PSVersionTable.PSEdition
    view=$View; succeeded=$false; rows=@(); error=$null }
function Canonical-Sid($user) {
    $raw = $user.UserSecurityId
    $candidates = [ordered]@{ 'UserSecurityId.Value'=$raw.Value; 'UserSecurityId.Sid.Value'=$raw.Sid.Value
        'UserSecurityId.Sid'=$raw.Sid; 'UserSecurityId'=$raw; 'PackageUserInformation'=[string]$user }
    foreach ($key in $candidates.Keys) {
        $text = [string]$candidates[$key]
        if ($text -match '^\s*(S-1-(?:\d+-)+\d+)(?=\s|\[|:|$)') {
            try { return @{value=([Security.Principal.SecurityIdentifier]::new($Matches[1])).Value; source=$key} } catch { }
        }
    }
    return @{value=$null;source='unresolved'}
}
try {
    if ($View -eq 'Provisioned') {
        $output.rows = @(Get-AppxProvisionedPackage -Online -ErrorAction Stop | ForEach-Object {
            $p = $_.PackageName.Split('_')
            if ($p.Length -lt 5) { throw "Invalid package name: $($_.PackageName)" }
            [ordered]@{fullName=$_.PackageName;family="$($p[0])_$($p[-1])"}
        })
    } else {
        $targets = @(Get-Content -LiteralPath $TargetList -Encoding UTF8)
        $rows = [Collections.Generic.List[object]]::new()
        foreach ($pkg in Get-AppxPackage -AllUsers -PackageTypeFilter Main,Framework,Resource,Bundle,Optional -ErrorAction Stop) {
            $target = $pkg.PackageFullName -in $targets
            if ($target -and !$pkg.PackageUserInformation) {
                $rows.Add([ordered]@{fullName=$pkg.PackageFullName;state=$null;sid=$null;source='empty PackageUserInformation'})
            }
            foreach ($u in $pkg.PackageUserInformation) {
                $state = [string]$u.InstallState
                if (!$target -and $state -ne 'Staged') { continue }
                $resolved = Canonical-Sid $u
                $rows.Add([ordered]@{fullName=$pkg.PackageFullName;state=$state;sid=$resolved.value;source=$resolved.source
                    type=$u.PSObject.TypeNames[0];sidType=if ($null -ne $u.UserSecurityId) { $u.UserSecurityId.PSObject.TypeNames[0] }
                    rawText=[string]$u;rawSid=[string]$u.UserSecurityId;sidValue=[string]$u.UserSecurityId.Value;sidMember=[string]$u.UserSecurityId.Sid})
            }
        }
        $output.rows=$rows.ToArray()
    }
    $output.succeeded=$true
} catch {
    $output.error=[ordered]@{ message=$_.Exception.Message;hResult=('0x{0:X8}' -f $_.Exception.HResult)
        fullyQualifiedErrorId=$_.FullyQualifiedErrorId;inner=if ($_.Exception.InnerException) { $_.Exception.InnerException.Message } }
}
[IO.File]::WriteAllText($OutputPath,($output | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
