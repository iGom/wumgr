# Deterministic projections. These functions take observations as inputs.
function Get-TerminalKind([bool]$Visible,[bool]$Session) {
    if ($Visible) { return 'conhost' }
    if ($Session) { return 'Windows Terminal' }
    return 'Unknown'
}
function Select-CbsTarget($Rows,[string]$Identity,[string]$Kb) {
    if (!$Identity -and !$Kb) { return @{reason='Supply -CbsIdentity or -CbsKb.'} }
    $selected=@($Rows | Where-Object {
        (!$Identity -or $_.identity -ceq $Identity) -and (!$Kb -or $_.kb -eq $Kb) -and ($Identity -or $_.state -eq 'Installed')
    })
    if ($selected.Count -ne 1) { return @{reason="Found $($selected.Count) matching identities. Supply one exact identity from this inventory."} }
    return @{target=$selected[0]}
}
function Test-WuMgrRestartReceipt($Original,$Stamp,[string]$Source,[string]$Digest,[string]$Identity) {
    $hr=$Original.data.servicing.hResult
    return ($Original.rebootRequired -eq $true -and $Original.data.servicingResult.code -eq 'restart_required' -and
        $null -ne $hr -and [int64]$hr -in 3010,-2147021886,2147945410 -and
        $Original.data.servicing.finalStateConfirmed -eq $false -and $Original.data.servicing.before.identity -ceq $Identity -and
        $Stamp.identity -ceq $Identity -and $Stamp.source -ceq $Source -and $Stamp.sha256 -eq $Digest)
}
