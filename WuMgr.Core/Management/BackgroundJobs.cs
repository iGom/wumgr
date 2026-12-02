using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using TaskScheduler;

namespace WuMgr.Core.Management;
internal sealed record JobReport(DateTimeOffset At, string Source, int ExitCode, string Message, int? Pending, NoticeResult? Notification = null);
internal sealed class BackgroundJobs(Workspace workspace)
{
    private string Reports => Path.Combine(workspace.Root, "Jobs");
    private static string TaskName => "WuMgr Check " + Caller.Sid;

    private static (ITaskService Service, ITaskFolder Folder) Connect()
    {
        var scheduler = new TaskScheduler.TaskScheduler();
        scheduler.Connect();
        return (scheduler, scheduler.GetFolder(@"\"));
    }

    internal IReadOnlyList<ViewRow> List()
    {
        var rows = new List<ViewRow>();
        try
        {
            var task = Connect().Folder.GetTask(TaskName);
            rows.Add(new("schedule", "Current-user scheduled check", task.State.ToString(), Source: task.Path, Date: task.NextRunTime));
        }
        catch (Exception e)when (e.HResult == unchecked((int)0x80070002) || e is FileNotFoundException)
        {
            rows.Add(new("schedule", "Current-user scheduled check", "Not scheduled"));
        }

        if (Directory.Exists(Reports))
            foreach (var file in Directory.EnumerateFiles(Reports, "*.json").OrderDescending().Take(25))
            {
                using var stream = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete);
                var r = JsonSerializer.Deserialize<JobReport>(stream, OutputFormat.Json);
                if (r != null)
                    rows.Add(new(Path.GetFileNameWithoutExtension(file), "Background scan", r.Message, r.ExitCode.ToString(), r.Source, Date: r.At.LocalDateTime, Size: r.Pending, Rule:r.Notification == null ? null : JsonSerializer.Serialize(r.Notification,OutputFormat.Json)));
            }

        return rows;
    }

    internal void Set(string frequency)
    {
        var(scheduler, folder) = Connect();
        string sid = Caller.Sid;
        if (frequency == "off")
        {
            try
            {
                folder.DeleteTask(TaskName, 0);
            }
            catch (Exception e)when (e.HResult == unchecked((int)0x80070002))
            {
            }

            UserNotice.Remove();
            return;
        }

        var task = scheduler.NewTask(0);
        task.RegistrationInfo.Description = "WuMgr background update check for the signed-in user.";
        task.Principal.UserId = sid;
        task.Principal.RunLevel = _TASK_RUNLEVEL.TASK_RUNLEVEL_LUA;
        task.Principal.LogonType = _TASK_LOGON_TYPE.TASK_LOGON_INTERACTIVE_TOKEN;
        var now = DateTime.Now.AddMinutes(1);
        ITrigger trigger;
        switch (frequency)
        {
            case "daily":
                var daily = (IDailyTrigger)task.Triggers.Create(_TASK_TRIGGER_TYPE2.TASK_TRIGGER_DAILY);
                daily.DaysInterval = 1;
                trigger = daily;
                break;
            case "weekly":
                var weekly = (IWeeklyTrigger)task.Triggers.Create(_TASK_TRIGGER_TYPE2.TASK_TRIGGER_WEEKLY);
                weekly.WeeksInterval = 1;
                weekly.DaysOfWeek = (short)(1 << (int)now.DayOfWeek);
                trigger = weekly;
                break;
            case "monthly":
                var monthly = (IMonthlyTrigger)task.Triggers.Create(_TASK_TRIGGER_TYPE2.TASK_TRIGGER_MONTHLY);
                monthly.MonthsOfYear = 4095;
                monthly.DaysOfMonth = 1 << (Math.Min(now.Day, 28) - 1);
                trigger = monthly;
                break;
            case "logon":
                var logon = (ILogonTrigger)task.Triggers.Create(_TASK_TRIGGER_TYPE2.TASK_TRIGGER_LOGON);
                logon.UserId = sid;
                trigger = logon;
                break;
            default:
                throw new ArgumentException("Expected daily, weekly, monthly or logon.");
        }

        trigger.StartBoundary = now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        task.Settings.StartWhenAvailable = true;
        task.Settings.MultipleInstances = _TASK_INSTANCES_POLICY.TASK_INSTANCES_IGNORE_NEW;
        task.Settings.ExecutionTimeLimit = "PT2H";
        if (int.TryParse(workspace.Get("idle-minutes"), out var idle) && idle > 0)
        {
            task.Settings.RunOnlyIfIdle = true;
            task.Settings.IdleSettings.IdleDuration = $"PT{idle}M";
            task.Settings.IdleSettings.WaitTimeout = "P1D";
            task.Settings.IdleSettings.StopOnIdleEnd = false;
        }

        var action = (IExecAction)task.Actions.Create(_TASK_ACTION_TYPE.TASK_ACTION_EXEC);
        action.Path = Path.Combine(AppContext.BaseDirectory,"wumgr-jobs.exe");
        if (!File.Exists(action.Path)) throw new FileNotFoundException("Missing windowless job host.",action.Path);
        action.Arguments = "jobs check --non-interactive --scheduled --workspace " + Quote(workspace.Root);
        folder.RegisterTaskDefinition(TaskName, task, 6, sid, null, _TASK_LOGON_TYPE.TASK_LOGON_INTERACTIVE_TOKEN);
    }

    // Task Scheduler takes a Windows command line. Double trailing backslashes before the closing quote.
    private static string Quote(string path) => "\"" + path.TrimEnd('\\') + new string ('\\', 2 * (path.Length - path.TrimEnd('\\').Length)) + "\"";
    internal string Record(JobReport report,string? existing = null)
    {
        Directory.CreateDirectory(Reports);
        string file = existing ?? Path.Combine(Reports, $"{report.At.UtcDateTime:yyyyMMddTHHmmssfffffff}-{Guid.NewGuid():N}.json");
        string tmp = file + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(report, OutputFormat.Json));
            File.Move(tmp,file,overwrite:existing != null);
            return file;
        }
        finally
        {
            File.Delete(tmp);
        }
    }
}
