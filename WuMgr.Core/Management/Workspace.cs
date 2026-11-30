using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;

namespace WuMgr.Core.Management;
public sealed class Workspace
{
    public sealed record Option(string Name, string IniKey, string Fallback, string Values);
    public static readonly Option[] Options = [new("source", "Source", "Windows Update", "Registered WUA name or GUID"), new("offline", "Offline", "0", "0 or 1"), new("superseded", "IncludeOld", "0", "0 or 1"), new("manual", "Manual", "0", "0 or 1"), new("language", "Lang", "en", "Translation.ini section"), new("load-lists", "LoadLists", "1", "0 or 1"), new("idle-minutes", "IdleDelay", "20", "0 to 1440"), new("cab-url", "OfflineCab", "https://go.microsoft.com/fwlink/p/?LinkID=74689", "HTTP(S) catalogue URL"), new("notify", "Notify", "1", "0 or 1"), new("hooks", "RunHooks", "0", "0 or 1"), new("group", "GroupUpdates", "0", "0 or 1")];
    public string Root { get; }
    private string Ini => Path.Combine(Root, "wumgr.ini");

    public Workspace(string? path)
    {
        path ??= Environment.GetEnvironmentVariable("WUMGR_WORKSPACE");
        if (string.IsNullOrWhiteSpace(path))
        {
            string older = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "WuMgr");
            path = new[]
            {
                AppContext.BaseDirectory,
                older
            }.FirstOrDefault(d => File.Exists(Path.Combine(d, "wumgr.ini")) || Directory.Exists(Path.Combine(d, "Updates"))) ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WuMgr");
        }

        Root = Path.GetFullPath(path);
    }

    public static Option Find(string name) => Options.FirstOrDefault(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException("Unknown setting: " + name);
    public string Get(string name)
    {
        var o = Find(name);
        return File.Exists(Ini) ? ProfileSettings.Get(Ini, "Options", o.IniKey, o.Fallback) : o.Fallback;
    }

    public static void Validate(string name, string value)
    {
        var o = Find(name);
        if (value.Length is 0 or > 2048 || value.Any(char.IsControl) || (o.Values == "0 or 1" && value is not ("0" or "1")) || (o.Name == "idle-minutes" && (!int.TryParse(value, out int n) || n is < 0 or > 1440)) || (o.Name == "cab-url" && (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))))
            throw new ArgumentException("Invalid " + name + ". Expected " + o.Values + ".");
    }

    public void Set(string name, string value)
    {
        Validate(name, value);
        Change(temp => ProfileSettings.Set(temp, "Options", Find(name).IniKey, value));
    }

    public void Import(string source)
    {
        source = Path.GetFullPath(source);
        if (!File.Exists(source))
            throw new ArgumentException("The source wumgr.ini does not exist.");
        var entries = Options.Select(o => (Option: o, Value: ProfileSettings.Get(source, "Options", o.IniKey, ""))).Where(x => x.Value.Length > 0).ToArray();
        foreach (var x in entries)
            Validate(x.Option.Name, x.Value);
        Change(temp =>
        {
            foreach (var x in entries)
                ProfileSettings.Set(temp, "Options", x.Option.IniKey, x.Value);
        });
    }

    private void Change(Action<string> edit)
    {
        Directory.CreateDirectory(Root);
        using var lease = new FileStream(Ini + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        string temp = Path.Combine(Root, ".settings-" + Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            if (File.Exists(Ini))
                File.Copy(Ini, temp);
            else
                File.WriteAllText(temp, "", System.Text.Encoding.Unicode);
            edit(temp);
            File.Move(temp, Ini, true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public string Text(string key, string fallback)
    {
        string file = Asset("Translation.ini");
        return File.Exists(file) ? ProfileSettings.Get(file, Get("language"), key, fallback) : fallback;
    }

    public string Asset(string relative)
    {
        string local = Path.Combine(Root, relative);
        return File.Exists(local) || Directory.Exists(local) ? local : Path.Combine(AppContext.BaseDirectory, relative);
    }

    public IReadOnlyList<ViewRow> Rules(IReadOnlyList<ViewRow> rows)
    {
        string file = Path.Combine(Root, "Updates.ini");
        if (!File.Exists(file))
            return rows;
        var rules = new Dictionary<string, (bool Black, bool Select, bool Remove, string Color)>(StringComparer.OrdinalIgnoreCase);
        foreach (var kb in rows.Select(r => r.KB).OfType<string>().Where(k => k.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string GetRule(string k) => ProfileSettings.Get(file, kb, k, "");
            rules[kb] = (GetRule("BlackList") == "1", GetRule("Select") == "1", GetRule("Remove") == "1", GetRule("Color"));
        }

        return rows.Select(r =>
        {
            if (r.KB == null || !rules.TryGetValue(r.KB, out var v))
                return r;
            var flags = new List<string>();
            if (r.State == "Pending" && v.Black)
                flags.Add("BlackList");
            else if (r.State == "Pending" && v.Select)
                flags.Add("Select");
            if (r.State == "Installed" && v.Remove)
                flags.Add("Remove");
            if (v.Color.Length > 0)
                flags.Add("Color=" + v.Color);
            return r with
            {
                Rule = flags.Count == 0 ? null : string.Join(", ", flags)
            };
        }).ToArray();
    }

    public SearchOptions Scan(Request r) => new(r.Source ?? Get("source"), r.Offline || (r.Source == null && !r.Local && Get("offline") == "1"), r.RefreshCab, r.Superseded || Get("superseded") == "1", Get("cab-url"), r.Local, r.Audience ?? SearchAudience.Default);
}

internal static class Caller
{
    // WindowsPrincipal duplicates a primary token before checking its enabled groups.
    internal const TokenAccessLevels MembershipAccess = TokenAccessLevels.Query | TokenAccessLevels.Duplicate;

    internal static bool IsAdministrator(WindowsIdentity identity) =>
        new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

    internal static string Sid
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
            return id.User?.Value ?? "";
        }
    }

    internal static bool Administrator
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent(MembershipAccess);
            return IsAdministrator(id);
        }
    }
}
