# Pure predicates shared with the fixture tests. The owner collector supplies native observations.
function Get-DefenderTarget($row) {
    if ($row.kb -notmatch '^(?:KB)?2267602$' -or $row.title -notmatch '(?i)Security Intelligence Update for Microsoft Defender Antivirus.*\bKB2267602\b.*\bVersion\s+(\d+\.\d+\.\d+\.\d+)\b') { return }
    [version]$Matches[1]
}
function Test-DefenderEvidence($target,$before,$after,$events,$from,$to,[bool]$pending) {
    if (!$target -or $pending) { return $false }
    foreach ($type in 'AntiVirus','AntiSpyware') {
        $old=[version]$before.$type
        if (!$old -or $old -ge $target -or [version]$after.$type -ne $target) { return $false }
        $found=@($events | Where-Object { $_.at -ge $from -and $_.at -le $to -and
            $_.type -eq $type -and $_.previous -eq $old.ToString() -and $_.current -eq $target.ToString() })
        if (!$found.Count) { return $false }
    }
    return $true
}
function Get-Signatures {
    $status=Get-MpComputerStatus -ErrorAction Stop
    @{AntiVirus=$status.AntivirusSignatureVersion;AntiSpyware=$status.AntispywareSignatureVersion}
}
function Get-DefenderUpdates($from,$to) {
    $filter=@{LogName='Microsoft-Windows-Windows Defender/Operational';Id=2000;StartTime=$from.UtcDateTime;EndTime=$to.UtcDateTime}
    foreach ($event in Get-WinEvent -FilterHashtable $filter -ErrorAction Stop) {
        $fields=@{}
        foreach ($entry in ([xml]$event.ToXml()).Event.EventData.Data) {
            $name=($entry.GetAttribute('Name') -replace '[^A-Za-z]','').ToLowerInvariant()
            $fields[$name]=$entry.InnerText
        }
        $type=$fields['signaturetype']
        if (!$type) { $type=$fields['securityintelligencetype'] }
        $current=$fields['currentsignatureversion']; $previous=$fields['previoussignatureversion']
        if (!$current) { $current=$fields['currentsecurityintelligenceversion'] }
        if (!$previous) { $previous=$fields['previoussecurityintelligenceversion'] }
        [pscustomobject]@{record=$event.RecordId;at=[datetimeoffset]$event.TimeCreated;type=$type;previous=$previous;current=$current;fields=$fields}
    }
}

# Preserve every independently measurable channel, including its original provider error.
function Get-DefenderObservation([scriptblock]$probeAction) {
    try {
        $value=& $probeAction
        return [ordered]@{status='ok';value=$value}
    } catch {
        return [ordered]@{status='error';errorId=$_.FullyQualifiedErrorId;error=$_.Exception.Message;
            hResult=('0x{0:X8}' -f $_.Exception.HResult);exception=$_.Exception.GetType().FullName}
    }
}

function Wait-DefenderEvents($target,$before,[datetimeoffset]$from,[datetimeoffset]$ended,
    [scriptblock]$Read={ param($a,$b) Get-DefenderUpdates $a $b },
    [scriptblock]$Now={ [datetimeoffset]::UtcNow },[scriptblock]$Pause={ Start-Sleep -Seconds 2 }) {
    # Event creation time and event visibility are different clocks. The 5s tail is diagnostic only.
    $cutoff=$ended.AddSeconds(5)
    $deadline=$ended.AddSeconds(30)
    $targetState=@{AntiVirus=$target.ToString();AntiSpyware=$target.ToString()}
    $records=[ordered]@{}
    $attempts=[Collections.Generic.List[object]]::new()
    $state='incomplete'
    for ($i=1;$i -le 16;$i++) {
        $seen=& $Now
        $upper=if ($seen -lt $cutoff) { $seen } else { $cutoff }
        $sample=Get-DefenderObservation { & $Read $from $upper }
        $detail=[ordered]@{observedAt=$seen;queryEnd=$upper}
        if ($sample.status -eq 'error') {
            if (($sample.errorId -split ',',2)[0] -cne 'NoMatchingEventsFound') {
                $detail.query=$sample
                $attempts.Add($detail)
                $state='read_error'
                break
            }
            $detail.query='empty'
        } else {
            $detail.query='ok'
            foreach ($event in @($sample.value)) {
                if ($null -eq $event) { continue }
                $id=[string]$event.record
                if (!$records.Contains($id)) { $records[$id]=@{firstSeen=$seen;event=$event} }
            }
        }
        $attempts.Add($detail)
        $observedEvents=@($records.Values | ForEach-Object { $_.event })
        if (Test-DefenderEvidence $target $before $targetState $observedEvents $from $ended $false) { $state='matched';break }
        if ($seen -ge $deadline -or $i -eq 16) {
            if (Test-DefenderEvidence $target $before $targetState $observedEvents $from $cutoff $false) { $state='post_exit_only' }
            break
        }
        & $Pause
    }
    [ordered]@{state=$state;operationStart=$from;operationEnd=$ended;diagnosticEventCutoff=$cutoff;
        visibilityDeadline=$deadline;attempts=$attempts.ToArray();records=@($records.Values)}
}

function Measure-DefenderHistory($rows,$identity,[datetimeoffset]$from,[datetimeoffset]$to) {
    $exact=@($rows | Where-Object {
        $_.updateId -eq $identity[1] -and $null -ne $_.revision -and $_.revision -eq [int]$identity[2] -and
        $_.client -ceq 'WuMgr' -and $_.action -ceq 'Installation' -and
        $null -ne $_.resultCode -and $_.resultCode -eq 2 -and $null -ne $_.hResult -and $_.hResult -eq 0 -and
        $null -ne $_.at -and ([datetimeoffset]$_.at) -ge $from.AddSeconds(-1) -and ([datetimeoffset]$_.at) -le $to
    })
    $state='no_matching_entry'
    if ($exact.Count -eq 1) {
        $entry=$exact[0]
        $state=if ($entry.serviceRead -in 'invalid','read_error') { $entry.serviceRead }
            elseif ($null -eq $entry.service -or $entry.service -ceq '') { 'not_reported' }
            elseif ($entry.service -eq $identity[0]) { 'matched' } else { 'conflict' }
    } elseif ($exact.Count -gt 1) { $state='ambiguous' }
    [ordered]@{matched=$state -in 'matched','not_reported';serviceEvidence=$state;exactEntries=$exact.Count}
}
