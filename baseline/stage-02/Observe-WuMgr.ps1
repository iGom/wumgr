#Requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$Results,
    [Parameter(Mandatory)][ValidateSet('help','scan')][string]$Name
)
$ErrorActionPreference = 'Stop'
$answer = [ordered]@{ status = 'inconclusive'; log = "$Name.log" }
$process = $null

# The original GUI executable attaches to the parent's Windows console. Read that
# screen buffer directly, including after the short-lived help process exits.
try {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

public static class BaselineConsole {
    [StructLayout(LayoutKind.Sequential)] struct Point { public short X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public short Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Info {
        public Point Size, Cursor;
        public ushort Attributes;
        public Rect Window;
        public Point MaximumWindow;
    }
    [DllImport("kernel32.dll")] public static extern bool FreeConsole();
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool AllocConsole();
    [DllImport("kernel32.dll", EntryPoint="CreateFileW", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle Open(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetConsoleScreenBufferInfo(SafeFileHandle handle, out Info info);
    [DllImport("kernel32.dll", EntryPoint="ReadConsoleOutputCharacterW", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool ReadRow(SafeFileHandle handle, StringBuilder text, uint length, Point start, out uint read);

    public static SafeFileHandle Create() {
        FreeConsole();
        if (!AllocConsole()) throw new Win32Exception();
        var handle = Open("CONOUT$", 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception();
        return handle;
    }
    public static string Snapshot(SafeFileHandle handle) {
        Info info;
        if (!GetConsoleScreenBufferInfo(handle, out info)) throw new Win32Exception();
        var result = new StringBuilder();
        for (int y = Math.Max(0, info.Cursor.Y - 250); y <= info.Cursor.Y; y++) {
            var row = new StringBuilder(info.Size.X + 1);
            uint read;
            if (!ReadRow(handle, row, (uint)info.Size.X, new Point { Y = (short)y }, out read)) throw new Win32Exception();
            result.AppendLine(row.ToString().TrimEnd());
        }
        return result.ToString();
    }
}
'@
    $buffer = [BaselineConsole]::Create()
    $dir = Join-Path (Split-Path -Parent $Results) "probe-$Name"
    New-Item -ItemType Directory -Path $dir | Out-Null
    Copy-Item -Path (Join-Path $Results 'Release\*') -Destination $dir -Recurse
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = Join-Path $dir 'wumgr.exe'
    $info.WorkingDirectory = $dir
    $info.UseShellExecute = $false
    $info.Arguments = if ($Name -eq 'help') { '-console -help' } else { '-console -update' }
    $timeout = if ($Name -eq 'help') { 30 } else { 180 }
    $process = [Diagnostics.Process]::Start($info)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $started = $false
    $previous = $null
    $log = Join-Path $Results "$Name.log"
    do {
        $exited = $process.WaitForExit(500)
        $screen = [BaselineConsole]::Snapshot($buffer)
        if ($previous -ne $screen) {
            [IO.File]::WriteAllText($log, $screen)
            $previous = $screen
        }
        if ($Name -eq 'help' -and $exited) {
            $answer.exitCode = $process.ExitCode
            $answer.sawHelp = $screen.Contains('Available command line options')
            if ($answer.exitCode -eq 0 -and $answer.sawHelp) { $answer.status = 'pass' }
            break
        }
        if ($Name -eq 'scan') {
            $started = $started -or $screen.Contains('Searching for updates')
            if ($started -and $screen -match '(?i)0x[0-9a-f]{8}') {
                $answer.status = 'fail'
                $answer.hresult = $Matches[0]
                break
            }
            if ($started -and $screen -match 'Found (\d+) pending updates\.') {
                $answer.status = 'observed'
                $answer.pendingCount = [int]$Matches[1]
                break
            }
        }
    } while (!$exited -and $clock.Elapsed.TotalSeconds -lt $timeout)
    if ($answer.status -eq 'inconclusive') {
        $answer.reason = if ($exited) { 'Expected output was not observed.' } else { 'Probe timed out.' }
    }
} catch {
    $answer.error = $_.Exception.Message
} finally {
    if ($process) {
        if (!$process.HasExited) {
            [void]$process.CloseMainWindow()
            if (!$process.WaitForExit(2000)) { $process.Kill(); $process.WaitForExit() }
        }
        $process.Dispose()
    }
    if ($buffer) { $buffer.Dispose(); [void][BaselineConsole]::FreeConsole() }
    $answer | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Results "$Name.json") -Encoding UTF8
}
