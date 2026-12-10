using System.Runtime.InteropServices;

namespace WuMgr.Core.Management;

internal static class ReservedStorage
{
    private const string Online = "DISM_{53BFAE52-B167-4E2F-A258-0A37B57FF845}";
    private static readonly object Gate = new();

    internal static string State(uint value) => value switch
    {
        0 => "disabled", 1 => "enabled", _ => throw new InvalidDataException($"Unknown DISM reserved storage state {value}.")
    };

    internal static PolicyValue Read() => PolicyValue.Text(WithSession(session =>
    {
        Check(DismGetReservedStorageState(session,out uint value));
        return State(value);
    }));

    internal static void Write(PolicyValue desired) => WithSession(session =>
    {
        uint value = desired switch
        {
            { Type: "String", Data: "enabled" } => 1,
            { Type: "String", Data: "disabled" } => 0,
            _ => throw new InvalidDataException("Unknown reserved storage journal value.")
        };
        Check(DismSetReservedStorageState(session,value));
        return true;
    });

    internal static T WithSession<T>(Func<uint,T> action)
    {
        lock (Gate)
        {
            try
            {
                Check(DismInitialize(0,null,null));
                try
                {
                    Check(DismOpenSession(Online,null,null,out uint session));
                    try { return action(session); }
                    finally { DismCloseSession(session); }
                }
                finally { DismShutdown(); }
            }
            catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
            { throw new NotSupportedException("Online DISM provider unavailable.",e); }
        }
    }
    internal static void Check(int hr)
    {
        if (hr is 740 or unchecked((int)0x800702E4))
            throw new COMException("Reserved Storage requires an elevated administrator session (DISM 740 / 0x800702E4).", unchecked((int)0x800702E4));
        if (hr < 0) throw new COMException($"DISM returned 0x{hr:X8}.",hr);
    }
    [DllImport("DismApi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int DismInitialize(int level,string? log,string? scratch);
    [DllImport("DismApi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int DismOpenSession(string image,string? windows,string? drive,out uint session);
    [DllImport("DismApi.dll")] private static extern int DismGetReservedStorageState(uint session,out uint state);
    [DllImport("DismApi.dll")] private static extern int DismSetReservedStorageState(uint session,uint state);
    [DllImport("DismApi.dll")] private static extern int DismCloseSession(uint session);
    [DllImport("DismApi.dll")] private static extern int DismShutdown();
}
