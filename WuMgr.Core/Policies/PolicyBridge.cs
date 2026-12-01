using System.Globalization;
using System.Runtime.InteropServices;

namespace WuMgr.Core.Management;

internal static class PolicyBridge
{
    private const string Namespace = @"root\cimv2\mdm\dmmap";
    internal static string Address(string family) => "./Device" + PolicyCatalog.CspParent[1..] + "/" + family + "/DoNotUpdate";

    // Keep COM objects inside the caller's apartment. Every query obtains fresh provider state.
    private static T Query<T>(string space, string wql, Func<dynamic,T> use)
    {
        dynamic locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator", true)!)!;
        try
        {
            dynamic services = locator.ConnectServer(".",space);
            try
            {
                dynamic results = services.ExecQuery(wql);
                try { return use(results); }
                finally { Marshal.ReleaseComObject(results); }
            }
            finally { Marshal.ReleaseComObject(services); }
        }
        finally { Marshal.ReleaseComObject(locator); }
    }

    internal static PolicyValue Family(string family, PolicyValue? write = null)
    {
        if (PolicyCatalog.Validate("pfn",null,family,read:true) != null) throw new ArgumentException("Invalid PFN.");
        string query = $"SELECT * FROM {PolicyCatalog.BridgeClass} WHERE InstanceID='{family}'";
        return Query<PolicyValue>(Namespace,query,rows =>
        {
            foreach (dynamic row in rows)
            {
                try
                {
                    string parent = row.Properties_.Item("ParentID").Value;
                    string instance = row.Properties_.Item("InstanceID").Value;
                    if (!string.Equals(family,instance,StringComparison.OrdinalIgnoreCase) ||
                        !(string.Equals(parent,PolicyCatalog.CspParent,StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(parent,"./Device" + PolicyCatalog.CspParent[1..],StringComparison.OrdinalIgnoreCase))) continue;
                    dynamic leaf = row.Properties_.Item("DoNotUpdate");
                    if (write != null)
                    {
                        // Update only the existing family instance. Null requests restoration of its unconfigured leaf.
                        leaf.Value = write == PolicyValue.Missing ? (object?)null : (int)write.RegistryData();
                        row.Put_(1); // wbemChangeFlagUpdateOnly
                        return write;
                    }
                    object? value = leaf.Value;
                    return value == null ? PolicyValue.Missing : PolicyValue.Number(Convert.ToInt32(value,CultureInfo.InvariantCulture));
                }
                finally { Marshal.ReleaseComObject(row); }
            }
            throw new KeyNotFoundException($"The device WMI Bridge has no AppStore family instance for {family}.");
        });
    }

    internal static object StoreResult() => Query<object>(Namespace,
        "SELECT * FROM MDM_Policy_Result01_ApplicationManagement02 WHERE InstanceID='ApplicationManagement'",rows =>
        {
            foreach (dynamic row in rows)
            {
                string? parent = row.Properties_.Item("ParentID").Value;
                if (parent != "./Vendor/MSFT/Policy/Result" && parent != "./Device/Vendor/MSFT/Policy/Result") continue;
                object? raw = row.Properties_.Item("AllowAppStoreAutoUpdate").Value;
                return new { provider = "Policy/Result/ApplicationManagement", value = raw,
                    meaning = raw == null ? "unavailable" : Convert.ToInt32(raw) switch { 0 => "blocked", 1 => "allowed", 2 => "not-configured", _ => "unknown" } };
            }
            throw new KeyNotFoundException("No device ApplicationManagement Result instance.");
        });

    internal static object Origin(PolicyTarget target)
    {
        // RegistryKey in RSoP can have a machine root prefix. Query the closed catalog value name, then compare the full key.
        return Query<object>(@"root\RSOP\Computer",$"SELECT * FROM RSOP_RegistryPolicySetting WHERE valueName='{target.Name}' AND precedence=1",rows =>
        {
            foreach (dynamic row in rows)
            {
                string key = row.Properties_.Item("registryKey").Value;
                foreach (var prefix in new[] { @"HKEY_LOCAL_MACHINE\", @"MACHINE\", @"HKLM\" })
                    if (key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) { key = key[prefix.Length..]; break; }
                if (key.Equals(target.Path,StringComparison.OrdinalIgnoreCase))
                {
                    string? id = row.Properties_.Item("GPOID").Value;
                    return new { source = "RSoP", gpoId = id, precedence = 1,
                        authority = string.Equals(id,"LocalGPO",StringComparison.OrdinalIgnoreCase) ? "LocalGPO" : "winningGPO" };
                }
            }
            return new { source = "unknown" };
        });
    }
}
