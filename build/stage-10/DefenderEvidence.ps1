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
            $name=($entry.Name -replace '[^A-Za-z]','').ToLowerInvariant()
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
