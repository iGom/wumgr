using System.Security.Cryptography;
using System.Text;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal sealed record InstallBinding(UpdateIdentity Offer, string OldMain, string TargetMain, string Family, string Graph)
{
    public string? Preference { get; init; }
}
internal sealed record InstallAttempt(DateTimeOffset ObservedAt, NativeOutcome Native, string Operation)
{
    public Guid Id { get; init; }
    public InstallPostcondition? Postcondition { get; init; }
    public string PostconditionState => Postcondition?.State ?? (Id==Guid.Empty ? "legacy_unknown" : "awaiting_readback");
}

internal sealed record InstallPostcondition(DateTimeOffset ObservedAt, string State, string? RegistrationState,
    string? WuaState, bool? Cached, bool? Installed, string[]? CurrentMains, bool? OldPending, bool? TargetPending);

internal sealed record InstallGeneration(Guid Id, InstallBinding? Binding, DateTimeOffset? ObservedAt, InstallAttempt[] Attempts);
internal sealed record InstallRecord(InstallBinding? Binding, InstallAttempt[] Attempts)
{
    // Empty identifies the active generation formerly stored without an id in v1.
    public Guid GenerationId { get; init; }
    public DateTimeOffset? BindingObservedAt { get; init; }
    public InstallGeneration[] History { get; init; } = [];
    public int TotalAttempts => Attempts.Length + History.Sum(g => g.Attempts.Length);
}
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
    PendingReading? TargetPending, ProcessReading? Processes, int? HResult = null)
{
    public string? StubPreference { get; init; }
}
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

    internal static void Remember(string folder, ViewRow row, DcatGraph graph, DateTimeOffset packagesObservedAt)
    {
        if (row.AppUpdate is not { Confidence: "confirmed", TargetMain: {} target, Registrations: [var old] } app ||
            !OfferKey.TryRead(app.InstallOfferId ?? "", out var key) || key.UserSid != graph.Sid ||
            key.Scope != "CurrentUserOnly" || !ApplicationCatalog.Equal(old.Family, target.Family)) return;
        var root = new RevisionId(key.UpdateId, key.Revision);
        if (!graph.Roots.Contains(root) || graph.Issues.Any(issue => issue.Component is "BundledUpdates" or "UpdateIdentity")) return;
        var binding = new InstallBinding(key, old.FullName, target.FullName, target.Family, Fingerprint(root, graph.Edges)) {
            Preference = app.SelectionReason switch { "native_preference_stub" => "Stub", "native_preference_full" => "Full", _ => null }
        };
        var observed = packagesObservedAt < graph.ObservedAt ? packagesObservedAt : graph.ObservedAt;
        Write(Store(folder, key), current => ProjectBinding(current, binding, observed));
    }

    private static bool SameOffer(InstallBinding a, InstallBinding b) =>
        a.Offer == b.Offer && ApplicationCatalog.Equal(a.Family,b.Family) && a.Graph == b.Graph;

    private static bool SamePair(InstallBinding? a, InstallBinding? b) =>
        a == null || b == null ? a == b : SameOffer(a,b) && ApplicationCatalog.Equal(a.OldMain,b.OldMain) &&
        ApplicationCatalog.Equal(a.TargetMain,b.TargetMain);

    internal static bool IsCurrent(InstallRecord captured, InstallRecord? saved) =>
        saved == null ? captured.Binding == null && captured.Attempts.Length == 0 :
        saved.GenerationId == captured.GenerationId && SamePair(saved.Binding,captured.Binding);

    internal static InstallRecord ProjectBinding(InstallRecord? current, InstallBinding projected, DateTimeOffset observed)
    {
        if (current == null) return new(projected, []) { GenerationId=Guid.NewGuid(), BindingObservedAt=observed };
        var watermark = current.BindingObservedAt;
        var lastAttempt = current.Attempts.Max(a => (DateTimeOffset?)a.ObservedAt);
        if (watermark == null || lastAttempt > watermark) watermark=lastAttempt;
        if (watermark != null && observed <= watermark) return current;
        if (current.Binding is {} prior)
        {
            if (!SameOffer(prior, projected)) return current;
            if (SamePair(prior, projected))
                return current with { Binding=projected, BindingObservedAt=observed };
            if (current.Attempts.LastOrDefault()?.Operation == "packages_in_use" && ApplicationCatalog.Equal(prior.OldMain,projected.OldMain))
                return current;
        }
        var archive = new InstallGeneration(current.GenerationId,current.Binding,current.BindingObservedAt,current.Attempts);
        return new(projected,[]) { GenerationId=Guid.NewGuid(),BindingObservedAt=observed,History=[..current.History,archive] };
    }

    private static InstallRecord Write(AppSnapshotStore<InstallRecord> store, Func<InstallRecord?,InstallRecord> edit)
    {
        for (int index=0; ; index++)
        {
            var (generation,current)=store.Read();
            var next=edit(current);
            if (ReferenceEquals(next,current)) return next;
            try { store.Save(next,generation); return next; }
            catch (IOException) when (index<3) { Thread.Sleep(25*(index+1)); }
        }
    }

    private static InstallRecord EditAttempts(InstallRecord? current, InstallRecord captured, Func<InstallAttempt[],InstallAttempt[]> edit)
    {
        current ??= captured;
        if (IsCurrent(captured,current)) return current with { Attempts=edit(current.Attempts) };
        int index=Array.FindIndex(current.History,g => g.Id==captured.GenerationId && SamePair(g.Binding,captured.Binding));
        if (index<0)
        {
            // The first unbound native operation can complete after a concurrent initial projection.
            if (captured.Binding != null || captured.GenerationId != Guid.Empty)
                throw new InvalidDataException("The captured installation generation is missing from the receipt.");
            var first=new InstallGeneration(captured.GenerationId,null,null,edit(captured.Attempts));
            return current with { History=[..current.History,first] };
        }
        var history=current.History.ToArray();
        history[index]=history[index] with { Attempts=edit(history[index].Attempts) };
        return current with { History=history };
    }

    private static InstallRecord SaveAttempts(AppSnapshotStore<InstallRecord> store, InstallRecord captured, Func<InstallAttempt[],InstallAttempt[]> edit)
    {
        var saved=Write(store, current => EditAttempts(current,captured,edit));
        if (IsCurrent(captured,saved)) return saved;
        var archived=saved.History.Single(g=>g.Id==captured.GenerationId && SamePair(g.Binding,captured.Binding));
        return captured with { Attempts=archived.Attempts };
    }

    internal static InstallRecord Append(AppSnapshotStore<InstallRecord> store, InstallRecord captured, InstallAttempt attempt) =>
        SaveAttempts(store,captured,attempts=>[..attempts,attempt]);

    internal static InstallPostcondition Verify(InstallAttempt attempt, InstallReadback? status)
    {
        var state = status == null ? "readback_canceled" : status.State switch {
            "installed" when attempt.Operation=="succeeded" => "confirmed",
            "registration_pending" => "registration_pending",
            _ when attempt.Native.Reboot => "awaiting_reboot",
            _ when attempt.Operation=="succeeded" => "unconfirmed",
            _ => "not_confirmed"
        };
        var registration = status?.Registration;
        return new(status?.ObservedAt ?? DateTimeOffset.UtcNow,state,status?.State,status?.Wua.State,
            status?.Wua.Cached,status?.Wua.Installed,registration?.CurrentMains,registration?.OldPending?.Value,registration?.TargetPending?.Value);
    }

    internal static InstallAttempt[] AttachVerification(InstallAttempt[] attempts, Guid id, InstallPostcondition verification)
    {
        int index=Array.FindIndex(attempts,a=>a.Id==id);
        if (id==Guid.Empty || index<0) throw new InvalidDataException("Missing native attempt for installation readback.");
        if (attempts[index].Postcondition!=null) return attempts;
        var updated=attempts.ToArray();
        updated[index]=updated[index] with { Postcondition=verification };
        return updated;
    }

    internal static InstallRecord SaveVerification(AppSnapshotStore<InstallRecord> store, InstallRecord captured, Guid id,
        InstallPostcondition verification) => SaveAttempts(store,captured,attempts=>AttachVerification(attempts,id,verification));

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
            state == "registration_pending" ? "Save any open work. Close the identified app yourself, use it normally and read this exact offer again." :
            state == "old_main_registered" && last?.Operation == "succeeded" && wua is { Cached: true, Installed: false }
                ? "WUA still reports the cached root as uninstalled. Check the exact Main. If needed preview forced root preparation with apps download ROOT --install-root --force --dry-run." : null;
        return new(key, DateTimeOffset.UtcNow, state, record, wua, registration, next);
    }
}
