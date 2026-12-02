using System.Globalization;
using System.Text.Json;
using Microsoft.Win32;
using WuMgr.Core.Applications;

namespace WuMgr.Core.Management;

public sealed record PolicyValue(string Type, string? Data)
{
    internal static readonly PolicyValue Missing = new("Absent", null);
    internal static PolicyValue Number(int value) => new("DWord", value.ToString(CultureInfo.InvariantCulture));
    internal static PolicyValue Text(string value) => new("String", value);
    internal static PolicyValue Read(RegistryKey? key, string name)
    {
        var value = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null) return Missing;
        return new(key!.GetValueKind(name).ToString(), value switch
        {
            byte[] bytes => Convert.ToBase64String(bytes),
            string[] strings => JsonSerializer.Serialize(strings),
            string s => s,
            int or long => Convert.ToString(value, CultureInfo.InvariantCulture),
            _ => throw new InvalidDataException("Unsupported native registry value type.")
        });
    }

    internal object RegistryData() => Type switch
    {
        "DWord" => int.Parse(Data!, CultureInfo.InvariantCulture),
        "QWord" => long.Parse(Data!, CultureInfo.InvariantCulture),
        "Binary" or "None" => Convert.FromBase64String(Data!),
        "MultiString" => JsonSerializer.Deserialize<string[]>(Data!)!,
        "String" or "ExpandString" => Data!,
        _ => throw new InvalidDataException("Unsupported recorded registry value type: " + Type)
    };
}

public sealed record PolicyTarget(string Provider, string Path, string Name);
internal sealed record PolicySetting(PolicyTarget Target, PolicyValue? Desired, string? Edit = null)
{
    internal PolicyValue Resolve(PolicyValue before)
    {
        if (Edit == null) return Desired ?? before;
        if (before == PolicyValue.Missing) return Edit == "hide" ? PolicyValue.Text("hide:windowsupdate") : before;
        var parts = before.Data?.Split(':', 2);
        if (before.Type != "String" || parts?.Length != 2 ||
            !(parts[0].Equals("hide", StringComparison.OrdinalIgnoreCase) || parts[0].Equals("showonly", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unrecognized SettingsPageVisibility. Preserve the original value.");
        bool hideList = parts[0].Equals("hide", StringComparison.OrdinalIgnoreCase);
        var pages = parts[1].Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        bool include = (Edit == "hide") == hideList;
        if (pages.Contains("windowsupdate", StringComparer.OrdinalIgnoreCase) == include) return before;
        if (include) pages.Add("windowsupdate");
        else pages.RemoveAll(p => p.Equals("windowsupdate", StringComparison.OrdinalIgnoreCase));
        if (pages.Count == 0 && hideList) return PolicyValue.Missing;
        if (pages.Count == 0) throw new InvalidDataException("Removing the last showonly entry would change other pages.");
        return PolicyValue.Text(parts[0] + ":" + string.Join(';', pages));
    }
}

internal static class PolicyCatalog
{
    internal const string Wu = @"Software\Policies\Microsoft\Windows\WindowsUpdate";
    internal const string Au = Wu + @"\AU";
    internal const string Store = @"Software\Policies\Microsoft\WindowsStore";
    internal const string CspParent = "./Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/AppStore";
    internal const string BridgeClass = "MDM_EnterpriseModernAppManagement_AppManagement01_02";

    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>
    {
        ["reserved-storage"] = ["enabled","disabled"],
        ["au"] = ["default", "disabled", "notify", "download", "scheduled", "managed"],
        ["drivers"] = ["default", "allow", "exclude"],
        ["store"] = ["default", "allow", "disable"],
        ["hide-page"] = ["default", "hide"],
        ["block-ms"] = ["default", "block"],
        ["wsus"] = ["default", "HTTP(S) server URL"],
        ["wu-service"] = ["enable", "disable"],
        ["disable-au-services"] = ["enable", "disable"],
        ["pfn"] = ["allow", "block"]
    };

    internal static string? Validate(string? name, string? value, string? family, bool read = false)
    {
        if (name == null || !Choices.TryGetValue(name, out var choices)) return "Unknown policy.";
        if (name == "pfn" ? string.IsNullOrWhiteSpace(family) || ApplicationCatalog.FamilyInTitle(family) != family || family.Any(char.IsControl) : family != null)
            return "Supply one exact package family name for the device CSP.";
        if (read) return value == null ? null : "Read accepts no value.";
        if (value == null) return "A policy value is required.";
        if (name == "au" && value.StartsWith("scheduled/", StringComparison.Ordinal))
        {
            var p = value.Split('/');
            return p.Length == 3 && int.TryParse(p[1], out int day) && day is >= 0 and <= 7 &&
                int.TryParse(p[2], out int hour) && hour is >= 0 and <= 23 ? null : "Use scheduled/DAY/HOUR (0–7, 0–23).";
        }
        if (name == "wsus" && value != "default")
            return Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" &&
                u.UserInfo.Length == 0 && u.Fragment.Length == 0 && u.Query.Length == 0 && !value.Any(char.IsControl) ? null : "Expected a WSUS server HTTP(S) URL.";
        return choices.Contains(value) ? null : "Accepted values: " + string.Join(", ", choices);
    }

    internal static PolicySetting[] Settings(string name, string? value, string? family)
    {
        var absent = PolicyValue.Missing;
        PolicySetting G(string path, string key, PolicyValue? v) => new(new("LocalGPO", path, key), v);
        PolicyValue N(int n) => PolicyValue.Number(n);
        bool clear = value == "default";
        switch (name)
        {
            case "reserved-storage": return [new(new("DISM","Online","ReservedStorage"),value == null ? null : PolicyValue.Text(value))];
            case "pfn": return [new(new("DeviceCSP", CspParent, family!), value == null ? null : N(value == "block" ? 1 : 0))];
            case "store": return [G(Store, "AutoDownload", clear ? absent : N(value == "disable" ? 2 : 4))];
            case "drivers": return [G(Wu, "ExcludeWUDriversInQualityUpdate", clear ? absent : N(value == "exclude" ? 1 : 0))];
            case "hide-page": return [new(new("LocalGPO", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "SettingsPageVisibility"), null, value)];
            case "wsus":
                var url = clear ? absent : PolicyValue.Text(value ?? "");
                return [G(Wu,"WUServer",url), G(Wu,"WUStatusServer",url), G(Au,"UseWUServer",clear ? absent : N(1))];
            case "block-ms":
                var endpoint = clear ? absent : PolicyValue.Text("\" \"");
                return [G(Wu,"DoNotConnectToWindowsUpdateInternetLocations",clear ? absent : N(1)),
                    G(Wu,"WUServer",endpoint), G(Wu,"WUStatusServer",endpoint), G(Wu,"UpdateServiceUrlAlternate",endpoint),
                    G(Au,"UseWUServer",clear ? absent : N(1))];
            case "au":
                var p = (value ?? "").Split('/');
                bool scheduled = p[0] == "scheduled";
                var option = p[0] switch { "notify" => N(2), "download" => N(3), "scheduled" => N(4), "managed" => N(5), _ => absent };
                return [G(Au,"NoAutoUpdate",clear ? absent : N(value == "disabled" ? 1 : 0)), G(Au,"AUOptions",option),
                    G(Au,"ScheduledInstallDay",p.Length == 3 ? N(int.Parse(p[1])) : scheduled ? null : absent),
                    G(Au,"ScheduledInstallTime",p.Length == 3 ? N(int.Parse(p[2])) : scheduled ? null : absent)];
            case "wu-service":
                var mode = new PolicySetting(new("SCM","wuauserv","StartType"),N(value == "disable" ? 4 : 3));
                var status = new PolicySetting(new("SCM","wuauserv","Status"),PolicyValue.Text(value == "disable" ? "Stopped" : "Running"));
                return value == "disable" ? [status,mode] : [mode,status];
            case "disable-au-services":
                var settings = new List<PolicySetting>();
                foreach (var service in new[] { "UsoSvc", "WaaSMedicSvc" })
                {
                    if (value is "disable" or null) settings.Add(new(new("SCM", service, "Status"), value == null ? null : PolicyValue.Text("Stopped")));
                    settings.Add(new(new("SCM", service, "StartType"), N(value == "disable" ? 4 : service == "UsoSvc" ? 2 : 3)));
                }
                return [..settings];
            default: throw new ArgumentException("Unknown policy.");
        }
    }
}
