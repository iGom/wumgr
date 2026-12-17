param([Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$Report,[string]$Diagnostic, [switch]$Production)
$ErrorActionPreference = 'Stop'
$files = @('wumgr.exe','wumgr.dll','WuMgr.Core.dll','WuMgr.Tui.dll')
if ($Diagnostic -or $Production) { $files += 'wumgr-jobs.exe' }
if ($Diagnostic) { $files += 'WuMgr.Tests.exe','WuMgr.Tests.dll' }
$inspected = foreach ($file in $files) {
    $dir = if ($file -like 'WuMgr.Tests.*') { $Diagnostic } else { $App }
    $stream = [IO.File]::OpenRead((Join-Path $dir $file))
    $pe = [Reflection.PortableExecutable.PEReader]::new($stream)
    try {
        $machine = $pe.PEHeaders.CoffHeader.Machine.ToString()
        $subsystem = $pe.PEHeaders.PEHeader.Subsystem.ToString()
        if ($machine -ne 'Amd64') { throw "Expected AMD64 in $file ($machine)." }
        if ($file.EndsWith('.exe')) {
            $expectedSubsystem = if ($file -eq 'wumgr-jobs.exe') { 'WindowsGui' } else { 'WindowsCui' }
            if ($subsystem -ne $expectedSubsystem) { throw "Unexpected apphost subsystem: $subsystem" }
            [ordered]@{file=$file;machine=$machine;subsystem=$subsystem}
            continue
        }
        $md = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        $assembly = $md.GetString($md.GetAssemblyDefinition().Name)
        $refs = @(foreach ($h in $md.AssemblyReferences) { $md.GetString($md.GetAssemblyReference($h).Name) })
        if ($assembly -cne [IO.Path]::GetFileNameWithoutExtension($file) -or
            @($refs | Where-Object { $_ -like 'Interop.*' -or $_ -in 'System.Windows.Forms','PresentationFramework' }).Count) { throw "Unexpected managed metadata: $file" }
        $required = @()
        if ($assembly -eq 'WuMgr.Core') {
            if ('Microsoft.Windows.SDK.NET' -notin $refs -or 'Terminal.Gui' -in $refs -or 'Spectre.Console' -in $refs) { throw 'Core assembly reference boundary.' }
            $required = @('GetCurrent','get_AccessToken','IsInRole','GetTokenInformation','FindPackagesForUserWithPackageTypes','FindPackagesWithPackageTypes','FindUsers','FindProvisionedPackages','set_SearchScope','get_BundledUpdates')
            if ($Diagnostic -or $Production) { $required += 'WriteChecked','get_IsDownloaded','CopyFromCache','BeginDownload','BeginInstall','AddPackageAsync','WinVerifyTrust','DismGetReservedStorageState','DismSetReservedStorageState','CreateToastNotifier','CreateProcessW' }
            $methods = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            foreach ($h in $md.MemberReferences) { [void]$methods.Add($md.GetString($md.GetMemberReference($h).Name)) }
            foreach ($h in $md.MethodDefinitions) { [void]$methods.Add($md.GetString($md.GetMethodDefinition($h).Name)) }
            foreach ($name in $required) { if (!$methods.Contains($name)) { throw "Missing native method metadata: $name" } }
            $namespaces = @(foreach ($h in $md.TypeDefinitions) { $md.GetString($md.GetTypeDefinition($h).Namespace) })
            if ('WUApiLib' -notin $namespaces -or 'TaskScheduler' -notin $namespaces) { throw 'Missing embedded COM definitions.' }
        } elseif ('WuMgr.Core' -notin $refs -or ($assembly -eq 'WuMgr.Tui' -and ('Terminal.Gui' -notin $refs -or 'wumgr' -in $refs)) -or
            ($assembly -eq 'wumgr' -and ('WuMgr.Tui' -notin $refs -or 'Spectre.Console' -notin $refs))) { throw "Frontend reference boundary: $assembly" }
        if ($Diagnostic -or $Production) {
            $types = @(foreach ($h in $md.TypeDefinitions) { $md.GetString($md.GetTypeDefinition($h).Name) })
            if ($assembly -eq 'WuMgr.Tests') {
                if ('PolicyFaultProbe' -notin $types) { throw 'Missing isolated owner probe.' }
            } elseif ('PolicyFaultProbe' -in $types -or 'WuMgr.Tests' -in $refs) { throw 'Production depends on fault harness.' }
        }
        [ordered]@{file=$file;machine=$machine;assembly=$assembly;references=$refs;checkedMethods=$required}
    } finally { $pe.Dispose(); $stream.Dispose() }
}
ConvertTo-Json -InputObject @($inspected) -Depth 5 | Set-Content -LiteralPath $Report -Encoding utf8NoBOM
