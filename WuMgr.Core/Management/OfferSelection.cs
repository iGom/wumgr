using WuMgr.Core.Applications;

namespace WuMgr.Core.Management;
// Selection follows complete offer identities when a table is filtered, sorted or switched.
public sealed class OfferSelection(bool displayOnly = false)
{
    private readonly Dictionary<string, ViewRow> rows = new(StringComparer.Ordinal);
    public string? Anchor { get; private set; }
    public bool Eligible(ViewRow row) => displayOnly || CanSelect(row);
    public void AnchorAt(ViewRow row) { if (Eligible(row)) Anchor = row.Id; }

    public void Range(IReadOnlyList<ViewRow> ordered,string? currentId,ViewRow destination,bool additive)
    {
        if (!Eligible(destination)) return;
        var candidates = ordered.Where(Eligible).ToList();
        int end = candidates.FindIndex(row => row.Id == destination.Id);
        if (end < 0) return;
        int start = candidates.FindIndex(row => row.Id == Anchor);
        if (start < 0) start = candidates.FindIndex(row => row.Id == currentId);
        if (start < 0) start = end;
        Anchor = candidates[start].Id;
        if (!additive)
            foreach (var row in candidates) rows.Remove(row.Id);
        for (int i = Math.Min(start,end); i <= Math.Max(start,end); i++) rows[candidates[i].Id] = candidates[i];
    }

    public int Count => rows.Count;
    public IEnumerable<string> Ids => rows.Keys;

    public bool Contains(string id) => rows.ContainsKey(id);
    public string Title(string id) => rows.TryGetValue(id, out var row) ? row.Title : id;
    public static bool CanSelect(ViewRow row) => row.Update?.Identity is {} key && row.Id == OfferKey.Format(key)
        || row.AppUpdate is { Confidence:"confirmed" } match && match.Leaves.Any(leaf=>leaf.OfferId==row.Id)
        || row.AppDetail is AppOffer offer && row.Id == offer.Id
        || row.AppDetail is RegisteredPackage package && row.Id == $"appx/{row.Context}/{package.Identity.FullName}";
    public void Add(ViewRow row)
    {
        if (Eligible(row))
            rows[row.Id] = row;
    }

    public void Toggle(ViewRow row)
    {
        if (!Eligible(row)) return;
        AnchorAt(row);
        if (!rows.Remove(row.Id))
            Add(row);
    }

    public void Clear() { rows.Clear(); Anchor = null; }
}
