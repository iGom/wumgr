namespace WuMgr.Core.Management;
internal static class PolicyControls
{
    internal static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>
    {
        ["au"] = ["default", "disabled", "notify", "download", "scheduled", "managed"],
        ["drivers"] = ["default", "allow", "exclude"],
        ["store"] = ["default", "disable"],
        ["hide-page"] = ["default", "hide"],
        ["block-ms"] = ["default", "block"],
        ["disable-au-services"] = ["enable", "disable"]
    };
    internal static IReadOnlyList<ViewRow> Read()
    {
        var au = GPO.GetAU(out var day, out var hour);
        ViewRow[] rows = [new("au", "Automatic updates", au == GPO.AUOptions.Scheduled ? $"{au} day={day} hour={hour}" : au.ToString()), new("drivers", "Driver updates", GPO.GetDriverAU() switch
        {
            0 => "exclude",
            1 => "allow",
            _ => "default"
        }), new("store", "Store AutoDownload", GPO.GetStoreAU() ? "disable" : "default"), new("hide-page", "Windows Update settings page", GPO.IsUpdatePageHidden() ? "hide" : "default"), new("block-ms", "Microsoft update endpoints", GPO.GetBlockMS() switch
        {
            1 => "block",
            0 => "default",
            _ => "mixed"
        }), new("disable-au-services", "Legacy AU service controls", GPO.GetDisableAU() ? "disable" : "enable")];
        return rows.Select(r => r with { Kind = string.Join(" | ", Choices[r.Id]) + (r.Id == "au" ? " | scheduled/DAY/HOUR" : "") }).ToArray();
    }

    internal static string? Validate(string? name, string? value)
    {
        if (name == null || !Choices.TryGetValue(name, out var values) || value == null)
            return "Choose a named policy and a value.";
        if (name == "au" && value.StartsWith("scheduled/", StringComparison.Ordinal))
        {
            var parts = value.Split('/');
            return parts.Length == 3 && int.TryParse(parts[1], out int day) && day is >= 0 and <= 7 && int.TryParse(parts[2], out int hour) && hour is >= 0 and <= 23 ? null : "Use scheduled/DAY/HOUR (0–7 and 0–23).";
        }

        return values.Contains(value) ? null : "Accepted values: " + string.Join(", ", values);
    }

    internal static OperationResult Apply(string name, string value)
    {
        var error = Validate(name, value);
        if (error != null)
            throw new ArgumentException(error);
        if (name == "au")
        {
            var p = value.Split('/');
            var au = p[0] switch
            {
                "default" => GPO.AUOptions.Default,
                "disabled" => GPO.AUOptions.Disabled,
                "notify" => GPO.AUOptions.Notification,
                "download" => GPO.AUOptions.Download,
                "managed" => GPO.AUOptions.ManagedByAdmin,
                _ => GPO.AUOptions.Scheduled
            };
            return GPO.ConfigAU(au, p.Length == 3 ? int.Parse(p[1]) : -1, p.Length == 3 ? int.Parse(p[2]) : -1);
        }

        return name switch
        {
            "drivers" => GPO.ConfigDriverAU(value switch
            {
                "exclude" => 0,
                "allow" => 1,
                _ => 2
            }),
            "store" => GPO.SetStoreAU(value == "disable"),
            "hide-page" => GPO.HideUpdatePage(value == "hide"),
            "block-ms" => GPO.BlockMS(value == "block"),
            "disable-au-services" => GPO.DisableAU(value == "disable"),
            _ => throw new ArgumentException("Unknown policy.")};
    }
}
