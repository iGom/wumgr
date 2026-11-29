#Requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$Results,
    [switch]$ExerciseStorePolicy
)
$ErrorActionPreference = 'Stop'
$outcomes = [ordered]@{}
$reportPath = Join-Path $Results 'legacy-data.json'
trap {
    $outcomes['harness'] = @{ status = 'fail'; error = $_.Exception.GetBaseException().Message; line = $_.InvocationInfo.ScriptLineNumber }
    $outcomes | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $reportPath -Encoding UTF8
    exit 1
}
[string]$work = Join-Path (Split-Path -Parent $Results) 'fixture-work'
$null = New-Item -ItemType Directory -Path "$work\Updates","$work\Tools" -Force
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $Results 'Release\wumgr.exe'))
$program = $assembly.GetType('wumgr.Program', $true)
$program.GetField('appPath').SetValue($null, $work.PSObject.BaseObject)
$program.GetField('wrkPath').SetValue($null, $work.PSObject.BaseObject)
$program.GetField('args').SetValue($null, [string[]]@())

function Test-Case([string]$Name, [scriptblock]$Body) {
    try {
        $observed = & $Body
        $outcomes[$Name] = @{ status = 'pass'; observed = $observed }
    } catch {
        $outcomes[$Name] = @{ status = 'fail'; error = $_.Exception.GetBaseException().Message }
    }
    $outcomes | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $reportPath -Encoding UTF8
}

Test-Case 'cachedLists' {
    Copy-Item (Join-Path $PSScriptRoot 'fixtures\updates.ini') "$work\Updates\updates.ini"
    Set-Content "$work\wumgr.ini" -Encoding Ascii -Value '[Options]','LoadLists=1'
    $agent = [Activator]::CreateInstance($assembly.GetType('wumgr.WuAgent', $true), $true)
    $lists = [ordered]@{}
    $expected = @{mPendingUpdates='KB0000001'; mInstalledUpdates='KB0000002'; mHiddenUpdates='KB0000003'; mUpdateHistory='KBUnknown'}
    foreach ($field in $expected.Keys) {
        $list = $agent.GetType().GetField($field).GetValue($agent)
        if ($list.Count -ne 1 -or $list[0].KB -ne $expected[$field]) { throw "Wrong list or KB in $field." }
        $lists[$field] = $list[0].KB
    }
    $pending = $agent.mPendingUpdates[0]
    if ($pending.Size -ne 1024 -or $pending.Title -ne 'Baseline pending' -or $pending.Downloads.Count -ne 2) { throw 'Cache fields did not round-trip.' }
    $lists
}

Test-Case 'translation' {
    Set-Content "$work\Translation.ini" -Encoding Unicode -Value '[pl]','cap_chk_upd=Baseline PL'
    [wumgr.Translate]::Load('pl')
    $label = [wumgr.Translate]::fmt('cap_chk_upd')
    $fallback = [wumgr.Translate]::fmt('msg_running')
    if ($label -ne 'Baseline PL' -or $fallback -ne 'Application is already running.') { throw 'Translation or English fallback differs.' }
    @{ label = $label; fallback = $fallback }
}

Test-Case 'hooks' {
    $flags = [Reflection.BindingFlags]'NonPublic, Static'
    $ini = foreach ($name in 'OnStart','OnClose') {
        "[$name]"
        'Exec="' + $env:ComSpec + '" /d /c echo ' + $name + '>"' + $work + '\' + $name + '.txt"'
        'Silent=1'
    }
    Set-Content "$work\Tools\Tools.ini" -Encoding Unicode -Value $ini
    foreach ($name in 'OnStart','OnClose') {
        [void]$program.GetMethod("Exec$name", $flags).Invoke($null, $null)
        if ((Get-Content -LiteralPath "$work\$name.txt" -Raw).Trim() -ne $name) { throw "Missing $name marker." }
    }
    @('OnStart','OnClose')
}

Test-Case 'manualDownload' {
    Add-Type -AssemblyName System.Windows.Forms
    $agent = $assembly.GetType('wumgr.WuAgent').GetMethod('GetInstance').Invoke($null, $null)
    $server = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $server.Start()
    $client = $null
    $bytes = [Text.Encoding]::ASCII.GetBytes("WuMgr Stage 02 download-only fixture.")
    try {
        $incoming = $server.AcceptTcpClientAsync()
        $update = New-Object wumgr.MsUpdate
        $update.KB = 'KB0000099'
        $update.Title = 'Loopback payload'
        [void]$update.Downloads.Add("http://127.0.0.1:$($server.LocalEndpoint.Port)/baseline.txt")
        $items = New-Object 'System.Collections.Generic.List[wumgr.MsUpdate]'
        $items.Add($update)
        if ($agent.DownloadUpdatesManually($items, $false).ToString() -ne 'InProgress') { throw 'Manual download did not start.' }
        if (!$incoming.Wait(8000)) { throw 'No HTTP request received on loopback.' }
        $client = $incoming.Result
        $client.ReceiveTimeout = 5000
        $stream = $client.GetStream()
        $reader = [IO.StreamReader]::new($stream)
        $request = $reader.ReadLine()
        if ($request -notmatch '^GET /baseline\.txt HTTP/') { throw "Unexpected request: $request" }
        while ($reader.ReadLine()) { }
        $headers = [Text.Encoding]::ASCII.GetBytes(("HTTP/1.1 200 OK{0}Content-Length: {1}{0}Connection: close{0}{0}" -f [Environment]::NewLine, $bytes.Length))
        $stream.Write($headers, 0, $headers.Length)
        $stream.Write($bytes, 0, $bytes.Length)
        $client.Dispose()
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while ($agent.IsBusy() -and $clock.Elapsed.TotalSeconds -lt 15) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15 }
        $file = Get-Item -LiteralPath "$work\Updates\KB0000099\baseline.txt"
        $received = [IO.File]::ReadAllBytes($file.FullName)
        if ($agent.IsBusy() -or [Convert]::ToBase64String($received) -ne [Convert]::ToBase64String($bytes)) { throw 'Transfer or content mismatch.' }
        $hasher = [Security.Cryptography.SHA256]::Create()
        try { $hash = [BitConverter]::ToString($hasher.ComputeHash($received)).Replace('-', '') } finally { $hasher.Dispose() }
        @{ request = $request; bytes = $file.Length; sha256 = $hash; installRequested = $false }
    } finally { if ($client) { $client.Dispose() }; $server.Stop() }
}

# The classic form reads registered WUA services during construction. Run this
# integration case only on the same disposable machine used for the policy test.
if ($ExerciseStorePolicy) {
    Test-Case 'listRules' {
        $agent = $assembly.GetType('wumgr.WuAgent').GetMethod('GetInstance').Invoke($null, $null)
        if (!$agent.Init()) { throw 'WUA initialization failed.' }
        $program.GetField('Agent').SetValue($null, $agent.PSObject.BaseObject)
        $null = [Activator]::CreateInstance($assembly.GetType('AppLog'), $true)
        $pipe = [Activator]::CreateInstance($assembly.GetType('PipeIPC'), [object[]]@(('wumgr-stage02-' + [guid]::NewGuid())))
        $program.GetField('ipc').SetValue($null, $pipe.PSObject.BaseObject)
        $rules = Join-Path $work 'Updates.ini'
        Set-Content $rules -Encoding Ascii -Value '[KB0000001]','Select=1','Color=#336699','[KB0000002]','Remove=1'
        $form = New-Object wumgr.WuMgr
        try {
            $flags = [Reflection.BindingFlags]'Instance, NonPublic'
            $type = $form.GetType()
            $switchList = $type.GetMethod('SwitchList', $flags)
            $view = $type.GetField('updateView', $flags).GetValue($form)
            $listType = $switchList.GetParameters()[0].ParameterType
            $pending = [Enum]::Parse($listType, 'PendingUpdates')
            $installed = [Enum]::Parse($listType, 'InstaledUpdates')
            [void]$switchList.Invoke($form, [object[]]@($pending))
            $item = $view.Items[0]
            if (!$item.Checked -or $item.BackColor.Name -ne 'ff336699') { throw 'Select or Color rule failed.' }
            [void]$switchList.Invoke($form, [object[]]@($installed))
            if (!$view.Items[0].Checked) { throw 'Remove rule failed.' }
            Set-Content $rules -Encoding Ascii -Value '[KB0000001]','BlackList=1','Select=1'
            [void]$switchList.Invoke($form, [object[]]@($pending))
            if (!$view.Items[0].Font.Strikeout -or $view.Items[0].Checked) { throw 'Blacklist presentation/precedence differs.' }
            $type.GetField('mSearchFilter', $flags).SetValue($form, 'no matching test record')
            [void]$switchList.Invoke($form, [object[]]@($pending))
            if ($view.Items.Count -ne 0) { throw 'Text filter did not clear the view.' }
            @{ select = $true; color = '#336699'; remove = $true; blacklistOverridesSelect = $true; filteredRows = 0 }
        } finally { $form.Dispose() }
    }
} else { $outcomes.listRules = @{status = 'not run'} }

$gpo = $assembly.GetType('wumgr.GPO', $true)
$reader = $gpo.GetMethod('GetStoreAU')
$driver = $gpo.GetMethod('GetDriverAU')
$storePath = 'SOFTWARE\Policies\Microsoft\WindowsStore'
Test-Case 'policyRead' {
    $values = Get-ItemProperty -LiteralPath "HKLM:\$storePath" -ErrorAction SilentlyContinue
    $drivers = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' -ErrorAction SilentlyContinue
    $actual = $reader.Invoke($null, $null)
    $driverState = $driver.Invoke($null, $null)
    $expectedDriver = if ($null -eq $drivers.ExcludeWUDriversInQualityUpdate) { 2 } elseif ($drivers.ExcludeWUDriversInQualityUpdate -eq 1) { 0 } else { 1 }
    if ($actual -ne ($values.AutoDownload -eq 2) -or $driverState -ne $expectedDriver) { throw 'Readback differs from the registry.' }
    @{ storeBlocked = $actual; driverState = $driverState }
}

if ($ExerciseStorePolicy) {
    Test-Case 'storePolicyRoundTrip' {
        $path = "HKLM:\$storePath"
        $existed = Test-Path $path
        $original = Get-ItemProperty -LiteralPath $path -ErrorAction SilentlyContinue
        $hadValue = $null -ne $original -and $null -ne $original.PSObject.Properties['AutoDownload']
        if ($hadValue) { $kind = (Get-Item $path).GetValueKind('AutoDownload') }
        $setter = $gpo.GetMethod('SetStoreAU')
        try {
            [void]$setter.Invoke($null, [object[]]@($true))
            if ((Get-ItemPropertyValue $path AutoDownload) -ne 2 -or !$reader.Invoke($null, $null)) { throw 'AutoDownload=2 was not observed.' }
            [void]$setter.Invoke($null, [object[]]@($false))
            if ((Get-Item $path).GetValueNames() -contains 'AutoDownload' -or $reader.Invoke($null, $null)) { throw 'AutoDownload remained set.' }
        } finally {
            if ($hadValue) {
                New-ItemProperty $path -Name AutoDownload -Value $original.AutoDownload -PropertyType $kind -Force | Out-Null
            } elseif (Test-Path $path) {
                Remove-ItemProperty $path -Name AutoDownload -ErrorAction SilentlyContinue
            }
            if (!$existed -and (Test-Path $path)) {
                $key = Get-Item $path
                if (!$key.ValueCount -and !$key.SubKeyCount) { Remove-Item -LiteralPath $path }
            }
        }
        $after = Get-ItemProperty -LiteralPath $path -ErrorAction SilentlyContinue
        if ((Test-Path $path) -ne $existed -or $after.AutoDownload -ne $original.AutoDownload) { throw 'Original policy state not restored.' }
        @{ set = 2; cleared = $true; restored = $true }
    }
} else { $outcomes.storePolicyRoundTrip = @{ status = 'not run' } }

$outcomes | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $reportPath -Encoding UTF8
if ($outcomes.Values.status -contains 'fail') { exit 1 }
