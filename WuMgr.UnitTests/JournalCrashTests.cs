using System.Diagnostics;
using System.Text.Json;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

// Real loss of a unit-test process with a file-backed fake provider. No Windows integration is loaded.
internal static class JournalCrashTests
{
    private sealed class Fixture(string dir,string? point = null) : IPolicyAccess, IPolicyJournal
    {
        private bool wrote;
        private void Barrier(string stage)
        {
            if (point != stage) return;
            Console.WriteLine(stage);
            Console.Out.Flush();
            Thread.Sleep(TimeSpan.FromSeconds(30));
            throw new TimeoutException("Test parent did not terminate the worker.");
        }

        private void Persist<T>(string name,T obj)
        {
            string dest=Path.Combine(dir,name), temp=dest+".new";
            using (var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            { JsonSerializer.Serialize(f,obj); f.Flush(true); }
            File.Move(temp,dest,true);
        }
        public PolicyValue Read(PolicyTarget target)
        {
            string path=Path.Combine(dir,"value");
            var value=File.Exists(path)?JsonSerializer.Deserialize<PolicyValue>(File.ReadAllBytes(path))!:PolicyValue.Missing;
            if(wrote) Barrier("readback");
            return value;
        }
        public void Write(PolicyTarget target,PolicyValue value) { Persist("value",value);wrote=true;Barrier("provider"); }
        public void Save(PolicyChange change)
        {
            Persist("journal",change);
            if(change.Steps[0].Status is "writing" or "restoring") Barrier("intent");
        }
        public PolicyChange Get(Guid _) => JsonSerializer.Deserialize<PolicyChange>(File.ReadAllBytes(Path.Combine(dir,"journal")))!;
        public IReadOnlyList<PolicyChange> List() => [Get(Guid.Empty)];
    }
    internal static int Child(string directory,string action,string phase)
    {
        if(!Guid.TryParseExact(directory,"N",out _) || action is not ("apply" or "restore") ||
            phase is not ("intent" or "provider" or "readback")) return 2;
        string path=Path.Combine(Path.GetTempPath(),"WuMgr-unit-"+directory);
        if (!Directory.Exists(path)) return 2;
        var store=new Fixture(path,phase); var tx=new PolicyTransaction(store,store);
        var r=action=="apply"?tx.Apply(Plan(tx)):tx.Restore(store.Get(Guid.Empty),"unit",false);
        return r.ExitCode;
    }

    private static PolicyChange Plan(PolicyTransaction tx) =>
        tx.Plan("fixture",null,"unit",[new(new("Memory","test","marker"),PolicyValue.Number(1))]);

    internal static IEnumerable<(string Name,Func<Task> Run)> Cases()
    {
        foreach(string action in new[]{"apply","restore"})
            foreach(string stage in new[]{"intent","provider","readback"})
                yield return ($"Killed portable unit worker at {action}/{stage}; disk journal recovers",()=>Kill(action,stage));
    }
    private static async Task Kill(string action,string stage)
    {
        string id=Guid.NewGuid().ToString("N");
        string path=Path.Combine(Path.GetTempPath(),"WuMgr-unit-"+id);
        Directory.CreateDirectory(path);
        try
        {
            var store=new Fixture(path);var tx=new PolicyTransaction(store,store);
            if(action=="restore" && tx.Apply(Plan(tx)).ExitCode!=0) throw new Exception("Seed failed.");
            var start=new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute=false,RedirectStandardOutput=true };
            if(Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(typeof(JournalCrashTests).Assembly.Location);
            foreach(string arg in new[]{"--journal-unit-child",id,action,stage}) start.ArgumentList.Add(arg);
            using var child=Process.Start(start)!;
            try
            {
                var reached=await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
                if(reached!=stage) throw new InvalidDataException("Barrier not reached: "+reached);
            }
            finally { if(!child.HasExited) child.Kill(); await child.WaitForExitAsync(); }
            var record=store.Get(Guid.Empty);var step=record.Steps.Single();
            bool set=(action=="apply")!=(stage=="intent");
            if(step.Status!=(action=="apply"?"writing":"restoring") || store.Read(step.Target)!=(set?step.Desired:step.Before))
                throw new InvalidDataException("Wrong durable state at "+stage);
            for(int i=0;i<2;i++)
                if(tx.Restore(store.Get(record.Id),"replacement",false).ExitCode!=0) throw new Exception("Recovery failed.");
            if(store.Get(record.Id).Status!="restored" || store.Read(step.Target)!=step.Before) throw new Exception("Rollback lost.");
        }
        finally { Directory.Delete(path,true); }
    }
}
