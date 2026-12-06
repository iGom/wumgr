using System.Runtime.InteropServices;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class NoticeTests
{
    private enum Setting { Enabled, DisabledForApplication, DisabledForUser, DisabledByGroupPolicy, DisabledByManifest }
    internal static Task Run()
    {
        const int missing = unchecked((int)0x80070490), denied = unchecked((int)0x80070005);
        foreach (var scenario in new[] { "warm","first","post-error","post-disabled","other","create-error","show-error","disabled","unknown" })
        foreach (var disabled in Enum.GetValues<Setting>().Where(s=>s!=Setting.Enabled))
        {
            var attempt = new NoticeAttempt();
            int reads=0, creates=0, sends=0;
            var id=Guid.NewGuid();
            Setting Read()
            {
                reads++;
                if (reads == 1 && scenario is "first" or "post-error" or "post-disabled") throw new COMException("missing",missing);
                if (scenario is "other" or "post-error") throw new COMException("denied",denied);
                return scenario switch { "disabled" or "post-disabled" => disabled, "unknown" => (Setting)99, _ => Setting.Enabled };
            }
            NoticeResult result;
            try { result=attempt.Deliver(id,Read,Setting.Enabled,
                () => { creates++; if (scenario == "create-error") throw new COMException("create",missing); return id; },
                toast => { sends++; if (toast != id) throw new InvalidOperationException(); if (scenario == "show-error") throw new COMException("show",missing); }); }
            catch (Exception e) { result=attempt.Failed(e); }
            bool first=scenario is "first" or "post-error" or "post-disabled";
            bool sent=first || scenario=="warm";
            bool blocked=scenario is "other" or "disabled" or "unknown";
            var phases=result.Phases!;
            if ((result.Status=="submitted")!=sent || reads!=(first?2:1) || creates!=(blocked?0:1) ||
                sends!=(blocked || scenario=="create-error"?0:1) || sent && result.ActivationId!=id.ToString("N") ||
                first != phases.Any(p=>p.Name=="Setting" && p.Outcome=="recoverable" && p.HResult=="0x80070490") ||
                scenario=="post-error" && !phases.Any(p=>p.Name=="Setting.afterShow" && p.HResult=="0x80070005") ||
                scenario=="show-error" && (result.Phase!="Show" || result.HResult!="0x80070490") ||
                scenario=="create-error" && result.Phase!="toast.create" || scenario=="other" && result.HResult!="0x80070005")
                throw new InvalidDataException("Notification scenario "+scenario);
        }
        return Task.CompletedTask;
    }
}
