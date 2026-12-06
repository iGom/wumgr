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

# Scripted event readers and clocks only. No Windows provider or application is called.
foreach ($index in 0,1) { $events[$index].record=1534+$index }
$clock=@{now=$end;calls=0}
$poll={ $clock.now=$clock.now.AddSeconds(2) }
$late={
    param($a,$b)
    $clock.calls++
    if ($clock.calls -eq 1) {
        $e=[System.Management.Automation.ErrorRecord]::new([InvalidOperationException]::new('localized message'),
            'NoMatchingEventsFound',[System.Management.Automation.ErrorCategory]::ObjectNotFound,$null)
        throw $e
    }
    if ($clock.calls -eq 2) { return $events[0] }
    $events
}
$result=Wait-DefenderEvents $target $before $start $end $late { $clock.now } $poll
if ($result.state -ne 'matched' -or $result.attempts.Count -ne 3 -or $result.attempts[0].query -ne 'empty' -or
    $result.records.Count -ne 2 -or $result.records[0].firstSeen -ne $end.AddSeconds(2)) { throw 'Delayed, duplicate or localized empty results mishandled.' }
$denied=Wait-DefenderEvents $target $before $start $end { throw [UnauthorizedAccessException]::new('denied') } { $end } {}
if ($denied.state -ne 'read_error' -or $denied.attempts.Count -ne 1 -or !$denied.attempts[0].query.hResult) { throw 'Event access error treated as empty.' }
$clock.now=$end
$result=Wait-DefenderEvents $target $before $start $end {} { $clock.now } $poll
if ($result.state -ne 'incomplete' -or $result.attempts.Count -ne 16 -or $result.attempts[-1].queryEnd -ne $end.AddSeconds(5)) { throw 'Unbounded polling or moving event creation window.' }
$tail=@($events | ForEach-Object { $event=$_.Clone();$event.at=$end.AddSeconds(1);$event })
$result=Wait-DefenderEvents $target $before $start $end { $tail } { $end.AddSeconds(40) } {}
if ($result.state -ne 'post_exit_only' -or $result.attempts.Count -ne 1) { throw 'Post-exit events silently counted as in-process evidence.' }

# Exercise the production collector with in-memory providers. A failed read must not skip another channel.
. (Join-Path $PSScriptRoot 'Owner-Scenarios.ps1')
function Assert($ok,$message) { if (!$ok) { throw $message } }
function Success($r) { Assert ($r.exitCode -eq 0) 'Unexpected exit.' }
function Evidence($name,$observation) { $captured[$name]=$observation }
function Get-Signatures { if (!$captured.ContainsKey('defender-before')) { return $beforeState }; $afterState }
function Reference-History { throw [InvalidOperationException]::new('history fixture') }
function Wait-DefenderEvents { throw [UnauthorizedAccessException]::new('event fixture') }
function Wu($name,$arguments) {
    if ($name -eq 'classic-install') { throw [FormatException]::new('invalid CLI envelope fixture') }
    @{exitCode=0;data=@()}
}
$beforeState=$before;$afterState=$after;$captured=@{};$Phase='Classic';$OfferId='service/id/200/Default/sid'
$failed=$false
try { Invoke-DefenderInstallEvidence $target ($OfferId.Split('/')) @() @() } catch { $failed=$_.Exception.Message -match 'CLI evidence could not be collected' }
if (!$failed -or $captured['defender-installer-result'].status -ne 'error' -or $captured['defender-events'].status -ne 'error' -or
    $captured['classic-reference'].status -ne 'error' -or $captured['defender-after'].status -ne 'ok' -or
    $captured['defender-rescan'].status -ne 'ok' -or $captured['defender-pending'].status -ne 'ok') { throw 'Independent evidence lost after a provider failure.' }
'PASS Defender collector: delayed visibility, localized empty, denial, bounded timeout, post-exit evidence and independent channels'

$fixture=Get-Content -Raw (Join-Path $PSScriptRoot 'defender-history.fixture.json') | ConvertFrom-Json -AsHashtable
$row=$fixture.history
$id=@($fixture.service,$row.updateId,$row.revision)
function Correlate($entries) { Measure-DefenderHistory $entries $id $fixture.operationStart $fixture.operationEnd }
$result=Correlate $row
if (!$result.matched -or $result.serviceEvidence -ne 'not_reported' -or $null -ne $row.service) { throw 'Owner WUA row with null ServiceID lost or rewritten.' }
foreach ($field in @(@('service','another'),@('updateId','other'),@('revision',201),@('client','Windows Defender'),
    @('at','2026-12-06T13:41:32Z'),@('action','Uninstallation'),@('resultCode',4),@('hResult',-1),@('serviceRead','read_error'))) {
    $wrong=@{}+$row;$wrong[$field[0]]=$field[1]
    if ((Correlate $wrong).matched) { throw "Invalid WUA history matched: $($field[0])" }
}
$explicit=@{}+$row;$explicit.service=$id[0]
if (!(Correlate $explicit).matched -or (Correlate @($row,$explicit)).matched) { throw 'Service comparison or ambiguity regression.' }
'PASS Defender history: owner LTSC 60673174/200 with native null service, explicit service, strict identity and negative controls'
