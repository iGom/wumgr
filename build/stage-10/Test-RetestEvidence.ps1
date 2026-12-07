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
