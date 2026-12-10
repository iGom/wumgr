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
