namespace WuMgr.Core.Management;

public sealed record PolicyEditor(string[] Choices,string? Current,int? Day,int? Hour,string? CurrentUrl)
{
    internal static PolicyEditor Read(string name,IReadOnlyDictionary<PolicyTarget,PolicyValue> observed)
    {
        var choices=PolicyCatalog.Choices[name];
        var au=PolicyCatalog.Au;
        string? Value(string path,string field)=>observed.GetValueOrDefault(new("LocalGPO",path,field))?.Data;
        int? Number(string key,int max)=>int.TryParse(Value(au,key),out int n) && n>=0 && n<=max ? n : null;
        string? current=null,url=null;
        if (name=="wsus") url=Value(PolicyCatalog.Wu,"WUServer");
        if (name=="hide-page" && observed.Values.SingleOrDefault() is {} setting) {
            if (setting.Type=="Absent") current="default";
            else if (setting.Data?.StartsWith("hide:",StringComparison.OrdinalIgnoreCase)==true &&
                setting.Data[5..].Split(';').Contains("windowsupdate",StringComparer.OrdinalIgnoreCase)) current="hide";
        }
        else if(name!="pfn") foreach(string choice in choices) {
            var concrete=name=="wsus" && choice!="default" ? url : choice;
            if(concrete==null) continue;
            var fields=PolicyCatalog.Settings(name,concrete,null).Where(s=>s.Desired!=null).ToArray();
            if(fields.Length>0 && fields.All(s=>observed.TryGetValue(s.Target,out var v) && v==s.Desired)) { current=choice;break; }
        }
        return new(choices,current,Number("ScheduledInstallDay",7),Number("ScheduledInstallTime",23),url);
    }
}
