using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;

namespace WuMgr.Core
{
    public static class GPO
    {
        static private string mWuGPO = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";

        public enum AUOptions
        {
            Default = 0, // Automatic
            Disabled = 1,
            Notification = 2,
            Download = 3,
            Scheduled = 4,
            ManagedByAdmin = 5
        }

        public static OperationResult ConfigAU(AUOptions option, int day = -1, int time = -1)
        {
            try
            {
                using var subKey = Registry.LocalMachine.CreateSubKey(mWuGPO + @"\AU", true);
                switch (option)
                {
                    case AUOptions.Default: //Automatic(default)
                        subKey.DeleteValue("NoAutoUpdate", false);
                        subKey.DeleteValue("AUOptions", false);
                        break;
                    case AUOptions.Disabled: //Disabled
                        subKey.SetValue("NoAutoUpdate", 1);
                        subKey.DeleteValue("AUOptions", false);
                        break;
                    case AUOptions.Notification: //Notification only
                        subKey.SetValue("NoAutoUpdate", 0);
                        subKey.SetValue("AUOptions", 2);
                        break;
                    case AUOptions.Download: //Download only
                        subKey.SetValue("NoAutoUpdate", 0);
                        subKey.SetValue("AUOptions", 3);
                        break;
                    case AUOptions.Scheduled: //Scheduled Installation
                        subKey.SetValue("NoAutoUpdate", 0);
                        subKey.SetValue("AUOptions", 4);
                        break;
                    case AUOptions.ManagedByAdmin: //Managed by Admin
                        subKey.SetValue("NoAutoUpdate", 0);
                        subKey.SetValue("AUOptions", 5);
                        break;
                }

                if (option == AUOptions.Scheduled)
                {
                    if (day != -1) subKey.SetValue("ScheduledInstallDay", day);
                    if (time != -1) subKey.SetValue("ScheduledInstallTime", time);
                }
                else
                {
                    subKey.DeleteValue("ScheduledInstallDay", false);
                    subKey.DeleteValue("ScheduledInstallTime", false);
                }
                return new(Outcome.Succeeded, []);
            }
            catch (Exception e)
            {
                AppLog.Line("ConfigAU: {0} (0x{1:X8})", e.Message, e.HResult);
                return OperationResult.Error(e);
            }
        }

        static public AUOptions GetAU(out int day, out int time)
        {
            AUOptions option = AUOptions.Default;
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(mWuGPO + @"\AU", false);
                object? value_no = subKey?.GetValue("NoAutoUpdate");
                if (value_no == null || (int)value_no == 0)
                {
                    object? value_au = subKey?.GetValue("AUOptions");
                    switch (value_au == null ? 0 : (int)value_au)
                    {
                        case 0: option = AUOptions.Default; break;
                        case 2: option = AUOptions.Notification; break;
                        case 3: option = AUOptions.Download; break;
                        case 4: option = AUOptions.Scheduled; break;
                        case 5: option = AUOptions.ManagedByAdmin; break;
                    }
                }
                else
                {
                    option = AUOptions.Disabled;
                }

                object? value_day = subKey?.GetValue("ScheduledInstallDay");
                day = value_day != null ? (int)value_day : 0;
                object? value_time = subKey?.GetValue("ScheduledInstallTime");
                time = value_time != null ? (int)value_time : 0;
            }
            catch (Exception e) { AppLog.Line("Read AU settings: {0}", e.Message); day = 0; time = 0; }
            return option;
        }

        public static OperationResult ConfigDriverAU(int option)
        {
            try
            {
                using var subKey = Registry.LocalMachine.CreateSubKey(mWuGPO, true);
                switch (option)
                {
                    case 0: // CheckState.Unchecked:
                        subKey.SetValue("ExcludeWUDriversInQualityUpdate", 1);
                        break;
                    case 2: // CheckState.Indeterminate:
                        subKey.DeleteValue("ExcludeWUDriversInQualityUpdate", false);
                        break;
                    case 1: // CheckState.Checked:
                        subKey.SetValue("ExcludeWUDriversInQualityUpdate", 0);
                        break;
                }
                return new(Outcome.Succeeded, []);
            }
            catch (Exception e)
            {
                AppLog.Line("ConfigDriverAU: {0} (0x{1:X8})", e.Message, e.HResult);
                return OperationResult.Error(e);
            }
        }

        static public int GetDriverAU()
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(mWuGPO, false);
                object? value_drv = subKey?.GetValue("ExcludeWUDriversInQualityUpdate");

                if (value_drv == null)
                    return 2; // CheckState.Indeterminate;
                else if ((int)value_drv == 1)
                    return 0; // CheckState.Unchecked;
                else //if ((int)value_drv == 0)
                    return 1; // CheckState.Checked
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return 2;
        }

        public static OperationResult HideUpdatePage(bool hide = true)
        {
            try
            {
                using var subKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", true);
                if (hide)
                    subKey.SetValue("SettingsPageVisibility", "hide:windowsupdate");
                else
                    subKey.DeleteValue("SettingsPageVisibility", false);
                return new(Outcome.Succeeded, []);
            }
            catch (Exception e)
            {
                AppLog.Line("HideUpdatePage: {0} (0x{1:X8})", e.Message, e.HResult);
                return OperationResult.Error(e);
            }
        }

        static public bool IsUpdatePageHidden()
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer");
                string? value = subKey?.GetValue("SettingsPageVisibility") as string;
                return value?.Contains("hide:windowsupdate", StringComparison.OrdinalIgnoreCase) == true;
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return false;
        }

        public static OperationResult BlockMS(bool block = true)
        {
            try
            {
                if (block)
                {
                    using var subKey = Registry.LocalMachine.CreateSubKey(mWuGPO, true);
                    subKey.SetValue("DoNotConnectToWindowsUpdateInternetLocations", 1);
                    subKey.SetValue("WUServer", "\" \"");
                    subKey.SetValue("WUStatusServer", "\" \"");
                    subKey.SetValue("UpdateServiceUrlAlternate", "\" \"");

                    using var subKey2 = Registry.LocalMachine.CreateSubKey(mWuGPO + @"\AU", true);
                    subKey2.SetValue("UseWUServer", 1);
                }
                else
                {
                    using var subKey = Registry.LocalMachine.CreateSubKey(mWuGPO, true);
                    subKey.DeleteValue("DoNotConnectToWindowsUpdateInternetLocations", false);
                    subKey.DeleteValue("WUServer", false);
                    subKey.DeleteValue("WUStatusServer", false);
                    subKey.DeleteValue("UpdateServiceUrlAlternate", false);

                    using var subKey2 = Registry.LocalMachine.CreateSubKey(mWuGPO + @"\AU", true);
                    subKey2.DeleteValue("UseWUServer", false);
                }
                return new(Outcome.Succeeded, []);
            }
            catch (Exception e)
            {
                AppLog.Line("BlockMS: {0} (0x{1:X8})", e.Message, e.HResult);
                return OperationResult.Error(e);
            }
        }

        static public int GetBlockMS()
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(mWuGPO, false);

                object? value_block = subKey?.GetValue("DoNotConnectToWindowsUpdateInternetLocations");

                using var subKey2 = Registry.LocalMachine.OpenSubKey(mWuGPO + @"\AU", false);
                object? value_wsus = subKey2?.GetValue("UseWUServer");

                if ((value_block != null && (int)value_block == 1) && (value_wsus != null && (int)value_wsus == 1))
                    return 1; // CheckState.Checked;
                else if ((value_block == null || (int)value_block == 0) && (value_wsus == null || (int)value_wsus == 0))
                    return 0; // CheckState.Unchecked;
                else
                    return 2; // CheckState.Indeterminate;
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return 2;
        }

        public static OperationResult SetStoreAU(bool disable)
        {
            try
            {
                using var subKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\WindowsStore", true);
                //var subKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate", true);
                if (disable)
                    subKey.SetValue("AutoDownload", 2);
                else
                    subKey.DeleteValue("AutoDownload", false); // subKey.SetValue("AutoDownload", 4);
                return new(Outcome.Succeeded, []);
            }
            catch (Exception e)
            {
                AppLog.Line("SetStoreAU: {0} (0x{1:X8})", e.Message, e.HResult);
                return OperationResult.Error(e);
            }
        }

        static public bool GetStoreAU()
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\WindowsStore", false);
                //var subKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate");
                object? value_block = subKey?.GetValue("AutoDownload");
                return (value_block != null && (int)value_block == 2);
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return false;
        }

        public static OperationResult DisableAU(bool disable)
        {
            var changes = new[] {
                ("UsoSvc", disable ? ServiceStartMode.Disabled : ServiceStartMode.Automatic),
                ("WaaSMedicSvc", disable ? ServiceStartMode.Disabled : ServiceStartMode.Manual)
            };
            var results = new List<ItemResult>();
            foreach (var (service, mode) in changes)
            {
                try { ConfigSvc(service, mode); results.Add(new(null, Outcome.Succeeded, Detail: service)); }
                catch (Exception e)
                {
                    AppLog.Line("{0}: {1} (0x{2:X8})", service, e.Message, e.HResult);
                    results.Add(new(null, Outcome.Failed, e.HResult, service + ": " + e.Message));
                }
            }
            return OperationResult.FromItems(results);
        }

        private static void ConfigSvc(string name, ServiceStartMode mode)
        {
            using var svc = new ServiceController(name);
            try
            {
                if (mode == ServiceStartMode.Disabled && svc.Status == ServiceControllerStatus.Running)
                {
                    svc.Stop();
                }

                // Note: for UsoSvc and for WaaSMedicSvc this call fails with an access error so we have to set the registry
                //ServiceHelper.ChangeStartMode(svc, mode);
            }
            catch (Exception e) { AppLog.Line("Stopping {0}: {1}", name, e.Message); }

            using var subKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.SetValue | RegistryRights.ChangePermissions | RegistryRights.TakeOwnership);
            if (subKey == null)
            {
                AppLog.Line("Service {0} does not exist", name);
                return;
            }

            subKey.SetValue("Start", (int)mode);

            var ac = subKey.GetAccessControl();
            AuthorizationRuleCollection rules = ac.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)); // get as SID not string
            // cleanup old roule
            foreach (RegistryAccessRule rule in rules)
            {
                if (rule.IdentityReference.Value.Equals("S-1-5-18"))
                    ac.RemoveAccessRule(rule);
            }
            // Note: windows tryes to re enable this services so we need to remove system write access
            if (mode == ServiceStartMode.Disabled) // add new rule
                ac.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier("S-1-5-18"), RegistryRights.FullControl, AccessControlType.Deny));
            subKey.SetAccessControl(ac);
        }

        static public bool GetDisableAU()
        {
            return IsSvcDisabled("UsoSvc") && IsSvcDisabled("WaaSMedicSvc");
        }

        static public bool IsSvcDisabled(string name)
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, false);
                return subKey == null || (Convert.ToInt32(subKey.GetValue("Start", -1)) == (int)ServiceStartMode.Disabled);
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return false;
        }

        public enum Respect
        {
            Unknown = 0,
            Full, // Win 7, 8, 10 Ent/Edu/Svr
            Partial, // Win 10 Pro
            None // Win 10 Home
        }

        static public Respect GetRespect()
        {
            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false);
                if(subKey == null)
                    return Respect.Unknown;
                //string edition = subKey.GetValue("EditionID", "").ToString();
                string name = subKey.GetValue("ProductName") as string ?? "";
                string type = subKey.GetValue("InstallationType") as string ?? "";

                if (name.Contains("Education") || name.Contains("Enterprise"))
                    return Respect.Full;

                if (type.Equals("Client", StringComparison.CurrentCultureIgnoreCase))
                {
                    if (name.Contains("Pro"))
                        return Respect.Partial;
                    if (name.Contains("Home"))
                        return Respect.None;
                }
            }
            catch (Exception e) { AppLog.Line("Read Windows policy: {0}", e.Message); }
            return Respect.Unknown;
        }
    }
}
