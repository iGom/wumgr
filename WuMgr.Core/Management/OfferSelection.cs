using WuMgr.Core.Applications;

namespace WuMgr.Core.Management;
// Selection follows complete offer identities when a table is filtered, sorted or switched.
public sealed class OfferSelection
{
    private readonly Dictionary<string, ViewRow> rows = new(StringComparer.Ordinal);
    public int Count => rows.Count;
    public IEnumerable<string> Ids => rows.Keys;

    public bool Contains(string id) => rows.ContainsKey(id);
    public string Title(string id) => rows.TryGetValue(id, out var row) ? row.Title : id;
    public static bool CanSelect(ViewRow row) => row.Update?.Identity is {} key && row.Id == OfferKey.Format(key)
        || row.AppDetail is AppOffer offer && row.Id == offer.Id
        || row.AppDetail is RegisteredPackage package && row.Id == $"appx/{row.Context}/{package.Identity.FullName}";
    public void Add(ViewRow row)
    {
        if (CanSelect(row))
            rows[row.Id] = row;
    }

    public void Toggle(ViewRow row)
    {
        if (!rows.Remove(row.Id))
            Add(row);
    }

    public void Clear() => rows.Clear();
}
