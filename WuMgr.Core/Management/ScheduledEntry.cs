namespace WuMgr.Core.Management;

public static class ScheduledEntry
{
    public static string? ActivationWorkspace(string uri) => UserNotice.ActivationWorkspace(uri);

    public static async Task<int> Run(string[] args)
    {
        if (args is not ["jobs","check","--non-interactive","--scheduled","--workspace",var path] ||
            !Path.IsPathFullyQualified(path)) return 2;
        Reply result;
        try
        {
            await using var session = new ManagementSession(path);
            result = await session.ExecuteAsync(new(ActionId.BackgroundScan) { NonInteractive = true, Scheduled = true });
        }
        catch (Exception e) { result = Reply.Error(e); }
        if (result.Data is not JobReport)
        {
            var jobs = new BackgroundJobs(new Workspace(path));
            jobs.Record(new(DateTimeOffset.UtcNow,"scheduled",result.ExitCode,result.Message,null,new("skipped","scan unavailable")));
        }
        return result.ExitCode;
    }
}
