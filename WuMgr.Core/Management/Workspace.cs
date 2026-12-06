using System.Text.Json;
using System.Globalization;
using System.Security.Principal;

namespace WuMgr.Core.Management;
public sealed class Workspace
{
    public sealed record Option(string Name, string Fallback, string Values);
    public static readonly Option[] Options = [new("source", "Windows Update", "Registered WUA name or GUID"), new("offline", "0", "0 or 1"), new("superseded", "0", "0 or 1"), new("manual", "0", "0 or 1"), new("language", "en", "Translation language key"), new("load-lists", "1", "0 or 1"), new("idle-minutes", "20", "0 to 1440"), new("download-no-progress-seconds","300","1 to 86400 seconds"), new("download-timeout-seconds","1800","1 to 86400 seconds"), new("cab-url", "https://go.microsoft.com/fwlink/p/?LinkID=74689", "HTTP(S) catalogue URL"), new("notify", "1", "0 or 1"), new("hooks", "0", "0 or 1"), new("group", "0", "0 or 1")];
    public string Root { get; }
    private string Settings => Path.Combine(Root,"settings.v1.json");
    internal sealed record Config<T>(int SchemaVersion, T Entries);
    internal static T ReadConfig<T>(string path, T empty)
    {
        if (!File.Exists(path)) return empty;
        using var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete);
        var doc = JsonSerializer.Deserialize<Config<T>>(stream,OutputFormat.Json);
        if (doc == null || doc.SchemaVersion != 1 || doc.Entries == null)
            throw new InvalidDataException("Invalid versioned configuration: " + path);
        return doc.Entries;
    }
    public Workspace(string? path)
    {
        path ??= Environment.GetEnvironmentVariable("WUMGR_WORKSPACE");
        Root = Path.GetFullPath(string.IsNullOrWhiteSpace(path)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WuMgr") : path);
    }

    public static Option Find(string name) => Options.FirstOrDefault(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException("Unknown setting: " + name);
    public string Get(string name)
    {
        var o = Find(name);
        return ReadConfig(Settings,new Dictionary<string,string>()).GetValueOrDefault(o.Name,o.Fallback);
    }

    public static void Validate(string name, string value)
    {
        var o = Find(name);
        if (o.Name is "download-no-progress-seconds" or "download-timeout-seconds" &&
            (!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var seconds) || !DownloadLimits.Valid(seconds)))
            throw new ArgumentException("Use 1..86400 seconds for "+name);
        if (value.Length is 0 or > 2048 || value.Any(char.IsControl) || (o.Values == "0 or 1" && value is not ("0" or "1")) || (o.Name == "idle-minutes" && (!int.TryParse(value, out int n) || n is < 0 or > 1440)) || (o.Name == "cab-url" && (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))))
            throw new ArgumentException("Invalid " + name + ". Expected " + o.Values + ".");
    }

    public void Set(string name, string value)
    {
        Validate(name, value);
        Directory.CreateDirectory(Root);
        using var lease = new FileStream(Settings+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        var values = ReadConfig(Settings,new Dictionary<string,string>());
        values[Find(name).Name] = value;
        string pending = Settings+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var stream = new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(stream,new Config<Dictionary<string,string>>(1,values),OutputFormat.Pretty);
                stream.Flush(true);
            }
            File.Move(pending,Settings,true);
        }
        finally { File.Delete(pending); }
    }

    public string[] Languages()=>ReadConfig(Asset("translations.v1.json"),new Dictionary<string,Dictionary<string,string>>())
        .Keys.Append("en").Append(Get("language")).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();

    public string Text(string key, string fallback) =>
        ReadConfig(Asset("translations.v1.json"),new Dictionary<string,Dictionary<string,string>>())
            .GetValueOrDefault(Get("language"))?.GetValueOrDefault(key) ?? fallback;

    public string Asset(string relative)
    {
        string local = Path.Combine(Root, relative);
        return File.Exists(local) || Directory.Exists(local) ? local : Path.Combine(AppContext.BaseDirectory, relative);
    }

    internal sealed record KbRule(bool BlackList = false, bool Select = false, bool Remove = false, string? Color = null);
    public IReadOnlyList<ViewRow> Rules(IReadOnlyList<ViewRow> rows)
    {
        var rules = new Dictionary<string,KbRule>(ReadConfig(Path.Combine(Root,"kb-rules.v1.json"),new Dictionary<string,KbRule>()),
            StringComparer.OrdinalIgnoreCase);
        return rows.Select(r =>
        {
            if (r.KB == null || !rules.TryGetValue(r.KB, out var v))
                return r;
            var flags = new List<string>();
            if (r.State == "Pending" && v.BlackList)
                flags.Add("BlackList");
            else if (r.State == "Pending" && v.Select)
                flags.Add("Select");
            if (r.State == "Installed" && v.Remove)
                flags.Add("Remove");
            if (!string.IsNullOrEmpty(v.Color))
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
