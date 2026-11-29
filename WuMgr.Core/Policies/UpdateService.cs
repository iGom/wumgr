using System.ServiceProcess;

namespace WuMgr.Core;

public static class UpdateService
{
    public static bool Running()
    {
        using var service = new ServiceController("wuauserv");
        return service.Status == ServiceControllerStatus.Running;
    }

    public static (string Status,string StartMode) Describe()
    {
        using var service = new ServiceController("wuauserv");
        return (service.Status.ToString(),service.StartType.ToString());
    }

    public static void SetEnabled(bool enabled)
    {
        using var service = new ServiceController("wuauserv");
        if (enabled)
        {
            if (service.Status == ServiceControllerStatus.Running) return;
            ServiceHelper.ChangeStartMode(service, ServiceStartMode.Manual);
            service.Start();
        }
        else
        {
            if (service.Status == ServiceControllerStatus.Running) service.Stop();
            ServiceHelper.ChangeStartMode(service, ServiceStartMode.Disabled);
        }
    }
}
