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

function Test-ExactAppPlan($Reply,[string]$Id,[ValidateSet('Leaf','Prepare','Install')][string]$Purpose,[switch]$ForcePrepare) {
    if ($ForcePrepare -and $Purpose -ne 'Prepare') { return $false }
    $op=$Reply.data.operation
    if ($null -eq $Reply.exitCode -or $Reply.exitCode -ne 0 -or $Reply.code -cne 'ok' -or !$op -or
        $op.ids -isnot [array] -or $op.ids.Count -ne 1 -or $op.ids[0] -cne $Id) { return $false }
    $install=$Purpose -eq 'Install'
    $action=if ($install) { 'Install' } else { 'Download' }
    return ($op.action -ceq $action -and $op.installs -is [bool] -and $op.installs -eq $install -and
        $op.transfersPayloads -is [bool] -and $op.transfersPayloads -ne $install -and
        $op.payload.installRoot -is [bool] -and $op.payload.installRoot -eq ($Purpose -eq 'Prepare') -and
        $op.forcesDownload -is [bool] -and $op.forcesDownload -eq [bool]$ForcePrepare -and $op.payload.force -is [bool] -and $op.payload.force -eq [bool]$ForcePrepare)
}

function Get-SortObservation($Trace,[string]$Confirmation) {
    $tokens=@{'F2'=@('SS3-Q','CSI-12~');'F3'=@('SS3-R','CSI-13~');'Ctrl+F3'=@('CSI-1;5R','CSI-13;5~','SS3-1;5R','SS3-5R')}
    if ($Confirmation -ne 'yes' -or !($Trace | Where-Object { $_.layer -eq 'tui-exit' -and $null -ne $_.result -and $_.result -eq 0 })) { return 'PENDING_MANUAL_VALIDATION' }
    foreach ($key in $tokens.Keys) {
        $end=@($Trace | Where-Object { $_.layer -eq 'console-end' -and $_.gesture -ceq $key -and $_.observations -gt 0 })
        $native=@($Trace | Where-Object { $_.gesture -ceq $key -and (($_.layer -eq 'console-vk' -and $_.value -ceq $key) -or ($_.layer -eq 'console-vt' -and $_.value -cin $tokens[$key])) })
        if (!$end.Count -or !$native.Count) { return 'PENDING_MANUAL_VALIDATION' }
    }
    if (!($Trace | Where-Object { ($_.layer -in 'app-key','manager-main','manager-table' -and $_.value -ceq 'F2') -or ($_.layer -eq 'sections-opened' -and $_.value -ceq 'F2') })) { return 'PENDING_MANUAL_VALIDATION' }
    $previous='';$pair=$false
    foreach ($event in @($Trace | Where-Object layer -eq 'f3-rendered')) {
        if ($event.value -cmatch '^([^/]+)/(ascending|descending)$') {
            $opposite=if ($Matches[2] -eq 'ascending') { 'descending' } else { 'ascending' }
            if ($previous -ceq ($Matches[1]+'/'+$opposite)) { $pair=$true }
        }
        $previous=$event.value
    }
    if ($pair -and ($Trace | Where-Object { $_.layer -eq 'sort-chooser' -and $_.value -eq 'opened' })) { return 'PASS' }
    if ($Trace | Where-Object { $_.layer -eq 'tui-exit' -and $_.capped }) { return 'PENDING_MANUAL_VALIDATION' }
    return 'FAIL'
}

function Test-StubReference($Sample,[string]$Sid,[string]$Family,[string]$FullName,[string]$Reason) {
    if ($Sample.ok -isnot [bool] -or !$Sample.ok -or $Sample.engine -cne 'Desktop' -or $Sample.version -notmatch '^5\.1\.' -or
        $Sample.x64 -isnot [bool] -or !$Sample.x64 -or $Sample.sid -cne $Sid -or $Sample.family -cne $Family -or
        $Sample.fullName -cne $FullName -or $Sample.isStub -isnot [bool] -or $Sample.preference -cnotin 'Full','Stub') { return $false }
    return $Reason -ceq ('native_preference_'+$Sample.preference.ToLowerInvariant())
}

function Get-CatalogRootUnavailable($Snapshot,[string]$Offer,[string]$Sid) {
    $parts=$Offer.Split('/')
    if ($parts.Count -eq 5 -and $parts[0] -eq '855e8a7c-ecb4-4ca3-b045-1dfa50104289' -and $parts[3] -ceq 'CurrentUserOnly' -and $parts[4] -ceq $Sid) {
        foreach ($row in $Snapshot.data) {
            if ($row.context -cne $Sid -or $row.appUpdate.confidence -ne 'stale') { continue }
            if ($row.appUpdate.roots | Where-Object { [string]$_.updateId -eq $parts[1] -and [string]$_.revision -ceq $parts[2] }) {
                return @{code='stale_metadata';sources=@($row.appUpdate.staleSources);message='The exact root has expired or future-dated metadata (four-hour TTL). Run apps updates online for the same account, market and locale, then recheck this root.'}
            }
        }
    }
    return @{code='no_applicable_exact_root';message='Select one exact applicable installation root in this account and workspace.'}
}

function Test-NativeAttemptHistory($Old,$New) {
    if (!$Old.Count -or $Old.Count -ne $New.Count) { return $false }
    for ($i=0;$i -lt $Old.Count;$i++) {
        $a=$Old[$i];$b=$New[$i]
        if (!$a.operation -or !$a.observedAt -or $a.operation -cne $b.operation -or $a.observedAt -ne $b.observedAt -or !$a.native -or !$b.native) { return $false }
        foreach ($field in 'overall','overallHResult','item','itemHResult','reboot','overallReboot','itemReboot') {
            if (!$a.native.Contains($field) -or !$b.native.Contains($field) -or $a.native[$field] -ne $b.native[$field]) { return $false }
        }
        if ($a.id -and $a.id -ne $b.id) { return $false }
        if ($a.postcondition) {
            if (!$b.postcondition) { return $false }
            foreach ($key in $a.postcondition.Keys) {
                if (!$b.postcondition.Contains($key)) { return $false }
                if ($key -eq 'currentMains') {
                    $oldMains=@($a.postcondition[$key]);$newMains=@($b.postcondition[$key])
                    if ($oldMains.Count -ne $newMains.Count) { return $false }
                    for ($j=0;$j -lt $oldMains.Count;$j++) { if ($oldMains[$j] -cne $newMains[$j]) { return $false } }
                } elseif ($a.postcondition[$key] -cne $b.postcondition[$key]) { return $false }
            }
        } elseif ($b.postcondition) { return $false }
    }
    return $true
}
