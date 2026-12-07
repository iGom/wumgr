using System.Globalization;

namespace WuMgr.Core.Management;

public sealed record TableLine(ViewRow? Record, string? Group = null, int Count = 0);

public static class TableLayout
{
    public static string[] Columns(Section section) => section switch
    {
        Section.History => ["title","date","state","kind","operation","source","client","hresult","unmapped"],
        Section.Applications => ["title","state","current","available","kind","role","source","context","family"],
        Section.Drivers => ["title","state","current","available","manufacturer","device class","date","source","context"],
        Section.Updates or Section.Installed or Section.Hidden => ["title","state","kb","date","size","classification","source","context","rule"],
        Section.Policies => ["title","state","source","kind"],
        Section.Settings => ["title","state","kind"],
        _ => ["title","state","kind","source","size"]
    };
    public static string[] Groups(Section section) => section switch
    {
        Section.Updates or Section.Hidden or Section.Installed => ["kind","classification","product"],
        Section.Drivers => ["device class","manufacturer","state"],
        Section.Applications => ["family","role","kind"],
        Section.History => ["kind","classification","source","operation","state","day"],
        Section.Policies => ["source"], Section.Settings => ["setting category"], _ => []
    };
    public static string? Value(ViewRow r,string field) => field switch
    {
        "native state"=>r.AppUpdate?.NativeState, "confidence"=>r.AppUpdate?.Confidence,
        "title" => r.Title, "state" => r.State, "kind" => r.Kind, "role" => r.Role, "kb" => r.KB,
        "current" => r.CurrentVersion, "available" => r.AvailableVersion, "rule" => r.Rule,
        "source" => r.Source?.ToLowerInvariant() switch
        {
            "9482f4b4-e343-43b6-b170-9a65bc822c77" => "Windows Update",
            "7971f918-a847-4430-9279-4a52d1efe18d" => "Microsoft Update",
            "855e8a7c-ecb4-4ca3-b045-1dfa50104289" => "Windows Store (DCAT)", _ => r.Source
        },
        "classification" => r.Update?.Classification, "product" => r.Update?.Product, "category" => r.Update?.Category,
        "device class" => r.Update?.DriverClass, "manufacturer" => r.Update?.DriverManufacturer,
        "context" => r.Context, "family" => r.Family, "day" => r.Date?.ToString("yyyy-MM-dd"),
        "date" => r.Date?.ToString("yyyy-MM-dd HH:mm:ss"), "size" => r.Size?.ToString(CultureInfo.InvariantCulture),
        "operation" => r.History?.Action?.ToString(), "client" => r.History?.Client,
        "hresult" => r.History?.HResultHex, "unmapped" => r.History?.UnmappedHex,
        "setting category" => r.Id switch
        {
            "source" or "offline" or "superseded" or "cab-url" => "Search",
            "notify" or "idle-minutes" or "hooks" => "Automation", "language" or "group" or "load-lists" => "Interface",
            _ => "Operations"
        }, _ => null
    };
    public static IReadOnlyList<TableLine> Lines(IEnumerable<ViewRow> ordered,string? group)
    {
        if (group == null) return ordered.Select(r => new TableLine(r)).ToArray();
        var result = new List<TableLine>();
        foreach (var batch in ordered.GroupBy(r => Value(r,group) is { Length: > 0 } label ? label : "Unknown",
                     StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key,StringComparer.OrdinalIgnoreCase))
        {
            result.Add(new(null,batch.Key,batch.Count()));
            result.AddRange(batch.Select(r => new TableLine(r)));
        }
        return result;
    }
    public static string Export(Section section,IEnumerable<ViewRow> ordered,bool json)
    {
        string[] fields = ["id",..Columns(section),"source id"];
        string? Cell(ViewRow row,string key) => key switch
        {
            "id" => row.Id, "date" => row.Date?.ToString("O",CultureInfo.InvariantCulture),
            "source id" => row.Source, _ => Value(row,key)
        };
        if (json)
            return System.Text.Json.JsonSerializer.Serialize(ordered.Select(row => fields.ToDictionary(field=>field,field=>Cell(row,field))),OutputFormat.Pretty);
        static string Quote(string? value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            const char quote = '"';
            return value.IndexOfAny(['\t','\r','\n',quote]) < 0 ? value :
                quote + value.Replace(quote.ToString(),new string(quote,2)) + quote;
        }
        return string.Join("\r\n",new[]{string.Join('\t',fields)}.Concat(ordered.Select(row =>
            string.Join('\t',fields.Select(field=>Quote(Cell(row,field)))))));
    }

    public static IEnumerable<ViewRow> Sort(IEnumerable<ViewRow> rows,string field,bool descending)
    {
        IOrderedEnumerable<ViewRow> Apply<T>(Func<ViewRow,T?> key,IComparer<T?> comparer)
        {
            var present = rows.OrderBy(r => key(r) is null);
            return descending ? present.ThenByDescending(key,comparer) : present.ThenBy(key,comparer);
        }
        return (field switch
        {
            "current" or "available" => Apply(r => Version.TryParse(Value(r,field),out var v) ? v : null,Comparer<Version?>.Default),
            "date" => Apply(r => r.Date,Comparer<DateTime?>.Default),
            "size" => Apply(r => r.Size,Comparer<decimal?>.Default),
            _ => Apply(r => Value(r,field),StringComparer.OrdinalIgnoreCase)
        }).ThenBy(r => r.Id,StringComparer.Ordinal);
    }
}
