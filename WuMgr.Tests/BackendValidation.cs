using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using WuMgr.Core;

namespace WuMgr.Tests;

// Owner-operated observer. The build workflow only compiles and packages this entry point.
internal static class BackendValidation
{
    private sealed record Observation(string Name, string Status, object? Value);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    internal static async Task<int> Run(string output)
    {
        var steps = new List<Observation>();
        void Record(string label, bool success, object? value) => steps.Add(new(label, success ? "PASS" : "FAIL", value));
        void Result(string label, OperationResult result) => Record(label, result.Status == Outcome.Succeeded, new {
            result.Status, result.Detail, HResult = result.HResult is int hr ? $"0x{hr:X8}" : null });
        var scratch = Directory.CreateTempSubdirectory("wumgr-stage04-");
        var manager = new UpdateManager(scratch.FullName, "WuMgr.Stage04.Owner");
        UpdateManager? reopened = null;
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        try
        {
            Record("win-x64 client floor", RuntimeInformation.ProcessArchitecture == Architecture.X64
                && RuntimeInformation.OSArchitecture == Architecture.X64 && OperatingSystem.IsWindowsVersionAtLeast(10,0,26100),
                new { OS = Environment.OSVersion.Version.ToString(), Runtime = RuntimeInformation.FrameworkDescription });
            var init = await manager.InitializeAsync(false, deadline.Token);
            Result("Initialize backend", init);
            Record("Registered WUA sources", manager.Sources.Count > 0 && manager.Sources.All(s => Guid.TryParse(s.Id, out _)),
                manager.Sources.Select(s => new { s.Id, s.Managed, s.Default }).ToArray());
            if (!manager.Active) throw new InvalidOperationException("WUA session did not initialize.");
            Result("Refresh ordered history", await manager.RefreshHistoryAsync(deadline.Token));
            Record("History state", manager.Snapshot.History.All(h => h.State == MsUpdate.UpdateState.History), new { Count = manager.Snapshot.History.Length });
            var search = await manager.SearchAsync(new(LocalMetadata: true), token: deadline.Token);
            Result("Search local WUA metadata", search);
            if (!manager.HasLiveInventory) throw new InvalidOperationException("No live scan completed.");
            var offers = manager.Snapshot.Offers;
            var ids = offers.Select(o => o.Identity).ToArray();
            Record("Scoped revisions and separate lists", ids.Distinct().Count() == offers.Length
                && ids.All(id => id != null && id.UpdateId != Guid.Empty && id.Revision >= 0
                    && id.UserSid.Length > 0 && id.Service.Length > 0 && id.Scope == "Default")
                && offers.All(o => o.State is MsUpdate.UpdateState.Pending or MsUpdate.UpdateState.Installed or MsUpdate.UpdateState.Hidden),
                new { Offers = offers.Length, ByState = offers.GroupBy(o => o.State).ToDictionary(g => g.Key.ToString(), g => g.Count()) });
            reopened = new UpdateManager(scratch.FullName, "WuMgr.Stage04.Cache");
            Result("Reopen session with saved inventory", await reopened.InitializeAsync(true, deadline.Token));
            Record("Reload preserves rows and requires fresh scan for actions",
                File.Exists(Path.Combine(manager.DownloadDirectory,"inventory.v1.json")) && !reopened.HasLiveInventory
                    && reopened.Snapshot.Offers.Select(o => o.Identity).SequenceEqual(ids),
                new { Reopened = reopened.Snapshot.Offers.Length, reopened.HasLiveInventory });
        }
        catch (Exception e) { Record("Diagnostic exception", false, new { e.Message, HResult = $"0x{e.HResult:X8}" }); }
        finally
        {
            if (reopened != null) Result("Close reopened session", await reopened.CloseSessionAsync());
            Result("Close original session", await manager.CloseSessionAsync());
            try { scratch.Delete(true); } catch (IOException e) { Record("Remove private test cache", false, e.Message); }
            catch (UnauthorizedAccessException e) { Record("Remove private test cache", false, e.Message); }
            File.WriteAllText(output, JsonSerializer.Serialize(new { Steps = steps }, Json));
        }
        return steps.All(s => s.Status == "PASS") ? 0 : 1;
    }
}
