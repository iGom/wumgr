using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace WuMgr.Core;
internal static partial class DeviceVersions
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Device
    {
        internal uint Size;
        internal Guid Class;
        internal uint Node;
        internal IntPtr Reserved;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    private static extern IntPtr GetDevices(IntPtr guid, IntPtr enumerator, IntPtr window, uint flags);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiEnumDeviceInfo", SetLastError = true)]
    private static extern bool Next(IntPtr list, uint index, ref Device device);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceRegistryPropertyW", SetLastError = true)]
    private static extern bool Property(IntPtr list, ref Device device, uint property, out uint type, byte[]? bytes, uint size, out uint required);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiOpenDevRegKey", SetLastError = true)]
    private static extern SafeRegistryHandle OpenDriver(IntPtr list, ref Device device, uint scope, uint profile, uint type, uint access);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiDestroyDeviceInfoList")]
    private static extern bool Destroy(IntPtr list);
    [GeneratedRegex(@"(?<![\d.])\d+\.\d+\.\d+\.\d+(?![\d.])", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
    internal static string? Offered(string title)
    {
        var matches = VersionPattern().Matches(title);
        return matches.Count == 1 && Version.TryParse(matches[0].Value, out _) ? matches[0].Value : null;
    }

    private static IEnumerable<string> Ids(IntPtr list, ref Device device, uint property)
    {
        Property(list, ref device, property, out _, null, 0, out uint length);
        if (length is 0 or > 1048576)
            return[];
        var bytes = new byte[length];
        return Property(list, ref device, property, out var type, bytes, length, out length) && type == 7 ? Encoding.Unicode.GetString(bytes, 0, (int)length).Split('\0', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    internal static string? KnownVersion(HashSet<string?> versions) =>
        versions.Count == 1 ? versions.Single() : null;

    internal static ImmutableArray<MsUpdate> Enrich(ImmutableArray<MsUpdate> offers)
    {
        var wanted = offers.Where(o => !string.IsNullOrWhiteSpace(o.HardwareId)).Select(o => o.HardwareId!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0)
            return offers;
        var versions = new Dictionary<string, HashSet<string?>>(StringComparer.OrdinalIgnoreCase);
        var list = GetDevices(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0x06); // DIGCF_PRESENT | DIGCF_ALLCLASSES
        if (list == new IntPtr(-1))
            return offers;
        try
        {
            var device = new Device
            {
                Size = (uint)Marshal.SizeOf<Device>()
            };
            for (uint i = 0; Next(list, i, ref device); i++)
            {
                var matching = Ids(list, ref device, 1).Concat(Ids(list, ref device, 2)).Where(wanted.Contains).Distinct().ToArray();
                if (matching.Length == 0)
                    continue;
                using var handle = OpenDriver(list, ref device, 1, 0, 2, 1); // global driver key, KEY_QUERY_VALUE
                using var key = handle.IsInvalid ? null : RegistryKey.FromHandle(handle);
                string? value = key?.GetValue("DriverVersion") as string;
                if (!Version.TryParse(value, out _)) value = null;
                foreach (var id in matching)
                {
                    if (!versions.TryGetValue(id, out var values))
                        versions[id] = values = [];
                    values.Add(value);
                }
            }
            if (Marshal.GetLastPInvokeError() != 259) return offers; // ERROR_NO_MORE_ITEMS
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            AppLog.Line("Device version metadata: {0}", e.Message);
            return offers;
        }
        finally
        {
            Destroy(list);
        }

        return [.. offers.Select(o => o.HardwareId != null && versions.TryGetValue(o.HardwareId, out var values)
            ? o with { CurrentDriverVersion = KnownVersion(values) } : o)];
    }
}
