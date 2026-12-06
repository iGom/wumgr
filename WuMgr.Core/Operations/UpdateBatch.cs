using System.Collections.Immutable;

namespace WuMgr.Core;

internal static class UpdateBatch
{
    internal static IEnumerable<ItemResult> Results(IReadOnlyList<MsUpdate> submitted,
        Func<int,(Outcome Status, int HResult, bool Reboot)> read)
    {
        for (int i = 0; i < submitted.Count; i++)
        {
            ItemResult item;
            try { var r = read(i); item = new(submitted[i].Identity, r.Status, r.HResult, Reboot: r.Reboot); }
            catch (Exception e) { item = new(submitted[i].Identity, Outcome.Failed, e.HResult, e.Message); }
            yield return item;
        }
    }

    internal static ImmutableArray<MsUpdate> Apply(ImmutableArray<MsUpdate> offers, UpdateAction action, OperationResult result)
    {
        var completed = result.Items.Where(r => r.Identity != null && r.Status == Outcome.Succeeded)
            .ToDictionary(r => r.Identity!);
        return [.. offers.Select(offer =>
        {
            if (offer.Identity == null || !completed.TryGetValue(offer.Identity, out var receipt)) return offer;
            var flags = (MsUpdate.UpdateAttr)offer.Attributes;
            switch (action)
            {
                case UpdateAction.Download: flags |= MsUpdate.UpdateAttr.Downloaded; break;
                case UpdateAction.Install when !receipt.Reboot: flags |= MsUpdate.UpdateAttr.Installed; break;
                case UpdateAction.Hide: flags |= MsUpdate.UpdateAttr.Hidden; break;
                case UpdateAction.Unhide: flags &= ~MsUpdate.UpdateAttr.Hidden; break;
                default: return offer;
            }
            var confirmed = action switch { UpdateAction.Download => MsUpdate.UpdateAttr.Downloaded, UpdateAction.Install => MsUpdate.UpdateAttr.Installed,
                _ => MsUpdate.UpdateAttr.Hidden };
            var observed = offer with { Attributes=(int)flags, UnknownAttributes=offer.UnknownAttributes & ~(int)confirmed };
            return observed with { State=observed.ObservedState() };
        })];
    }

    internal static IEnumerable<IReadOnlyList<MsUpdate>> InstallationGroups(IEnumerable<MsUpdate> selection)
    {
        List<MsUpdate> batch = [];
        foreach (var item in selection)
        {
            if ((item.Attributes & (int)MsUpdate.UpdateAttr.Exclusive) == 0) { batch.Add(item); continue; }
            if (batch.Count > 0) { yield return batch; batch = []; }
            yield return new[] { item };
        }
        if (batch.Count > 0) yield return batch;
    }
}
