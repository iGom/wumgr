using System.Security.Cryptography;
using System.Text;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal sealed record InstallBinding(UpdateIdentity Offer, string OldMain, string TargetMain, string Family, string Graph);
internal sealed record InstallAttempt(DateTimeOffset ObservedAt, NativeOutcome Native, string Operation);
internal sealed record InstallRecord(InstallBinding? Binding, InstallAttempt[] Attempts);
internal sealed record PendingSample(int? HResult, bool? Value, string? Error = null);
internal sealed record PendingReading(PendingSample ExplicitUser, PendingSample CurrentUser)
{
    public bool? Value => ExplicitUser.HResult == 0 && CurrentUser.HResult == 0 && ExplicitUser.Value == CurrentUser.Value
        ? ExplicitUser.Value : null;
}
internal sealed record OfferReading(string State, bool? Cached = null, bool? Installed = null, bool? Hidden = null,
    string? Deployment = null, string? Graph = null, int? HResult = null);
internal sealed record ProcessWitness(int Pid, long StartFileTimeUtc, string Sid, int Session, string PackageFullName);
internal sealed record ProcessReading(string State, ProcessWitness[] Matches, int Unreadable);
internal sealed record RegistrationReading(string State, string[] CurrentMains, PendingReading? OldPending,
    PendingReading? TargetPending, ProcessReading? Processes, int? HResult = null);
internal sealed record InstallReadback(UpdateIdentity Offer, DateTimeOffset ObservedAt, string State, InstallRecord Record,
    OfferReading Wua, RegistrationReading Registration, string? NextAction);

internal static class InstallRegistration
{
    internal static AppSnapshotStore<InstallRecord> Store(string directory, UpdateIdentity key) =>
        new(directory, $"install-{key.Scope}-{key.UpdateId:D}-r{key.Revision}.v1.json", key.UserSid);

    internal static string Fingerprint(RevisionId root, IEnumerable<BundleEdge> edges)
    {
        var children = edges.Distinct().ToLookup(edge => edge.Parent, edge => edge.Child);
        var seen = new HashSet<RevisionId>();
        var pending = new Stack<RevisionId>();
        pending.Push(root);
        static string Id(RevisionId id) => $"{id.UpdateId:D}/{id.Revision}";
        var lines = new List<string> { Id(root) };
        while (pending.TryPop(out var parent))
        {
            if (!seen.Add(parent)) continue;
            foreach (var child in children[parent])
            {
                lines.Add(Id(parent) + ">" + Id(child));
                pending.Push(child);
            }
        }
        lines.Sort(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))));
    }

    internal static void Remember(string folder, ViewRow row, DcatGraph graph)
    {
        if (row.AppUpdate is not { Confidence: "confirmed", TargetMain: {} target, Registrations: [var old] } app ||
            !OfferKey.TryRead(app.InstallOfferId ?? "", out var key) || key.UserSid != graph.Sid ||
            key.Scope != "CurrentUserOnly" || !ApplicationCatalog.Equal(old.Family, target.Family)) return;
        var root = new RevisionId(key.UpdateId, key.Revision);
        if (!graph.Roots.Contains(root) || graph.Issues.Any(issue => issue.Component is "BundledUpdates" or "UpdateIdentity")) return;
        var binding = new InstallBinding(key, old.FullName, target.FullName, target.Family, Fingerprint(root, graph.Edges));
        var store = Store(folder, key);
        var (generation, existing) = store.Read();
        if (existing?.Binding == binding || existing?.Attempts.Length > 0) return;
        store.Save(new(binding, []), generation);
    }

    internal static InstallRecord Append(AppSnapshotStore<InstallRecord> store, InstallRecord captured, InstallAttempt attempt)
    {
        for (int index = 0; ; index++)
        {
            var (generation, current) = store.Read();
            var attempts = current?.Attempts ?? [];
            var next = new InstallRecord(attempts.Length == 0 ? captured.Binding : current!.Binding, [..attempts, attempt]);
            try { store.Save(next, generation); return next; }
            catch (IOException) when (index < 3) { Thread.Sleep(25 * (index + 1)); }
        }
    }

    internal static string Classify(NativeOutcome result) =>
        result.ItemHResult == unchecked((int)0x80073D02) ? "packages_in_use" :
        result.Overall == "orcSucceeded" && result.Item == "orcSucceeded" && result.OverallHResult >= 0 && result.ItemHResult >= 0
            ? "succeeded" : result.Item == "orcAborted" || result.Overall == "orcAborted" ? "canceled" : "wua_failed";

    internal static InstallReadback Evaluate(UpdateIdentity key, InstallRecord record, OfferReading wua, RegistrationReading registration)
    {
        var binding = record.Binding;
        var last = record.Attempts.LastOrDefault();
        string state = "registration_unknown";
        bool bound = binding != null && binding.Offer == key && wua.State == "present" && wua.Graph == binding.Graph;
        if (binding != null && wua.State == "present" && !bound) wua = wua with { State = "graph_changed" };
        if (bound && registration.State == "observed" && registration.CurrentMains is [var main])
        {
            if (ApplicationCatalog.Equal(main, binding!.TargetMain) && wua.Installed == true &&
                registration.OldPending?.Value == false && registration.TargetPending?.Value == false)
                state = last?.Operation switch { "packages_in_use" => "installed_deferred", "succeeded" => "installed", _ => "observed_installed" };
            else if (ApplicationCatalog.Equal(main, binding!.OldMain) && registration.OldPending?.Value == true)
                state = "registration_pending";
            else if (wua.Installed == true || ApplicationCatalog.Equal(main, binding!.TargetMain)) state = "registration_intermediate";
            else if (registration.OldPending?.Value == false && registration.TargetPending?.Value == false &&
                ApplicationCatalog.Equal(main, binding!.OldMain)) state = "old_main_registered";
        }
        string? next = wua.HResult == unchecked((int)0x8024802A) ? "Refresh apps search online, then repeat the local read." :
            state == "registration_pending" ? "Save any open work. Close the identified app yourself, use it normally and read this exact offer again." : null;
        return new(key, DateTimeOffset.UtcNow, state, record, wua, registration, next);
    }
}
