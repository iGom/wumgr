using System.Globalization;
using System.Net;
using System.Text;
using WuMgr.Core;

namespace WuMgr.UnitTests;

// Only managed domain code, temporary user data and an in-memory HTTP handler are exercised here.
internal static class Program
{
    private static readonly UpdateIdentity Id = new("service-a", Guid.Parse("b0680ba1-e45a-4382-b48b-db9bdd09329a"), 1, "user-a","Default");
    private static MsUpdate Offer(UpdateIdentity? id) => new() { Identity = id, KB = "KBUnknown", State = MsUpdate.UpdateState.Pending };
    private static void Assert(bool value) { if (!value) throw new InvalidDataException("Unexpected test result."); }
    private static async Task Throws<T>(Func<Task> run) where T : Exception
    {
        try { await run(); }
        catch (T) { return; }
        throw new InvalidDataException("Expected " + typeof(T).Name);
    }

    public static async Task<int> Main(string[] args)
    {
        if (args is ["--journal-unit-child",var directory,var action,var phase]) return JournalCrashTests.Child(directory,action,phase);
        if (args.Length != 0) return 2;
        var tests = new (string Name, Func<Task> Run)[] {
            ("Context menu targets only applicable row operations and typed AU reads ignore residual schedules", InteractionTests.Run),
            ("LTSC native successful Full installation retains failed readback before later recovery", InstallPostconditionTests.Run),
            ("LTSC 981c27d Full to Stub receipt generations, stale and concurrent results", InstallGenerationTests.Run),
            ("CU35–37 deferred registration retains failed WUA history across native readbacks", DeferredRegistrationTests.Run),
            ("Owner CU01/CU04 exact Full/Stub variants and FE3 publication fallback", BundleVariantTests.Run),
            ("Owner input diagnostic retains only allowlisted complete function-key sequences", OwnerKeySequences),
            ("WUA 45-offer projection isolates native getters and missing identity and preserves nullable state", ProjectionTests.Run),
            ("Owner CU-02A raw XML separates successful HTTP from exact Terminal and Runtime2 files", CatalogRetest.Run),
            ("Metadata-only transport, cancellation, forbidden and offline cache misses", CatalogTransportTests.Run),
            ("FIX-21 exact FE3 applicability fragment binding and preference serialization", CatalogApplicabilityTests.Run),
            ("Real catalog fixtures join only three WUA revisions and preserve main, bundle and framework versions", CatalogUpdateTests.Run),
            ("Owner classic and MumX servicing observations preserve fields and verification guards", MumxTests.Run),
            ("CBS parent identity, protected components, state and reboot codes", CbsTests.Run),
            ("WUA download deadlines, provider completion and bounded cleanup", DownloadDeadlineTests.Run),
            ("WPN first-use, disabled settings, warm, unrelated failures and post-Show diagnostics", NoticeTests.Run),
            ("Cache preserves revisions, sources, users, history and account IDs", CacheRoundTrip),
            ("Competing and stale writers preserve complete snapshots", CompetingWriters),
            ("Failed, aborted and skipped WUA indices map to submitted identities", PartialBatch),
            ("Exclusive installations preserve selection order in separate batches", ExclusiveBatch),
            ("Conflicting operations return Busy, cancellation and errors release the gate", Gate),
            ("Failed HTTP response does not promote a stale package", StaleDownload),
            ("Canceled or truncated response leaves original bytes and no temporary file", InterruptedTransfer),
            ("A failed second payload leaves only the completed revision installable", MultiplePayloads),
            ("Server-supplied paths and Windows device names remain inside the package folder", DownloadNames),
            ("Installer failure, restart required and restart initiated retain their exit codes", InstallerExitCodes),
            ("Only confirmed per-revision WUA results change the displayed state", ConfirmedState)
        }.Concat(TerminalContracts.Cases()).Concat(ApplicationTests.Cases()).Concat(CapturedCatalogTests.Cases()).Concat(ScopeTests.Cases()).Concat(PayloadTests.Cases()).Concat(PolicyTests.Cases()).Concat(HardeningTests.Cases()).Concat(JournalCrashTests.Cases()).Concat(RemediationTests.Cases()).ToArray();
        int failed = 0;
        foreach (var test in tests)
        {
            try { await test.Run(); Console.WriteLine("PASS " + test.Name); }
            catch (Exception e) { ++failed; Console.Error.WriteLine("FAIL " + test.Name + ": " + e); }
        }
        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }

    private static Task OwnerKeySequences()
    {
        Assert(WuMgr.Tui.TerminalInputHost.UsesVt("wt",false) && !WuMgr.Tui.TerminalInputHost.UsesVt("wt",true) &&
            !WuMgr.Tui.TerminalInputHost.UsesVt(null,false));
        var au=WuMgr.Core.Management.PolicyEditor.Read("au",new Dictionary<WuMgr.Core.Management.PolicyTarget,WuMgr.Core.Management.PolicyValue> {
            [new("LocalGPO",WuMgr.Core.Management.PolicyCatalog.Au,"NoAutoUpdate")]=WuMgr.Core.Management.PolicyValue.Number(0),
            [new("LocalGPO",WuMgr.Core.Management.PolicyCatalog.Au,"AUOptions")]=WuMgr.Core.Management.PolicyValue.Number(4),
            [new("LocalGPO",WuMgr.Core.Management.PolicyCatalog.Au,"ScheduledInstallDay")]=WuMgr.Core.Management.PolicyValue.Number(7),
            [new("LocalGPO",WuMgr.Core.Management.PolicyCatalog.Au,"ScheduledInstallTime")]=WuMgr.Core.Management.PolicyValue.Number(23)
        });
        Assert(au.Current=="scheduled" && au.Day==7 && au.Hour==23 && au.Choices.Contains("managed"));
        var parser = new WuMgr.Tui.OwnerSortKeySequence();
        var seen = new List<string>();
        foreach (char ch in "private input\u001b[7;3R\u001bOR\u001b[13~\u001b[1;5R\u001b[incomplete\u001bOQ\u001b\u001b[13;5~")
            if (parser.Feed(ch) is {} token) seen.Add(token);
        Assert(seen.SequenceEqual(["SS3-R", "CSI-13~", "CSI-1;5R", "SS3-Q", "CSI-13;5~"]));
        Assert(WuMgr.Tui.OwnerSortKeySequence.Identify("private input") == null);
        return Task.CompletedTask;
    }

    private static Task CacheRoundTrip() => WithDirectory(dir =>
    {
        var cache = new InventoryCache(dir);
        var ids = new[] { Id, Id with { Revision = 2 }, Id with { Service = "other" }, Id with { UserSid = "other" }, Id with { Scope = "other" } };
        var inventory = new Inventory([.. ids.Select(Offer)], [Offer(Id) with { State = MsUpdate.UpdateState.History, ApplicationID = "client" }]);
        var version = cache.Write(inventory,null);
        var loaded = cache.Read();
        Assert(loaded.Version == version && loaded.Inventory.Offers.Select(o => o.Identity).SequenceEqual(ids));
        Assert(loaded.Inventory.History.Single().ApplicationID == "client");
        return Task.CompletedTask;
    });

    private static Task CompetingWriters() => WithDirectory(async dir =>
    {
        var cache = new InventoryCache(dir);
        var initial = cache.Write(Inventory.Empty,null);
        using var go = new ManualResetEventSlim();
        async Task<bool> Writer(int rev) => await Task.Run(() =>
        {
            go.Wait();
            try { new InventoryCache(dir).Write(new([Offer(Id with { Revision = rev })],[]), initial); return true; }
            catch (IOException) { return false; }
        });
        var a = Writer(2); var b = Writer(3); go.Set();
        Assert((await Task.WhenAll(a,b)).Count(won => won) == 1);
        var saved = cache.Read();
        Assert(saved.Inventory.Offers.Single().Identity!.Revision is 2 or 3);
        await Throws<IOException>(() => Task.FromResult(cache.Write(Inventory.Empty,initial)));
        Assert(cache.Version() == saved.Version && !Directory.EnumerateFiles(dir,"*.tmp").Any());
    });

    private static Task PartialBatch()
    {
        var second = Id with { Revision = 2 }; var third = Id with { Service = "second-source" };
        var rows = UpdateBatch.Results([Offer(Id),Offer(second),Offer(third)],i => i switch {
            0 => (Outcome.Succeeded,0,true), 1 => (Outcome.Failed,-2147024891,false), _ => (Outcome.Canceled,0,false) }).ToList();
        rows.Add(new(null,Outcome.Skipped));
        var result = OperationResult.FromItems(rows);
        Assert(result.Status == Outcome.Partial && result.Reboot && result.Items[1].Identity == second && result.Items[1].HResult == -2147024891);
        Assert(result.Items[2].Identity == third && result.Items[2].Status == Outcome.Canceled && result.Items[3].Status == Outcome.Skipped);
        var isolated = UpdateBatch.Results([Offer(Id),Offer(second)], i => i == 0 ? throw new IOException() : (Outcome.Succeeded,0,false)).ToArray();
        Assert(isolated[0].HResult != null && isolated[1].Status == Outcome.Succeeded);
        Assert(OperationResult.FromItems([]).Status == Outcome.Skipped);
        return Task.CompletedTask;
    }

    private static Task ExclusiveBatch()
    {
        var rows = Enumerable.Range(1,5).Select(i => Offer(Id with { Revision = i }) with {
            Attributes = i is 2 or 3 ? (int)MsUpdate.UpdateAttr.Exclusive : 0 }).ToList();
        var groups = UpdateBatch.InstallationGroups(rows).ToList();
        Assert(groups.Select(g => g.Count).SequenceEqual([1,1,1,2]) && groups.SelectMany(g => g).SequenceEqual(rows));
        return Task.CompletedTask;
    }

    private static async Task Gate()
    {
        var gate = new OperationGate();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancel = new CancellationTokenSource();
        var first = gate.Run(async () => { started.SetResult(); await finish.Task.WaitAsync(cancel.Token); return new(Outcome.Succeeded,[]); }, cancel.Token);
        await started.Task;
        Assert((await gate.Run(() => throw new InvalidOperationException(), default)).Status == Outcome.Busy);
        cancel.Cancel();
        Assert((await first).Status == Outcome.Canceled && !gate.Busy);
        Assert((await gate.Run(() => throw new InvalidDataException("bad data"),default)).HResult != null && !gate.Busy);
        Assert((await gate.Run(() => Task.FromResult(new OperationResult(Outcome.Succeeded,[])), default)).Status == Outcome.Succeeded);
    }

    private sealed class FakeHttp(Func<HttpRequestMessage,HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(response(request)); }
    }
    private static Task StaleDownload() => WithDirectory(async dir =>
    {
        bool ok = true;
        using var client = new HttpClient(new FakeHttp(_ => new HttpResponseMessage(ok ? HttpStatusCode.OK : HttpStatusCode.NotFound)
            { Content = new ByteArrayContent([1,2,3]) }));
        var manual = new ManualPackages(dir,new PackageTransfer(client));
        var item = Offer(Id) with { Downloads = ["https://fixture.invalid/file.cab"] };
        Assert((await manual.Download(item,_ => {},default)).Status == Outcome.Succeeded && manual.IsReady(Id));
        ok = false;
        await Throws<HttpRequestException>(() => manual.Download(item,_ => {},default));
        Assert(!manual.IsReady(Id) && File.Exists(Directory.EnumerateFiles(dir,"file.cab",SearchOption.AllDirectories).Single()));
    });

    private static Task InterruptedTransfer() => WithDirectory(async dir =>
    {
        var path = Path.Combine(dir,"file.cab");
        await File.WriteAllBytesAsync(path,[7,8]);
        using var client = new HttpClient(new FakeHttp(_ => {
            var content = new ByteArrayContent([1,2,3]); content.Headers.ContentLength = 9;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }));
        var transfer = new PackageTransfer(client);
        var uri = new Uri("https://fixture.invalid/file.cab");
        await Throws<InvalidDataException>(() => transfer.Get(uri,dir,null,null,default));
        using var cancel = new CancellationTokenSource();
        await Throws<OperationCanceledException>(() => transfer.Get(uri,dir,null,p => cancel.Cancel(),cancel.Token));
        Assert((await File.ReadAllBytesAsync(path)).SequenceEqual(new byte[] {7,8}) && !Directory.EnumerateFiles(dir,"*.part").Any());
    });

    private static Task MultiplePayloads() => WithDirectory(async dir =>
    {
        using var client = new HttpClient(new FakeHttp(r => new HttpResponseMessage(r.RequestUri!.AbsolutePath == "/missing" ?
            HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = new ByteArrayContent([1]) }));
        var packages = new ManualPackages(dir, new PackageTransfer(client));
        var first = Offer(Id) with { Downloads = ["https://fixture.invalid/one.cab"] };
        await packages.Download(first, _ => {}, default);
        var next = first with { Identity = Id with { Revision = 2 }, Downloads = [..first.Downloads, "https://fixture.invalid/missing"] };
        await Throws<HttpRequestException>(() => packages.Download(next, _ => {}, default));
        // Check eligibility only. No installer is started by this test.
        Assert(packages.IsReady(Id) && !packages.IsReady(next.Identity!));
    });

    private static Task DownloadNames() => WithDirectory(async dir =>
    {
        string offered = "../outside/Payload.cab";
        using var client = new HttpClient(new FakeHttp(_ => {
            var content = new ByteArrayContent([1]);
            content.Headers.ContentDisposition = new("attachment") { FileNameStar = offered };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }));
        var transfer = new PackageTransfer(client);
        foreach (var (raw, expected) in new[] { (offered, "Payload.cab"), ("NUL.exe", "download.bin"),
            ("lpt1.log", "download.bin"), ("../", "download.bin"), ("bad:name.msi", "download.bin") })
        {
            offered = raw;
            var actual = await transfer.Get(new Uri("https://fixture.invalid/file"), dir, null, null, default);
            Assert(actual == Path.Combine(dir, expected));
        }
    });

    private static Task ConfirmedState()
    {
        var other = Id with { Revision = 2 };
        var result = OperationResult.FromItems([new(Id, Outcome.Succeeded), new(other, Outcome.Failed)]);
        var rows = UpdateBatch.Apply([Offer(Id), Offer(other)], UpdateAction.Download, result);
        Assert(rows[0].Attributes == (int)MsUpdate.UpdateAttr.Downloaded && rows[1].Attributes == 0);
        rows = UpdateBatch.Apply(rows, UpdateAction.Install, result);
        Assert(rows[0].State == MsUpdate.UpdateState.Installed && rows[1].State == MsUpdate.UpdateState.Pending);
        rows = UpdateBatch.Apply(rows, UpdateAction.Hide, result);
        Assert(rows[0].State == MsUpdate.UpdateState.Hidden);
        rows = UpdateBatch.Apply(rows, UpdateAction.Unhide, result);
        Assert(rows[0].State == MsUpdate.UpdateState.Installed);
        Assert(UpdateBatch.Apply([Offer(Id)], UpdateAction.ManualDownload, result)[0].Attributes == 0);
        var awaitingRestart = OperationResult.FromItems([new(Id, Outcome.Succeeded, Reboot: true)]);
        Assert(UpdateBatch.Apply([Offer(Id)], UpdateAction.Install, awaitingRestart)[0].State == MsUpdate.UpdateState.Pending);
        return Task.CompletedTask;
    }

    private static Task InstallerExitCodes()
    {
        foreach (var (code, status, reboot) in new[] { (0, Outcome.Succeeded, false), (1, Outcome.Failed, false),
            (1603, Outcome.Failed, false), (3010, Outcome.Succeeded, true), (1641, Outcome.Succeeded, true) })
        {
            var result = ManualPackages.ProcessResult(Id, code);
            Assert(result.Status == status && result.Reboot == reboot && result.ExitCode == code && result.Identity == Id);
        }
        return Task.CompletedTask;
    }

    private static async Task WithDirectory(Func<string,Task> test)
    {
        var root = Directory.CreateTempSubdirectory("wumgr-unit-");
        try { await test(root.FullName); }
        finally { root.Delete(true); }
    }
}
