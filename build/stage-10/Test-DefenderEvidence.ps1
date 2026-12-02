$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'DefenderEvidence.ps1')
$row=@{kb='KB2267602';title='Security Intelligence Update for Microsoft Defender Antivirus - KB2267602 (Version 1.463.558.0)'}
$target=Get-DefenderTarget $row
$start=[datetimeoffset]'2026-12-01T10:00Z';$end=$start.AddMinutes(2)
$before=@{AntiVirus='1.463.548.0';AntiSpyware='1.463.548.0'}
$after=@{AntiVirus='1.463.558.0';AntiSpyware='1.463.558.0'}
$events=@(foreach($type in 'AntiVirus','AntiSpyware') {
    @{type=$type;at=$start.AddMinutes(1);previous=$before.$type;current=$after.$type}
})
if (!(Test-DefenderEvidence $target $before $after $events $start $end $false)) { throw 'Expected exact independently confirmed transition.' }
if ((Test-DefenderEvidence $target $before $after $events $end $end $false) -or
    (Test-DefenderEvidence $target $before $after $events $start $end $true) -or
    (Test-DefenderEvidence $target $before $after @($events[0]) $start $end $false) -or
    (Test-DefenderEvidence $target $after $after $events $start $end $false) -or
    (Get-DefenderTarget @{kb='KB42';title=$row.title})) { throw 'Ambiguous or unrelated Defender evidence accepted.' }
'PASS Defender evidence: identity, AV/AS transitions, time window, pending and supersedence controls'
