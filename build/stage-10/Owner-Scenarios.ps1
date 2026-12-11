function Expand-DiagnosticHost([string]$directory) {
        foreach ($f in (Get-Content -LiteralPath (Join-Path $kit 'diagnostics/layout.json') -Raw | ConvertFrom-Json)) {
            $name="$($f.from)/$($f.name)"
            $source=Join-Path $kit $name
            Assert ((Get-FileHash -LiteralPath $source).Hash -eq $m.files[$name]) "Diagnostic dependency $name"
            $dest=Join-Path $directory $f.name
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
            [IO.File]::Copy($source,$dest)
        }
}
# Dot-sourced only by Invoke-Validation.ps1 in the owner's session.
function Diagnostic([guid]$run,[string]$verb,[string]$point='none',[switch]$Arm) {
    $p=[Diagnostics.ProcessStartInfo]::new((Join-Path $script:diagRoot 'WuMgr.Tests.exe'))
    $p.UseShellExecute=$false
    $p.RedirectStandardOutput=$p.RedirectStandardError=$true
    foreach ($w in '--owner-stage10-policy-fault',$run.ToString('D'),$verb,$point) { $p.ArgumentList.Add($w) }
    $child=[Diagnostics.Process]::Start($p)
    $err=$child.StandardError.ReadToEndAsync()
    if ($Arm) { return @{child=$child;err=$err} }
    try {
        $stream=$child.StandardOutput.ReadToEndAsync()
        if (!$child.WaitForExit(90000)) { $child.Kill();throw 'Diagnostic timed out.' }
        $reply=$stream.GetAwaiter().GetResult() | ConvertFrom-Json -AsHashtable
        Evidence "$run-$verb-$point-$([guid]::NewGuid().ToString('N').Substring(0,6))" @{exit=$child.ExitCode;reply=$reply;stderr=$err.GetAwaiter().GetResult()}
        Assert ($reply.exitCode -eq $child.ExitCode) 'Diagnostic exit mismatch.'
        return $reply
    } finally { $child.Dispose() }
}
function Policy-Faults {
    Confirm-Apply
    if ($envInfo.role -notin 'ElevatedAdministrator','SYSTEM') { Pending 'Open an administrator terminal.' }
    $script:diagRoot=[IO.Directory]::CreateTempSubdirectory('WuMgr-Stage10-owner-').FullName
    try {
        Expand-DiagnosticHost $script:diagRoot
        if ($RecoverJournal -ne [guid]::Empty -and $RecoverJournal) {
            Probe '10-recover-marker' {
                $r=Diagnostic $RecoverJournal 'restore';Success $r
                $state=Diagnostic $RecoverJournal 'inspect';Success $state
                Assert ($state.data.configured.type -eq 'Absent' -and $state.data.journal.status -eq 'restored') 'Diagnostic marker was not restored.'
                "Recovered $RecoverJournal."
            }
            return
        }
        foreach ($verb in 'apply','restore') { foreach ($point in 'intent','provider','readback') {
            Probe "10-kill-$verb-$point" {
                $run=[guid]::NewGuid()
                if ($verb -eq 'restore') { Success (Diagnostic $run 'apply') }
                $armed=Diagnostic $run $verb $point -Arm
                $child=$armed.child
                try {
                    $line=$child.StandardOutput.ReadLineAsync()
                    Assert ($line.Wait(30000)) 'Barrier timeout.'
                    $marker=$line.Result | ConvertFrom-Json
                    Evidence "$run-barrier" $marker
                    Assert ($marker.ready -and $marker.id -eq $run -and $marker.pid -eq $child.Id -and $marker.phase -eq $point) 'Wrong barrier or process.'
                    if ($verb -eq 'apply' -and $point -eq 'intent') {
                        $busy=Diagnostic $run 'apply'
                        Evidence 'busy' @{exit=$busy.exitCode;code=$busy.code;run=$run}
                    }
                    $child.Kill();$child.WaitForExit()
                    Evidence "$run-terminated" @{pid=$child.Id;exit=$child.ExitCode;stderr=$armed.err.GetAwaiter().GetResult()}
                } finally {
                    if (!$child.HasExited) { $child.Kill();$child.WaitForExit() }
                    $child.Dispose()
                    try {
                        $mid=Diagnostic $run 'inspect';Success $mid
                        $expected=if ($verb -eq 'apply') { 'writing' } else { 'restoring' }
                        $hasValue=($verb -eq 'apply') -ne ($point -eq 'intent')
                        Assert ($mid.data.journal.steps[0].status -eq $expected) 'Lost write-ahead intent.'
                        Assert ($(if ($hasValue) { $mid.data.configured.data -eq '1' } else { $mid.data.configured.type -eq 'Absent' })) 'Unexpected provider value at barrier.'
                    } finally {
                        $restored=Diagnostic $run 'restore';Success $restored
                        Success (Diagnostic $run 'restore')
                        $final=Diagnostic $run 'inspect';Success $final
                        Assert ($final.data.configured.type -eq 'Absent' -and $final.data.journal.status -eq 'restored') 'Marker or journal not restored.'
                    }
                }
                "Recovered journal $run after real process termination."
            }
        } }
        Probe '10-busy' {
            $path=Join-Path $raw 'busy.json';Assert (Test-Path $path) 'Concurrent observation missing.'
            $b=Get-Content -Raw $path | ConvertFrom-Json; $script:proof.Add('raw/busy.json')
            Assert ($b.exit -eq 6 -and $b.code -eq 'busy') 'Second process acquired the machine lease.'
            "Competing child returned busy, journal $($b.run)."
        }
        Probe '10-sharing' {
            $run=[guid]::NewGuid()
            try { $applied=Diagnostic $run 'apply' 'sharing-before';Success $applied }
            finally { $restored=Diagnostic $run 'restore' 'sharing-after';Success $restored }
            $v=Diagnostic $run 'inspect';Success $v;$step=$v.data.journal.steps[0]
            Assert ($v.data.configured.type -eq 'Absent' -and $step.status -eq 'restored' -and $null -eq $step.hResult -and
                @($step.failures | Where-Object hResult -eq -2147024864).Count -eq 2) 'History/current outcome mismatch.'
            "Two explicitly injected sharing errors recovered on an isolated LocalGPO marker $run."
        }
    } finally { [IO.Directory]::Delete($script:diagRoot,$true) }
}
function Assert-Archive($data) {
    $archive=$data.archive
    Assert ($archive.receipt.offer -ieq $OfferId -and @($archive.verifiedPayloads).Count -gt 0) 'Missing exact receipt.'
    foreach ($p in $archive.verifiedPayloads) {
        $file=Get-Item -LiteralPath (Join-Path $archive.directory $p.fileName)
        Assert ($p.verified -and $p.trustStatus -eq 0 -and $file.Length -eq $p.bytes -and (Get-FileHash -LiteralPath $file.FullName).Hash -eq $p.sha256) 'Original bytes or native trust disagree.'
    }
}
function Export-Leaf([string]$label,[string]$dir) {
    Offer;Confirm-Apply
    if (!$dir) { Pending 'Select an archive directory.' }
    return (Wu $label @('apps','export',$OfferId,'--out',$dir,'--no-network','--yes'))
}
function Check-Native($data) {
    Assert ($data.native.overall -eq 'orcSucceeded' -and $data.native.item -eq 'orcSucceeded' -and
        $data.native.overallHResult -eq 0 -and $data.native.itemHResult -eq 0) 'Native WUA operation/item incomplete.'
}
function Renew-Leaf {
    $script:renewed=$null
    Probe '10-renew' {
        Offer;Confirm-Apply
        $r=Wu 'renew' (@('apps','renew',$OfferId,'--yes')+@($licence | Where-Object { $_ }))
        $i=Item $r; $script:renewed=$i.data
        Check-Native $i.data
        if ($i.data.renewal -in 'new_signed_resource','still_valid_same_expiry','valid_shorter_expiry','unconfirmed') { Pending "Observed $($i.data.renewal). An extended pair is required." }
        Success $i
        $later=@(foreach ($a in $i.data.after) { foreach ($b in $i.data.before) {
            if ($a.resource.pathFingerprint -and $a.resource.pathFingerprint -eq $b.resource.pathFingerprint -and $a.resource.host -eq $b.resource.host -and
                $a.resource.kind -in 'Unknown','BundleCandidate','PackageCandidate','AppxBundle' -and !$a.resource.delta -and
                $a.resource.expires -and $b.resource.expires -and ([datetimeoffset]$a.resource.expires) -gt ([datetimeoffset]$b.resource.expires)) { $a.resource.resource }
        } })
        Assert ($i.data.renewal -eq 'extended_expiry' -and $later.Count) 'Native evidence contradicts renewal classification.'
        "Later P1 on the same resource: $later"
    }
    Probe '10-expired' {
        if (!$script:renewed) { Pending 'No measurable Renew result.' }
        $script:proof.Add('raw/renew.stdout.json')
        $expired=@($script:renewed.before | Where-Object { $_.resource.expires -and ([datetimeoffset]$_.resource.expires) -lt $report.utc -and !$_.resource.delta -and $_.resource.kind -in 'Unknown','BundleCandidate','PackageCandidate','AppxBundle' })
        if (!$expired.Count) { Pending 'No expired payload resource was available at the start.' }
        $fresh=@(foreach ($old in $expired) { $script:renewed.after | Where-Object { $_.resource.host -eq $old.resource.host -and
            $_.resource.pathFingerprint -eq $old.resource.pathFingerprint -and $_.resource.expires -and ([datetimeoffset]$_.resource.expires) -gt [datetimeoffset]::UtcNow } })
        Assert ($fresh.Count -gt 0) 'Expired resource did not become valid.'
        'Same previously expired resource is valid again.'
    }
}
function Prep-Native {
    Probe '10-native-settings' {
        if (Test-Path (Join-Path $Workspace 'settings.v1.json')) { Pending 'Use a fresh isolated workspace.' }
        [void][IO.Directory]::CreateDirectory($Workspace)
        Success (Wu 'lang' @('settings','set','language','fixture','--yes'))
        Success (Wu 'hooks' @('settings','set','hooks','1','--yes'))
        @{schemaVersion=1;entries=@{fixture=@{'section.updates'='Stage10 Updates';'section.history'='Stage10 History'}}} |
            ConvertTo-Json -Depth 6 | Set-Content (Join-Path $Workspace 'translations.v1.json')
        @{schemaVersion=1;entries=@{KB0000001=@{select=$true;color='Red'};KB0000002=@{remove=$true}}} |
            ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Workspace 'kb-rules.v1.json')
        $cache=Join-Path $Workspace "Updates/Accounts/$sid"
        [void][IO.Directory]::CreateDirectory($cache)
        $fixture=@{Version=1;Inventory=@{Offers=@(
            @{Title='Native pending';KB='KB0000001';State=1},
            @{Title='Native installed';KB='KB0000002';State=2});History=@()}}
        $fixture | ConvertTo-Json -Depth 7 | Set-Content (Join-Path $cache 'inventory.v1.json')
        $r=Wu 'cached-rules' @('updates','list','--cached');Success $r
        $i=Wu 'installed-rules' @('installed','list','--cached');Success $i
        Assert (@($r.data | Where-Object { $_.title -eq 'Native pending' -and $_.rule -eq 'Select, Color=Red' }).Count -eq 1) 'Native pending rules missing.'
        Assert (@($i.data | Where-Object { $_.title -eq 'Native installed' -and $_.rule -eq 'Remove' }).Count -eq 1) 'Native remove rule missing.'
        'Fresh JSON settings, cache and KB rules.'
    }
    Probe '10-tools' {
        if ($ctx.context.elevated -or $ctx.context.role -eq 'SYSTEM') { Pending 'Use the non-elevated account.' }
        if (!($rows | Where-Object { $_.id -eq '10-native-settings' -and $_.status -eq 'PASS' })) { Pending 'Prepare the isolated native fixture.' }
        $tools=Join-Path $Workspace 'Tools';$group=Join-Path $tools 'Stage10Echo';[void][IO.Directory]::CreateDirectory($group)
        $defs=@(@{id='Stage10Echo';name='Stage10 Echo';command='%ComSpec% /d /c cd';directory='Tools/Stage10Echo';silent=$true})
        foreach($hook in 'OnStart','OnClose') {
            $marker=if ($hook -eq 'OnStart') {'start.marker'} else {'close.marker'}
            $defs+=@{id="hook/$hook";name=$hook;command="%ComSpec% /d /c echo $hook>>$marker";directory='Tools';silent=$true}
        }
        @{schemaVersion=1;entries=$defs} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Workspace 'tools.v1.json')
        $toolsList=Wu 'tools' @('tools','list');Success $toolsList
        $r=Wu 'tool-cwd' @('tools','run','Stage10Echo','--yes');Success $r
        Assert ($r.data.stdout.Trim() -ieq $group -and $r.context.actorSid -eq $sid) 'Tool working directory or SID differs.'
        Assert (!(Test-Path (Join-Path $tools 'start.marker')) -and !(Test-Path (Join-Path $tools 'close.marker'))) 'CLI improperly ran automatic hooks.'
        "Tools prepared at $tools; actual TUI boundary pending."
    }
}

function Reference-History {
    $searcher=(New-Object -ComObject Microsoft.Update.Session).CreateUpdateSearcher()
    $n=$searcher.GetTotalHistoryCount()
    if ($n -eq 0) { return }
    foreach ($h in $searcher.QueryHistory(0,$n)) {
        if ($null -eq $h.Title) { continue }
        $svc=$null
        $serviceRead='not_reported'
        try {
            $rawService=$h.ServiceID
            if ($rawService) {
                $parsed=[guid]::Empty
                if ([guid]::TryParse($rawService,[ref]$parsed)) { $svc=$parsed.ToString('D');$serviceRead='reported' }
                else { $serviceRead='invalid' }
            }
        } catch { $serviceRead='read_error' }
        [pscustomobject]@{at=[datetimeoffset]([datetime]::SpecifyKind($h.Date,[DateTimeKind]::Utc));unmappedResultCode=[int]$h.UnmappedResultCode;updateId=$h.UpdateIdentity.UpdateID;revision=$h.UpdateIdentity.RevisionNumber;service=$svc;serviceRead=$serviceRead;
            action=@('','Installation','Uninstallation')[[int]$h.Operation];client=$h.ClientApplicationID;resultCode=[int]$h.ResultCode;hResult=[int]$h.HResult}
    }
}
function HKey($h) { "$($h.updateId)/$($h.revision)/$($h.service)/$($h.action)/$($h.client)/$($h.resultCode)/$($h.hResult)/$($h.unmappedResultCode)".ToLowerInvariant() }
function History-Probe {
    Probe '10-history' {
        $ref=@(Reference-History); Evidence 'native-history' $ref
        if (!$ref.Count) { Pending 'Native WUA history empty.' }
        $r=Wu 'history' @('history','list');Success $r
        $native=@($ref | ForEach-Object { HKey $_ } | Sort-Object)
        $product=@($r.data | ForEach-Object { HKey $_.history } | Sort-Object)
        if (Compare-Object $native $product) {
            $again=@(Reference-History | ForEach-Object { HKey $_ } | Sort-Object)
            if (Compare-Object $native $again) { Pending 'Native WUA history changed during comparison.' }
            throw 'Revision/action/client/HRESULT multiset differs from stable native history.'
        }
        Assert (@($r.data.id | Sort-Object -Unique).Count -eq $r.data.Count) 'Duplicate event row ID.'
        "$($ref.Count) entries, compared including multiplicity."
    }
}
function Native-Sources {
    @((New-Object -ComObject Microsoft.Update.ServiceManager).Services | ForEach-Object {
        [pscustomobject]@{id=$_.ServiceID;name=$_.Name;default=$_.IsDefaultAUService;scan=$_.IsScanPackageService}
    })
}
function Source-Probe {
    Probe '10-source' {
        Confirm-Apply
        if (!$SourceId) { Pending 'Select an eligible, initially unregistered service GUID.' }
        $guid=([guid]$SourceId).ToString('D')
        $before=@(Native-Sources);Evidence 'services-before' $before
        if ($guid -in $before.id) { Pending 'Source already registered. Existing registration preserved.' }
        try {
            $r=Wu 'register' @('sources','register',$guid,'--yes');Success $r
            $now=@(Native-Sources);Evidence 'services-registered' $now
            Assert ($guid -in $now.id -and $guid -in $r.data.id) 'Approved service not registered.'
        } finally {
            $current=@(Native-Sources)
            if ($guid -in $current.id) { Success (Wu 'unregister' @('sources','remove',$guid,'--yes')) }
            $after=@(Native-Sources);Evidence 'services-restored' $after
            Assert (!(Compare-Object @($before | ForEach-Object { "$($_.id)/$($_.default)" }) @($after | ForEach-Object { "$($_.id)/$($_.default)" }))) 'Initial source/default state differs after cleanup.'
        }
        "Source $guid round trip."
    }
}
function Cab-Probe {
    Probe '10-cab' {
        Confirm-Apply;Empty-Workspace
        if (!$Cab -or !(Test-Path -LiteralPath $Cab -PathType Leaf)) { Pending 'Supply the existing complete wsusscn2.cab.' }
        $u=Join-Path $Workspace 'Updates';[void][IO.Directory]::CreateDirectory($u)
        Copy-Item -LiteralPath $Cab (Join-Path $u 'wsusscn2.cab')
        $hash=(Get-FileHash -LiteralPath $Cab).Hash.ToLowerInvariant()
        $seen=[Collections.Generic.HashSet[string]]::new()
        $before=@(Native-Sources);Evidence 'cab-before' $before
        $r=Wu 'cab-scan' @('updates','search','--cab') -WhileRunning {
            foreach ($svc in (Native-Sources | Where-Object { $_.scan -and $_.name -like 'Offline Sync Service (WuMgr:*' -and $_.id -notin $before.id })) { [void]$seen.Add($svc.id) }
        }
        Success $r
        $after=@(Native-Sources);Evidence 'cab-lifecycle' @{sha256=$hash;temporary=@($seen);after=$after}
        Assert ($seen.Count -gt 0 -and !@($after | Where-Object { $seen.Contains($_.id) }).Count) 'Temporary scan service lifetime unconfirmed.'
        Assert (!@($r.data | Where-Object { $_.id -notlike "cab-$hash/*" }).Count) 'Foreign CAB identity.'
        $next=Wu 'after-cab-local' @('updates','search','--local','--source','9482f4b4-e343-43b6-b170-9a65bc822c77');Success $next
        Assert (!@($next.data | Where-Object { $_.id -like 'cab-*' }).Count) 'CAB identity survived switch.'
        "Completed CAB $hash with $($r.data.Count) offers; saw registration and cleanup."
    }
}
function Schedule-Probe {
    $scenario = if ($ObserveNotice) { '10-notice' } else { '10-schedule' }
    Probe $scenario {
        Confirm-Apply;Empty-Workspace
        if ($ctx.context.elevated -or $ctx.context.role -eq 'SYSTEM') { Pending 'Use a signed-in non-elevated account.' }
        $task="WuMgr Check $sid"
        $folder=(New-Object -ComObject Schedule.Service);$folder.Connect();$root=$folder.GetFolder('\')
        if (@($root.GetTasks(1) | Where-Object Name -eq $task).Count) { Pending 'Existing owner task left intact.' }
        Success (Wu 'idle' @('settings','set','idle-minutes','0','--yes'))
        $notifyValue=if ($Notify -eq 'on') { '1' } else { '0' }
        Success (Wu 'notify' @('settings','set','notify',$notifyValue,'--yes'))
        $armed=$false
        try {
            Success (Wu 'schedule' @('jobs','schedule','daily','--yes'));$armed=$true
            $xml=$root.GetTask($task).Xml;Evidence 'task-definition' $xml
            Assert ($xml -match [regex]::Escape($Workspace) -and $xml -match 'wumgr-jobs\.exe' -and $xml -match 'jobs check' -and $xml -notmatch 'HighestAvailable') 'Unexpected scheduled action or token.'
            $deadline=[datetime]::UtcNow.AddSeconds($TimeoutSeconds)
            do {
                $jobsDir=Join-Path $Workspace 'Jobs'
                $files=if (Test-Path $jobsDir) { @(Get-ChildItem -LiteralPath $jobsDir -Filter '*.json') }
                if ($files) { break };Start-Sleep -Seconds 3
            } while ([datetime]::UtcNow -lt $deadline)
            Assert $files 'No natural scheduler result by timeout.'
            $file=@($files | Sort-Object LastWriteTimeUtc -Descending)[0]
            do {
                $job=Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
                if ($job.notification.status -ne 'attempted') { break }
                Start-Sleep -Milliseconds 250
            } while ([datetime]::UtcNow -lt $deadline)
            Evidence 'scheduled-job' $job
            $list=Wu 'jobs-after' @('jobs','list');Success $list
            Assert ($job.exitCode -eq 0 -and $file.BaseName -in $list.data.id) 'Job result missing or scan failed.'
            Assert ($job.notification.status -in 'skipped','submitted','failed') 'Notification outcome was not recorded.'
            if ($Notify -eq 'off' -or $job.pending -eq 0) {
                Assert ($job.notification.status -eq 'skipped') 'Disabled notifications or zero pending must skip.'
                if ($ObserveNotice) { Pending 'Skip recorded. Visible-toast case requires enabled notification and pending>0.' }
            }
            if ($ObserveNotice) {
                Evidence 'wpn-services' @(Get-Service -Name WpnService,WpnUserService* -ErrorAction SilentlyContinue | Select-Object Name,Status,StartType)
                if ($job.notification.status -eq 'failed' -and $job.notification.phase -eq 'Setting' -and !$job.notification.hResult) {
                    Pending "Windows notification setting: $($job.notification.reason)."
                }
                Assert ($job.notification.status -eq 'submitted') "Native toast phase $($job.notification.phase): $($job.notification.reason) $($job.notification.hResult)"
                $visible=Read-Host 'Was the WuMgr toast visible on this desktop? yes / no / pending'
                $opened=if ($visible -eq 'yes') { Read-Host 'Click the toast. Did Jobs open in the expected workspace? yes / no / pending' }
                $where=Join-Path $Workspace "Jobs/Activations/$($job.notification.activationId).json"
                $activation=if (Test-Path -LiteralPath $where) { Get-Content -Raw -LiteralPath $where | ConvertFrom-Json }
                Evidence 'owner-desktop' @{visible=$visible;jobsOpened=$opened;receipt=$activation;workspace=$Workspace}
                if ($visible -eq 'no' -or $opened -eq 'no') { throw 'Owner observed a missing toast or incorrect activation.' }
                if ($visible -ne 'yes' -or $opened -ne 'yes') { Pending 'Desktop observation incomplete.' }
                Assert ($activation.phase -eq 'protocol_received' -and ([guid]$activation.activationId).ToString('N') -eq $job.notification.activationId) 'Matching protocol receipt missing.'
            }
            "Natural task result $($file.BaseName), pending=$($job.pending)."
        } finally {
            if ($armed -or @($root.GetTasks(1) | Where-Object Name -eq $task).Count) {
                $ours=$root.GetTask($task)
                Assert ($ours.Xml -match [regex]::Escape($Workspace)) 'Task replaced externally. Preserving it.'
                Success (Wu 'clear-schedule' @('jobs','clear','--yes'))
            }
        }
    }
}
function Invoke-DefenderInstallEvidence($target,$identity,$opts,$switches) {
    $before=Get-DefenderObservation { Get-Signatures }
    Evidence 'defender-before' $before
    Assert ($before.status -eq 'ok' -and $before.value.AntiVirus -and $before.value.AntiSpyware) 'Cannot measure both initial signatures.'

    if ([version]$before.value.AntiVirus -ge $target -or [version]$before.value.AntiSpyware -ge $target) { Pending 'No newer signature offer for both AV and AS.' }
    $started=[datetimeoffset]::UtcNow
    $install=Get-DefenderObservation { Wu 'classic-install' (@('install',$OfferId)+$switches) }
    $ended=[datetimeoffset]::UtcNow
    Evidence 'defender-window' @{from=$started;processReturned=$ended;target=$target.ToString();offer=$OfferId;phase=$Phase}
    Evidence 'defender-installer-result' $install
    $immediate=Get-DefenderObservation { Get-Signatures }
    Evidence 'defender-after-immediate' $immediate
    $eventRead=Get-DefenderObservation { Wait-DefenderEvents $target $before.value $started $ended }
    Evidence 'defender-events' $eventRead
    $after=Get-DefenderObservation { Get-Signatures }
    Evidence 'defender-after' $after
    $history=Get-DefenderObservation {
        Reference-History | Where-Object { $_.updateId -eq $identity[1] -and $_.revision -eq [int]$identity[2] }
    }
    Evidence 'classic-reference' $history
    $rescan=Get-DefenderObservation { Wu 'classic-rescan' (@('updates','search','--local')+$opts) }
    Evidence 'defender-rescan' $rescan
    $pending=Get-DefenderObservation { Wu 'pending-after' @('updates','list','--cached') }
    Evidence 'defender-pending' $pending

    foreach ($read in $install,$rescan,$pending) {
        Assert ($read.status -eq 'ok') "CLI evidence could not be collected: $($read.error)"
        Success $read.value
    }
    $items=@($install.value.data.items | Where-Object {
        $_.identity.updateId -eq $identity[1] -and $_.identity.revision -eq [int]$identity[2] -and
        $_.identity.service -eq $identity[0] -and $_.status -eq 'Succeeded'
    })
    Assert ($items.Count -eq 1) 'Missing successful exact installer item.'
    if ($Phase -eq 'ManualClassic') {
        Assert ($null -ne $items[0].exitCode -and $items[0].exitCode -eq 0) 'Missing EXE exit 0.'
    } else {
        Assert ($null -ne $items[0].hResult -and $items[0].hResult -eq 0) 'Missing exact successful WUA item with HRESULT 0.'
        Assert ($history.status -eq 'ok') "Cannot read WUA history: $($history.error)"
        $correlated=Measure-DefenderHistory $history.value $identity $started $ended
        Evidence 'defender-history-correlation' $correlated
        Assert $correlated.matched "Exact successful WuMgr WUA history missing or conflicting ($($correlated.serviceEvidence))."
    }
    Assert ($after.status -eq 'ok') "Cannot read final signatures: $($after.error)"
    Assert ($eventRead.status -eq 'ok' -and $eventRead.value.state -eq 'matched') "Event 2000 collection: $($eventRead.value.state) $($eventRead.error). See defender-events.json."
    $events=@($eventRead.value.records | ForEach-Object { $_.event })
    Assert (Test-DefenderEvidence $target $before.value $after.value $events $started $ended ($OfferId -in $pending.value.data.id)) 'No independent exact AV/AS transition or revision remains pending.'
    "Defender signatures advanced to $target. Exact installer, rescan and Event 2000 verified."
}

function Classic-Probe {
    $label=if ($Phase -eq 'ManualClassic') { '10-classic-manual' } else { '10-classic-install' }
    Probe $label {
        Offer;Confirm-Apply
        $k=$OfferId.Split('/')
        Assert ($k.Length -eq 5 -and $k[0] -ne '855e8a7c-ecb4-4ca3-b045-1dfa50104289') 'Select a classic exact offer ID.'
        $opts=@('--source',$k[0]); if ($k[3] -ne 'Default') { $opts+=@('--scope',$k[3]) }
        $area='updates'
        $scan=Wu 'classic-before' (@('updates','search','--local')+$opts);Success $scan
        $initial=Wu 'eligible' @($area,'list','--cached');Success $initial
        if ($OfferId -notin $initial.data.id) {
            $initial=Wu 'eligible-drivers' @('drivers','list','--cached');Success $initial
        }
        if ($OfferId -notin $initial.data.id) { Pending 'No eligible exact revision in this scope.' }
        if (@($initial.data | Where-Object { $_.id -eq $OfferId -and $_.state -eq 'Pending' }).Count -ne 1) { Pending 'Selected update is not pending.' }
        $switches=@('--yes')+@($licence | Where-Object { $_ })
        if ($Phase -eq 'ManualClassic') { $switches+=@('--manual') }
        Success (Wu 'classic-download' (@('download',$OfferId)+$switches))
        $op='install'
        $target=Get-DefenderTarget ($initial.data | Where-Object id -eq $OfferId | Select-Object -First 1)
        if ($target) { return (Invoke-DefenderInstallEvidence $target $k $opts $switches) }
        $r=Wu "classic-$op" (@($op,$OfferId)+$switches);Success $r
        $after=Wu 'classic-rescan' (@('updates','search','--local')+$opts);Success $after
        $ref=@(Reference-History | Where-Object { $_.updateId -eq $k[1] -and $_.revision -eq [int]$k[2] })
        Evidence 'classic-reference' $ref
        $installed=Wu 'installed-after' @('installed','list','--cached');Success $installed
        if ($r.rebootRequired -and ($OfferId -notin $installed.data.id)) { Pending 'Reboot requested; record a later independent installed-state check.' }
        Assert ($OfferId -in $installed.data.id) 'Installed-state transition missing.'
        "$op exact revision $OfferId; reboot=$($r.rebootRequired)"
    }
}
function Observe-Auto {
    Probe '10-effect' {
        if (!$ControlFamily -or $ControlFamily -eq $Family) { Pending 'Set a distinct control family.' }
        foreach ($pf in $Family,$ControlFamily) {
            $r=Wu "registrations-$pf" @('apps','registered','--filter',$pf);Success $r
            $s=Wu "offers-$pf" @('apps','search','--pfn',$pf,'--local');Success $s
            $p=Wu "csp-$pf" @('policies','get','pfn','--pfn',$pf)
        }
        $g=Wu 'store-policy' @('policies','get','store');Success $g
        foreach ($log in 'Microsoft-Windows-AppXDeploymentServer/Operational','Microsoft-Windows-WindowsUpdateClient/Operational') {
            $name=$log.Split('/')[0];$events=@()
            try { $events=@(Get-WinEvent -FilterHashtable @{LogName=$log;StartTime=$Since.LocalDateTime} -ErrorAction Stop |
                Where-Object { $_.Message -match [regex]::Escape($Family.Split('_')[0]) -or $_.Message -match [regex]::Escape($ControlFamily.Split('_')[0]) -or $_.ToXml() -match '855e8a7c-ecb4-4ca3-b045-1dfa50104289' } |
                ForEach-Object { Redact $_.ToXml() }) }
            catch { Evidence "event-status-$name" $_.Exception.Message }
            Evidence "$Window-$Capture-$name" $events
        }
        Pending "Captured $Window/$Capture. Evaluate all six comparable windows, observed automatic origin, target/control and SYSTEM CSP journals together."
    }
}

function Missing-Frameworks([string]$path) {
    # For an unambiguous negative control use a single signed main package. The positive case also accepts bundles.
    $zip=[IO.Compression.ZipFile]::OpenRead($path)
    try {
        $entry=$zip.GetEntry('AppxManifest.xml')
        if (!$entry) { Pending 'Use a standalone signed main package for native dependency attribution.' }
        $stream=$entry.Open()
        try { $xml=[xml]::new();$xml.XmlResolver=$null;$xml.Load($stream) } finally { $stream.Dispose() }
        $arch=$xml.DocumentElement.Identity.ProcessorArchitecture
        foreach ($d in $xml.SelectNodes("//*[local-name()='Dependencies']/*[local-name()='PackageDependency']")) {
            $registered=@(Get-AppxPackage -Name $d.Name -PackageTypeFilter Framework -ErrorAction Stop |
                Where-Object { $_.Publisher -eq $d.Publisher -and (!$d.MinVersion -or $_.Version -ge [version]$d.MinVersion) -and
                    (!$arch -or $arch -eq 'neutral' -or $_.Architecture -in $arch,'Neutral') })
            if (!$registered.Count) { [pscustomobject]@{name=$d.Name;publisher=$d.Publisher;minVersion=$d.MinVersion;architecture=$arch} }
        }
    } finally { $zip.Dispose() }
}
function Measure-HostInput {
    Probe 'fix07-host-input' {
        if (!$HostLabel) { $HostLabel=$terminalKind }
        Evidence 'host-input-environment' @{host=$terminalKind;ownerLabel=$HostLabel;consoleWindowVisible=$visibleConsole;wtSessionPresent=[bool]$env:WT_SESSION}
        $tmp=Join-Path ([IO.Path]::GetTempPath()) ('WuMgrHostInput-'+[guid]::NewGuid().ToString('N'))
        [void][IO.Directory]::CreateDirectory($tmp)
        try {
            Expand-DiagnosticHost $tmp
            $psi=[Diagnostics.ProcessStartInfo]::new((Join-Path $tmp 'WuMgr.Tests.exe'))
            $psi.UseShellExecute=$false
            foreach ($arg in '--owner-stage10-host-input',$raw,(Join-Path $Workspace ('HostInput-'+[guid]::NewGuid().ToString('N')))) {
                $psi.ArgumentList.Add($arg)
            }
            if (!$MouseRange) { $psi.ArgumentList.Add('--keyboard-only') }
            Write-Host 'At the console prompts test F2, F3 and Ctrl+F3. In Overview press F2, Esc, F3 twice, Ctrl+F3, Esc if a chooser opened, then F10.'
            if ($MouseRange) { Write-Host 'Also use the mouse prompts and test Click, Shift+click and Ctrl+Shift+click before F10.' }
            $child=[Diagnostics.Process]::Start($psi)
            try { $child.WaitForExit();$exit=$child.ExitCode } finally { $child.Dispose() }
            $file=Join-Path $raw 'host-input.jsonl'
            if (Test-Path -LiteralPath $file) { $script:proof.Add('raw/host-input.jsonl') }
            Assert ($exit -eq 0) "Interactive diagnostic exited with $exit. Preserve partial trace."
            $trace=@(Get-Content -LiteralPath $file | ForEach-Object { $_ | ConvertFrom-Json })
            $confirmed=Read-Host 'Did you press all requested keys during the console prompts and then on the main Overview table? yes / no'
            $directions=@($trace | Where-Object layer -eq 'f3-rendered' | ForEach-Object { $_.value })
            $opened=@($trace | Where-Object { $_.layer -eq 'sort-chooser' -and $_.value -eq 'opened' }).Count
            $keys=[ordered]@{}
            foreach ($layer in 'console-vk','console-vt','swallowed-sequence','driver-key','app-key','manager-main','manager-table') {
                $keys[$layer]=@($trace | Where-Object layer -eq $layer | ForEach-Object { $_.value })
            }
            Evidence 'host-input-summary' @{ownerConfirmed=$confirmed;layers=$keys;sorts=$directions;chooserOpened=$opened}
            $assessment=Get-SortObservation $trace $confirmed
            if ($assessment -eq 'PENDING_MANUAL_VALIDATION') { Pending 'Incomplete native or TUI control. See host-input.jsonl.' }
            Assert ($assessment -eq 'PASS') 'Missing same-field F3 reversal or Ctrl+F3 chooser.'
            "Owner confirmed both reversals and chooser on $hostLabel. See the separate native and TUI samples."
        } finally { [IO.Directory]::Delete($tmp,$true) }
    }
    if (!$MouseRange) { return }
    Probe 'fix17-host-input' {
        $file=Join-Path $raw 'host-input.jsonl'
        if (!(Test-Path -LiteralPath $file)) { Pending 'No trace from this foreground session.' }
        $trace=@(Get-Content -LiteralPath $file | ForEach-Object { $_ | ConvertFrom-Json })
        $script:proof.Add('raw/host-input.jsonl')
        $visible=Read-Host 'Did the selected rows visibly replace and extend the range for Shift+click and Ctrl+Shift+click? yes / no / pending'
        if ($visible -eq 'pending') { Pending 'Gestures not observed.' }
        Assert ($visible -eq 'yes' -and 'replace' -in @($trace | Where-Object layer -eq 'table-range' | ForEach-Object value) -and
            'add' -in @($trace | Where-Object layer -eq 'table-range' | ForEach-Object value)) 'Range dispatch or visible selection missing.'
        'Both native modifier gestures selected the expected rows.'
    }

}

function Measure-Notice {
    Probe "fix13-$($NoticeCase.ToLowerInvariant())" {
        Confirm-Apply
        if ($envInfo.role -ne 'StandardUser') { Pending 'Use an interactive standard user profile reserved for this measurement.' }
        $app=Join-Path $kit 'app'
        $exe=Join-Path $app 'wumgr.exe'
        $registered=Get-ItemProperty 'HKCU:\Software\Classes\wumgr-jobs' -ErrorAction SilentlyContinue
        if ($registered -and ($registered.Application -ne $exe -or $registered.Workspace -ne $Workspace)) {
            Pending 'This profile already has a different WuMgr registration.'
        }
        $created=[Collections.Generic.List[string]]::new()
        try {
            # Run the diagnostic beside the certified activation target; never replace an existing file.
            foreach ($f in (Get-Content -Raw (Join-Path $kit 'diagnostics/layout.json') | ConvertFrom-Json)) {
                $name="$($f.from)/$($f.name)";$source=Join-Path $kit $name
                Assert ((Get-FileHash -LiteralPath $source).Hash -eq $m.files[$name]) "Diagnostic dependency $name"
                if ($f.from -eq 'app') { continue }
                $dest=Join-Path $app $f.name
                if (Test-Path -LiteralPath $dest) { Assert ((Get-FileHash $dest).Hash -eq $m.files[$name]) "Conflicting file $dest";continue }
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
                [IO.File]::Copy($source,$dest);$created.Add($dest)
            }
            $json=& (Join-Path $app 'WuMgr.Tests.exe') --owner-stage10-notice $Workspace --confirmed
            $exit=$LASTEXITCODE
            $notice=$json | ConvertFrom-Json
            Evidence 'notice' @{diagnosticPending=1;exit=$exit;notification=$notice}
        } finally { foreach ($path in $created) { [IO.File]::Delete($path) } }
        $setting=@($notice.phases | Where-Object name -ceq Setting)
        Assert ($setting.Count -eq 1) 'Missing unique Setting observation.'
        if ($NoticeCase -eq 'Disabled') {
            if ($setting[0].detail -notlike 'Disabled*') { Pending "Explicit Disabled setting unavailable: $($setting[0].detail)" }
            Assert ($exit -eq 1 -and $notice.status -eq 'failed' -and $setting[0].outcome -eq 'completed' -and
                !($notice.phases | Where-Object name -in 'toast.create','Show')) 'Disabled path must stop before creating a toast.'
            return 'Explicitly disabled by Windows. Zero Show calls.'
        }
        if ($NoticeCase -eq 'First' -and $setting[0].outcome -eq 'completed' -and $setting[0].detail -eq 'Enabled') { Pending 'Already warm. Fresh-handler prerequisite absent.' }
        $bootstrap=$setting[0].outcome -eq 'recoverable' -and $setting[0].hResult -eq '0x80070490'
        $warm=$setting[0].outcome -eq 'completed' -and $setting[0].detail -eq 'Enabled'
        Assert (($NoticeCase -eq 'First' -and $bootstrap) -or ($NoticeCase -eq 'Warm' -and $warm)) 'Unexpected Setting result for this case.'
        Assert ($exit -eq 0 -and $notice.status -eq 'submitted' -and @($notice.phases | Where-Object { $_.name -eq 'Show' -and $_.outcome -eq 'completed' }).Count -eq 1) 'Missing successful single submission.'
        $visible=Read-Host 'Did you see the toast? yes / no / pending'
        $opened=if ($visible -eq 'yes') { Read-Host 'Click the toast. Did Jobs open in this workspace? yes / no / pending' }
        $id=[guid]$notice.activationId;$path=Join-Path $Workspace ("Jobs/Activations/"+$id.ToString('N')+".json")
        $receipt=if (Test-Path -LiteralPath $path) { Get-Content -Raw $path | ConvertFrom-Json }
        Evidence 'notice-delivery' @{visible=$visible;opened=$opened;receipt=$receipt;workspace=$Workspace}
        if ($visible -eq 'no' -or $opened -eq 'no') { throw 'Observed delivery or activation failure.' }
        if ($visible -ne 'yes' -or $opened -ne 'yes') { Pending 'Owner delivery observation incomplete.' }
        Assert ($receipt.phase -eq 'protocol_received' -and [guid]$receipt.activationId -eq $id) 'Matching activation receipt missing.'
        "Owner confirmed $NoticeCase delivery and matching workspace activation."
    }
}

function Invoke-OwnerPhase {
    switch ($Phase) {
        'Plan' { Write-Host "Selected retests in observations.csv. Conditions and historical results are in RETEST.md." }
        'Contracts' {
            Probe '10-cli' {
                $base=Wu 'before' @('settings','get','group');Success $base
                $value=$base.data.row.state -eq '0' ? '1' : '0'
                $bad=Wu 'syntax' @('unknown-stage10-command');Assert ($bad.exitCode -eq 2) 'Wrong syntax exit.'
                $plan=Wu 'preview' @('settings','set','group',$value,'--dry-run');Success $plan
                $denied=Wu 'unconfirmed' @('settings','set','group',$value);Assert ($denied.exitCode -eq 2 -and $denied.code -eq 'confirmation_required') 'Unexpected unconfirmed mutation.'
                $after=Wu 'unchanged' @('settings','get','group');Success $after
                Assert ($base.data.row.state -ceq $after.data.row.state) 'Dry-run or unconfirmed change persisted.'
                'Independent process exit, strict JSON parse, separated stderr, unchanged setting.'
            }
            Probe '10-account' {
                $other=if ($sid -eq 'S-1-5-18') { 'S-1-5-19' } else { 'S-1-5-18' }
                $r=Wu 'guard' @('apps','registered','--expect-user',$other) -NoGuard
                Assert ($r.exitCode -eq 3 -and $r.code -eq 'context_mismatch') 'Cross-SID guard mismatch.'
                $script:proof.Add('raw/identity.stdout.json')
                "Actual token $($envInfo.role), $sid rejected $other."
            }
        }
        'CatalogCompare' { Compare-DCAT }
        'PowerRoles' {
            Probe 'fix15-power-roles' {
                $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
                try {
                    $principal=[Security.Principal.WindowsPrincipal]::new($identity)
                    $admin=$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
                    $power=$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::PowerUser)
                } finally { $identity.Dispose() }
                $rawGroups=@(& "$env:SystemRoot/System32/whoami.exe" /groups /fo csv /nh)
                Assert ($LASTEXITCODE -eq 0) 'whoami /groups failed.'
                $groups=@($rawGroups | ConvertFrom-Csv -Header Name,Type,Sid,Attributes)
                $p=$groups | Where-Object Sid -eq 'S-1-5-32-547'
                Evidence 'reference-groups' @{groups=$groups;activeAdministrator=$admin;activePowerUser=$power}
                $script:proof.Add('raw/identity.stdout.json')
                if (!$p -or $admin -or $ctx.context.elevationType -notin 'Limited','Full') { Pending 'Use the existing Power Users account with its Limited or Full token.' }
                Assert ($ctx.context.administrator -eq $admin -and $ctx.context.powerUser -eq $power) 'Effective group flags disagree.'
                if ($ctx.context.elevationType -eq 'Full') {
                    Assert ($power -and $ctx.context.role -eq 'ElevatedPowerUser' -and $ctx.context.powerUserMembership -eq 'Enabled') 'Full Power Users role mismatch.'
                } else {
                    if ($p.Attributes -notmatch '(?i)deny.only') { Pending 'Record the localized whoami group attributes and confirm deny-only independently.' }
                    Assert (!$power -and $ctx.context.role -eq 'FilteredPowerUser' -and $ctx.context.powerUserMembership -eq 'DenyOnly') 'Limited Power Users role mismatch.'
                }
                "Matched the $($ctx.context.elevationType) token, role $($ctx.context.role) and active flags."
            }
        }
        'History' { History-Probe }
        'Sources' { Source-Probe }
        'Cab' { Cab-Probe }
        'NativeSettings' { Prep-Native }
        'StorageRead' {
            Probe 'fix09-storage-read' {
                $r=Wu 'storage-read' @('policies','get','reserved-storage')
                $v=Wu 'volume' @('diagnostics');Evidence 'independent-volume' (Volume $env:SystemDrive)
                $ref=& "$env:SystemRoot/System32/dism.exe" /English /Online /Get-ReservedStorageState 2>&1
                $referenceExit=$LASTEXITCODE;Evidence 'dism-reference' @{exit=$referenceExit;lines=@($ref | ForEach-Object ToString)}
                if ($r.exitCode -ne 0) { Assert ($r.code -in 'access_denied','not_supported','provider_unavailable','native_error','error') 'Unexpected status.'; Pending "DISM read unavailable: $($r.code); reference exit $referenceExit." }
                if ($referenceExit -ne 0) { Pending "Independent DISM exit $referenceExit." }
                $state=$r.data.entries[0].configured.value.data
                Assert ($state -in 'enabled','disabled' -and ($ref -join ' ') -match "reserved storage is $state") 'DISM comparison differs.'
                Success $v;Assert (($v.data | Where-Object id -eq 'system-volume').state -eq $systemDrive.DriveFormat) 'System file system differs.'
                "Reserved storage $state."
            }
        }
        'ExportAccess' {
            Probe 'fix15-export-access' {
                Offer
                $path=Join-Path $out 'plan-only'
                $r=Wu 'copy-preflight' @('apps','export',$OfferId,'--out',$path,'--dry-run')
                $owner=$OfferId.Split('/')[4]
                if ($owner -ne $sid) { Assert ($r.code -eq 'context_mismatch') 'Cross-account plan accepted.' }
                elseif ($ctx.context.administrator -or $ctx.context.powerUser -or $ctx.context.role -eq 'SYSTEM') { Success $r }
                else { Assert ($r.exitCode -eq 3 -and $r.code -eq 'elevation_required') 'Unprivileged export plan accepted.' }
                Assert (!(Test-Path $path)) 'Dry-run created an export directory.'
                "Effective role $($ctx.context.role) preflight $($r.code)."
            }
        }
        'InstallerPaths' {
            Probe 'fix14-installer-paths' {
                $tmp=[IO.Directory]::CreateTempSubdirectory('WuMgr-Stage10-path-').FullName
                try {
                    Expand-DiagnosticHost $tmp
                    $result=& (Join-Path $tmp 'WuMgr.Tests.exe') --owner-stage10-installer-paths
                    Assert ($LASTEXITCODE -eq 0) 'Long-path reference process failed.'
                    $paths=@($result | ConvertFrom-Json);Evidence 'same-executable' $paths
                    Assert ($paths.Count -eq 2 -and $paths[0].pathLength -lt 260 -and $paths[1].pathLength -gt 260 -and
                        $paths[0].sha256 -eq $paths[1].sha256 -and @($paths | Where-Object exit -ne 0).Count -eq 0) 'Paths, bytes or process result differ.'
                    'Identical trusted bytes launched at two path lengths.'
                } finally { [IO.Directory]::Delete($tmp,$true) }
            }
        }
        'Notice' { Measure-Notice }
        'CatalogUpdates' { Measure-CatalogUpdates }
        'CatalogVariants' { Measure-CatalogUpdates }
        'VariantAfter' { Measure-VariantAfter }
        'DeferredStatus' { Measure-DeferredStatus }
        'BindingControl' { Measure-BindingControl }
        'AttemptHistory' { Measure-AttemptHistory }
        'CatalogPrepare' { Measure-InstallRoot }
        'CatalogInstallRoot' { Measure-InstallRoot -Install }
        'Interaction' { Measure-Interaction }
        'CbsAfter' { Measure-CbsRestart }
        'HostInput' { Measure-HostInput }
        'Scheduler' { Schedule-Probe }
        'PolicyFault' { if (!$Apply -or $envInfo.role -notin 'ElevatedAdministrator','SYSTEM') { Write-Host 'PolicyFault requires -Apply and administrator.' } else { Policy-Faults } }
        'Interactive' { Write-Host 'Follow MANUAL.md, edit observations.csv and return the edited file with evidence.' }
        'Observe' { Observe-Auto }
        { $_ -in 'Classic','ManualClassic' } { Classic-Probe }
        'Uninstall' {
            Probe '10-uninstall' {
                $catalog=Wu 'cbs-inventory' @('cbs','list')
                Success $catalog
                $selection=Select-CbsTarget $catalog.data $CbsIdentity $CbsKb
                if (!$selection.target) { Pending $selection.reason }
                $target=$selection.target
                $CbsIdentity=$target.identity
                Evidence 'cbs-target' $target
                if ($target.eligibility -ne 'candidate') {
                    if ($target.family -eq 'LCU' -and $target.state -eq 'Installed' -and $target.eligibility -in 'unconfirmed','metadata_conflict') {
                        $guard=Wu 'cbs-refusal' @('cbs','remove',$CbsIdentity,'--dry-run')
                        throw "Requested current LCU could not be qualified: $($target.eligibility), $($guard.code)."
                    }
                    Pending "Selected target reports $($target.eligibility), $($target.problem)."
                }
                $before=Get-WindowsPackage -Online -PackageName $CbsIdentity -ErrorAction Stop
                Evidence 'cbs-reference-before' ($before | Select-Object PackageName,PackageState,ReleaseType)
                Assert ([string]$before.PackageState -eq 'Installed') 'Independent package state differs.'
                $plan=Wu 'cbs-plan' @('cbs','remove',$CbsIdentity,'--dry-run')
                Success $plan
                Assert ($plan.data.before.identity -ceq $CbsIdentity) 'Plan identity mismatch.'
                Confirm-Apply
                $r=Wu 'cbs-remove' @('cbs','remove',$CbsIdentity,'--yes')
                $receipt=Join-Path $raw 'cbs-remove.stdout.json'
                $receiptStamp=@{source=$m.source;identity=$CbsIdentity;sha256=(Get-FileHash -LiteralPath $receipt).Hash;
                    bootUtc=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime.ToUniversalTime().ToString('o');
                    capturedUtc=[datetimeoffset]::UtcNow.ToString('o');actorSid=$sid;windowsBuild=$envInfo.windowsBuild}
                Evidence 'cbs-remove-binding' $receiptStamp
                if ($r.exitCode -ne 0 -and !$r.data.servicingResult) { Success $r }
                $all=Get-WindowsPackage -Online -ErrorAction Stop
                $after=@($all | Where-Object PackageName -ceq $CbsIdentity)
                Evidence 'cbs-reference-after' @($after | Select-Object PackageName,PackageState)
                if ($r.exitCode -ne 0) { throw "Servicing $($r.data.servicingResult.code), WUA refresh $($r.data.wuaLocalRefresh.code), combined $($r.code). Independent CBS evidence saved." }
                if ($r.rebootRequired) { Pending 'Servicing accepted and requires reboot. Record a read-only post-restart CBS inventory and independent reference.' }
                Assert (!$after.Count -or [string]$after[0].PackageState -in 'NotPresent','Removed','Superseded') 'Target still active.'
                "CBS removed the selected identity. Keep both independent reads."
            }
        }
        'Transfer' {
            Probe '10-ordinary' {
                Offer;Confirm-Apply
                $r=Wu 'ordinary' (@('apps','download',$OfferId,'--yes')+@($licence | Where-Object { $_ }))
                $data=Native-Item $r;Check-Native $data
                Assert ($data.forced -eq $false -and $data.cachedAfter -eq $true) 'Normal download was forced or cache completion absent.'
                if ($data.cachedBefore) { Pending 'Ordinary native call succeeded on already-cached content. A transfer from uncached state remains open.' }
                "cached $($data.cachedBefore) -> $($data.cachedAfter); no install requested."
            }
        }
        'Renew' { Renew-Leaf }
        'R1' {
            Probe 'r1-live-optional' {
                $key="855e8a7c-ecb4-4ca3-b045-1dfa50104289/cff62ecb-d462-49e8-b855-731da2cd6b0b/1/CurrentUserOnly/$sid"
                $r=Wu 'r1-resources' @('apps','urls',$key);$i=Item $r;$v=$i.data
                if ($i.code -eq 'partial' -and !$v.resources.Count -and @($v.issues | Where-Object component -eq 'DownloadContents').Count) {
                    Pending 'WUA supplied no resource metadata; raw provider issue retained.'
                }
                Success $i
                if (!$v.resources.Count) { Pending 'Exact revision resolved; WUA supplied no DownloadContents.' }
                $payload=@($v.resources | Where-Object { $_.resource.resource -eq 'b2b26bce-e375-489a-81dd-76bfd58c0357' })
                $map=@($v.resources | Where-Object { $_.resource.resource -eq '98a10cef-19fe-4791-b9d0-55a7b3937903' })
                if (!$payload.Count -or !$map.Count) { Pending 'WUA did not expose both reference resources.' }
                Assert ($payload[0].resource.kind -eq 'AppxBundle' -and $map[0].resource.kind -eq 'WUBlockMap') 'Exposed R1 resource misclassified.'
                Assert (!@($v.resources | Where-Object url).Count) 'Signed URL was exposed.'
                'Matched both resources on the exact reference revision.'
            }
        }
        'Export' {
            $script:copyData=$null
            Probe '10-cache-probe' {
                $r=Export-Leaf 'cache-copy' $ArchiveDirectory;$i=Item $r;$d=$i.data;$script:copyData=$i
                Assert ($d.offer.updateId -eq $OfferId.Split('/')[1] -and $d.offer.revision -eq [int]$OfferId.Split('/')[2] -and
                    $d.offer.userSid -eq $sid -and $d.role -eq $envInfo.role -and $null -ne $d.volume) 'Missing revision/context/destination evidence.'
                Assert ($d.phase -in 'archive.published','IUpdate.CopyFromCache','destination.prepare' -and
                    $d.destinationWriteProbe -eq ($d.phase -ne 'destination.prepare')) 'Destination and native phase conflated.'
                "phase=$($d.phase) HRESULT=$($d.hResult) installed=$($d.installedBefore) cached=$($d.cachedBefore) fs=$($d.volume.fileSystem) writable=$($d.destinationWriteProbe)"
            }
            Probe '10-export' {
                if (!$script:copyData) { Pending 'No transfer attempted for an available leaf. See 10-cache-probe.' }
                $script:proof.Add('raw/cache-copy.stdout.json')
                Success $script:copyData;Assert-Archive $script:copyData.data
                "Verified content directory $($script:copyData.data.archive.directory)."
            }
        }
        'Archive' {
            $script:reusable=$null
            Probe '10-reuse' {
                Offer;Confirm-Apply
                if (!$ArchiveDirectory) { Pending 'Select the root of the previous verified export.' }
                $k=$OfferId.Split('/')
                $revdir=Join-Path $ArchiveDirectory "$($k[3])/$sid/$($k[1]).r$($k[2])"
                $receipts=if (Test-Path -LiteralPath $revdir) { @(Get-ChildItem -LiteralPath $revdir -Filter 'archive.v1.json' -File -Recurse) }
                if (@($receipts | Where-Object { $_ }).Count -ne 1) { Pending 'An existing verified exact-revision receipt is required.' }
                $receiptPath=@($receipts)[0].FullName;$receiptHash=(Get-FileHash -LiteralPath $receiptPath).Hash
                $r=Export-Leaf 'reuse' $ArchiveDirectory;$v=Native-Item $r;Assert-Archive $v
                Assert ($v.archive.reused -and (Get-FileHash -LiteralPath $receiptPath).Hash -eq $receiptHash) 'Receipt was replaced or reuse missing.'
                $script:reusable=$v.archive
                "Receipt $receiptHash and payload bytes rechecked."
            }
            Probe '10-content-conflict' {
                if (!$script:reusable) { Pending 'Requires a successful prior verified reuse.' }
                $private=Join-Path $Workspace ('conflict-'+[guid]::NewGuid())
                $rel=[IO.Path]::GetRelativePath([IO.Path]::GetFullPath($ArchiveDirectory),$script:reusable.directory)
                $dest=Join-Path $private $rel;[void][IO.Directory]::CreateDirectory($dest)
                Copy-Item -LiteralPath (Join-Path $script:reusable.directory 'archive.v1.json') $dest
                foreach ($p in $script:reusable.verifiedPayloads) { [IO.File]::WriteAllBytes((Join-Path $dest $p.fileName),[byte[]]@(0x57,0x55)) }
                $r=Export-Leaf 'conflict' $private
                $i=Item $r;Assert ($i.exitCode -eq 5 -and $i.code -eq 'archive_conflict') 'Conflicting content was not rejected.'
                foreach ($p in $script:reusable.verifiedPayloads) {
                    Assert ((Get-FileHash (Join-Path $script:reusable.directory $p.fileName)).Hash -eq $p.sha256 -and
                        (Get-Item (Join-Path $dest $p.fileName)).Length -eq 2) 'Conflicting or original bytes overwritten.'
                }
                'Original archive intact; conflicting private bytes preserved.'
            }
        }
        'Install' {
            Probe '10-wua-install' {
                Offer;Confirm-Apply
                $before=Native-Item (Wu 'install-before' @('apps','urls',$OfferId))
                if ($before.installed -or !$before.cached) { Pending 'Choose a cached, not-yet-installed Install offer.' }
                $r=Wu 'install' (@('apps','install',$OfferId,'--yes')+@($licence | Where-Object { $_ }))
                $d=Native-Item $r;Check-Native $d
                $observed=Native-Item (Wu 'install-after' @('apps','urls',$OfferId))
                $k=$OfferId.Split('/');Evidence 'install-history' @(Reference-History | Where-Object { $_.updateId -eq $k[1] -and $_.revision -eq [int]$k[2] })
                if ($r.rebootRequired -and !$observed.installed) { Pending 'Save the exact post-reboot state.' }
                Assert ($d.installedAfter -and $observed.installed) 'No observed exact installation.'
                "Native WUA install and post-state: $OfferId."
            }
        }
        { $_ -in 'Deploy','Dependency','Resolution' } {
            $label=@{Deploy='10-deploy';Dependency='10-dep-file';Resolution='10-dep-resolution'}[$Phase]
            Probe $label {
                Confirm-Apply
                if (!$Package -or !(Test-Path -LiteralPath $Package -PathType Leaf)) { Pending 'Select a signed local primary package.' }
                $verify=Wu 'local-verify' @('apps','verify','--file',$Package,'--no-network')
                Success $verify;$pf=$verify.data.structure.identity.family;$version=$verify.data.structure.identity.version
                Assert ($verify.data.verified -and $pf -and $version) 'Main file integrity/identity unconfirmed.'
                $before=Wu 'reg-before' @('apps','registered','--filter',$pf);Success $before
                $b=@($before.data | Where-Object family -eq $pf)
                $bundle=$verify.data.structure.kind -eq 'Bundle'
                $bExact=@($b | Where-Object { ($_.kind -eq 'Bundle') -eq $bundle -and $_.currentVersion -eq $version })
                if ($Phase -ne 'Dependency' -and $bExact.Count) { Pending 'Select a package version not registered for this SID.' }
                $options=@('apps','deploy','--file',$Package,'--yes')
                if ($Phase -eq 'Dependency') {
                    $missing=Join-Path $Workspace (([guid]::NewGuid()).ToString()+'.msix')
                    $options+=@('--dependency',$missing)
                } else {
                    if ($Phase -eq 'Deploy' -and !$Dependency.Count) { Pending 'Select the real framework files for the positive deployment.' }
                    foreach ($file in $Dependency) { $options+=@('--dependency',$file) }
                }
                $r=Wu 'deployment' $options
                $after=Wu 'reg-after' @('apps','registered','--filter',$pf);Success $after
                $a=@($after.data | Where-Object family -eq $pf)
                if ($Phase -eq 'Deploy') {
                    Success $r
                    $aExact=@($a | Where-Object { ($_.kind -eq 'Bundle') -eq $bundle -and $_.currentVersion -eq $version })
                    Assert ($r.data.observed -and $aExact.Count -gt 0) 'Exact registration not observed.'
                } else {
                    Assert ($r.code -eq $(if ($Phase -eq 'Dependency') { 'dependency_file_missing' } else { 'deployment_resolution_failed' })) 'Expected dependency failure not observed.'
                    Assert (($b.id -join ';') -eq ($a.id -join ';')) 'Registration changed during the negative case.'
                    if ($Phase -eq 'Dependency') { Assert ($r.data.deploymentStarted -eq $false) 'Provider was invoked.' }
                    else {
                        if ($r.data.activityId) {
                            try { Evidence 'deployment-events' @(Get-AppxLog -ActivityId $r.data.activityId -ErrorAction Stop | Select-Object Time,Id,Message) }
                            catch { Evidence 'deployment-event-error' $_.Exception.Message }
                        }
                        $needs=@(Missing-Frameworks $Package)
                        Evidence 'missing-frameworks' $needs
                        $message="$($r.data.errorText) $($r.data.operationError)"
                        if (!@($needs | Where-Object { $message -match [regex]::Escape($_.name) }).Count) {
                            Pending '0x80073CF3 requires an unsatisfied manifest dependency specifically named by the native error or owner activity log.'
                        }
                    }
                }
                "$($r.code); PFN $pf $version."
            }
        }
        'Failure' {
            Probe "10-$Failure" {
                Offer;Confirm-Apply
                $deadlineArgs=@()
                if ($Failure -in 'network','stall') {
                    Assert ($TimeoutSeconds -ge 180) 'Use an outer watchdog of at least 180 s for resolution and cleanup.'
                    $deadlineArgs=@('--no-progress-seconds','45','--download-timeout-seconds','120')
                }
                $primaryError=$null
                try {
                if ($Failure -eq 'disk') { $r=Export-Leaf 'provider-failure' $ArchiveDirectory }
                else { $r=Wu 'provider-failure' (@('apps','download',$OfferId,'--yes')+$deadlineArgs+@($licence | Where-Object { $_ })) }
                $item=if ($r.data -is [array] -and $r.data.Count -gt 0) { Item $r } else { $r }
                $code=@{disk='disk_full';network='network_error';service='service_unavailable'}[$Failure]
                if ($item.exitCode -eq 0) { Pending 'Requested fault did not occur.' }
                if ($Failure -eq 'stall') {
                    $j=$item.data.downloadJob
                    Assert ($item.code -in 'download_no_progress','download_timeout') 'Expected an application deadline.'
                    Assert ($j.abort -eq 'requested' -and $j.completionObserved -and $j.end -eq 'confirmed' -and $j.cleanup -eq 'confirmed') 'Missing confirmed native abort/end/cleanup.'
                    return "Controlled deadline $($j.stopReason) after $($j.elapsedMs) ms."
                }
                Assert ($item.code -eq $code) "Observed $($item.code) instead of $code."
                if ($Failure -eq 'network') {
                    $native=$item.data.native
                    if ($null -eq $native) { Pending 'The failure occurred before a native job reported both outcomes.' }
                    Assert ($native.itemHResult -lt 0 -and $native.overallHResult -lt 0) 'Missing native HRESULT pair.'
                    if (('{0:X8}' -f [int]$native.itemHResult) -ne '80D03805') { Pending 'Different native network failure. The original Delivery Optimization result was not reproduced.' }
                    Assert (('{0:X8}' -f [int]$native.overallHResult) -eq '80240022') 'Original aggregate WUA result differs; see raw native pair.'
                }
                if ($Failure -eq 'disk') {
                    $d=$item.data
                    if ($d.phase -eq 'destination.prepare' -and $null -ne $d.volume.availableBytes -and $d.volume.availableBytes -eq 0) {
                        Assert ($null -eq $d.hResult -and !$d.stagingCreated -and !$d.destinationWriteProbe -and
                            $d.preparation.probeBytes -eq 0 -and $d.preparation.cleanupCompleted) 'Incorrect zero-space preflight evidence.'
                    } else { Assert ($d.hResult -in '0x80070070','0x80070027') 'Unexpected native disk-full outcome.' }
                    Assert (!(Get-ChildItem -LiteralPath $ArchiveDirectory -Recurse -Filter 'archive.v1.json' -File)) 'Unexpected published receipt in the empty test destination.'
                }
                "$($item.code); preserve raw HRESULT and independent section."
                } catch {
                    $primaryError=$_
                    throw
                } finally {
                    try { Success (Wu 'independent-settings' @('settings','get','group')) }
                    catch {
                        Evidence 'independent-settings-failure' @{message=$_.Exception.Message;primary=if ($primaryError) {$primaryError.Exception.Message} else {$null}}
                        if (!$primaryError) { throw }
                    }
                }
            }
        }
    }
}
