# Portable fixtures only.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'RetestEvidence.ps1')
if ((Get-TerminalKind $true $true) -ne 'conhost' -or (Get-TerminalKind $false $true) -ne 'Windows Terminal' -or (Get-TerminalKind $false $false) -ne 'Unknown') { throw 'Host precedence' }
$rows=@(@{identity='Exact';state='Installed';kb='KB5132057'},@{identity='Base';state='Staged';kb='KB5132057'})
if ((Select-CbsTarget $rows '' 'KB5132057').target.identity -cne 'Exact' -or (Select-CbsTarget $rows 'wrong' 'KB5132057').target) { throw 'CBS target binding' }
if ((Select-CbsTarget ($rows+@{identity='Other';state='Installed';kb='KB5132057'}) '' 'KB5132057').target) { throw 'Ambiguous KB' }
$stamp=@{source='source';sha256='digest';identity='Exact'}
$r=@{rebootRequired=$true;data=@{servicingResult=@{code='restart_required'};servicing=@{hResult=3010;before=@{identity='Exact'};finalStateConfirmed=$false}}}
if (!(Test-WuMgrRestartReceipt $r $stamp 'source' 'digest' 'Exact')) { throw 'WuMgr restart receipt' }
$r.data.servicing.hResult=-2147021886
if (!(Test-WuMgrRestartReceipt $r $stamp 'source' 'digest' 'Exact')) { throw 'HRESULT wrapped restart' }
if ((Test-WuMgrRestartReceipt $r $stamp 'another' 'digest' 'Exact') -or (Test-WuMgrRestartReceipt $r $stamp 'source' 'wrong' 'Exact') -or
    (Test-WuMgrRestartReceipt @{exitCode=3010} $stamp 'source' 'digest' 'Exact')) { throw 'Foreign servicing receipt' }
'PASS owner retest predicates: terminal host, exact CBS selection, bound reboot receipt'

$plans=Get-Content -Raw (Join-Path $PSScriptRoot 'owner-plans.fixture.json') | ConvertFrom-Json -AsHashtable
foreach ($entry in @(@('leaf','Leaf'),@('root','Prepare'),@('install','Install'))) {
    $reply=$plans[$entry[0]];$id=$reply.data.operation.ids[0]
    if (!(Test-ExactAppPlan $reply $id $entry[1]) -or (Test-ExactAppPlan $reply 'other' $entry[1]) -or
        (Test-ExactAppPlan @{exitCode=0;code='ok';data=$reply.data.operation} $id $entry[1])) { throw "Invalid plan binding for $($entry[0])" }
}
$plans.leaf.data.operation.installs='false'
if (Test-ExactAppPlan $plans.leaf $plans.leaf.data.operation.ids[0] Leaf) { throw 'String accepted as boolean' }
$trace=@(Get-Content -Raw (Join-Path $PSScriptRoot 'owner-sort.fixture.json') | ConvertFrom-Json)
if ((Get-SortObservation $trace yes) -ne 'PENDING_MANUAL_VALIDATION') { throw 'Historical missing F2 evidence' }
$trace+=@{layer='sections-opened';value='F2'}
if ((Get-SortObservation $trace yes) -ne 'PASS') { throw 'Extra reversals or unrelated capped events discarded a complete gesture' }
$bad=@($trace | Where-Object { $_.layer -notin 'f3-rendered','tui-exit' })+@(@{layer='f3-rendered';value='title/ascending'},@{layer='f3-rendered';value='size/descending'},@{layer='tui-exit';result=0;capped=$false})
if ((Get-SortObservation $bad yes) -ne 'FAIL') { throw 'Cross-field reversal accepted' }
'PASS QA-03 captured scoped plans and QA-04 host trace regressions'

$ref=@{ok=$true;engine='Desktop';version='5.1.26100.10248';x64=$true;sid='test-sid';family='demo_family';fullName='demo_full';isStub=$true;preference='Full'}
if (!(Test-StubReference $ref 'test-sid' 'demo_family' 'demo_full' native_preference_full)) { throw 'Current IsStub and requested preference are independent' }
foreach ($field in 'engine','sid','family','fullName','preference','isStub') {
    $bad=$ref.Clone();$bad[$field]='different'
    if (Test-StubReference $bad 'test-sid' 'demo_family' 'demo_full' native_preference_full) { throw "Unbound WinRT field $field" }
}
$key='855e8a7c-ecb4-4ca3-b045-1dfa50104289/2ac7cd4c-fa05-422e-9811-da1b3f9457df/1/CurrentUserOnly/test-sid'
$root=@{updateId=$key.Split('/')[1];revision=1}
$snapshot=@{data=@(@{context='test-sid';appUpdate=@{confidence='stale';staleSources=@('WUA');roots=@($root)}})}
if ((Get-CatalogRootUnavailable $snapshot $key 'test-sid').code -ne 'stale_metadata' -or
    (Get-CatalogRootUnavailable $snapshot ($key.Replace('/1/','/2/')) 'test-sid').code -eq 'stale_metadata' -or
    (Get-CatalogRootUnavailable $snapshot $key 'other-sid').code -eq 'stale_metadata') { throw 'TTL reason crossed identity, revision or SID' }
'PASS WinRT reference identity, independent preference and scoped metadata TTL'

$prep=$plans.root
$rootId=$prep.data.operation.ids[0]
if (Test-ExactAppPlan $prep $rootId Prepare -ForcePrepare) { throw 'Normal prepare accepted as forced' }
$prep.data.operation.forcesDownload=$true
if (Test-ExactAppPlan $prep $rootId Prepare -ForcePrepare) { throw 'Inconsistent inner force accepted' }
$prep.data.operation.payload.force=$true
if (!(Test-ExactAppPlan $prep $rootId Prepare -ForcePrepare) -or (Test-ExactAppPlan $prep $rootId Prepare) -or
    (Test-ExactAppPlan $plans.install $plans.install.data.operation.ids[0] Install -ForcePrepare)) { throw 'Forced prepare changed action or default' }
$old=@(@{operation='succeeded';observedAt='observation-1';native=@{overall='orcSucceeded';overallHResult=0;item='orcSucceeded';itemHResult=0;reboot=$false;overallReboot=$false;itemReboot=$false}})
$copy=@($old | ConvertTo-Json -Depth 10 | ConvertFrom-Json -AsHashtable)
if (!(Test-NativeAttemptHistory $old $copy) -or (Test-NativeAttemptHistory $old @())) { throw 'Receipt comparison rejected an exact history or lost an attempt' }
foreach ($field in 'overallHResult','itemHResult') {
    $copy[0].native[$field]=1
    if (Test-NativeAttemptHistory $old $copy) { throw "Changed $field accepted" }
    $copy[0].native[$field]=0
}
$old[0].postcondition=@{state='unconfirmed';currentMains=@('old')}
$copy[0].postcondition=@{state='unconfirmed';currentMains=@('new')}
if (Test-NativeAttemptHistory $old $copy) { throw 'Postcondition of an archived attempt changed' }
'PASS forced root preparation and independent historical operation evidence'
