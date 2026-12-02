using System.Security.Cryptography;
using System.Text.Json;
using WuMgr.Core;

internal static class InstallerPathProbe
{
    internal static int Run()
    {
        // The only allowed executable is the identical OS whoami.exe in two isolated directories.
        string original = Path.Combine(Environment.SystemDirectory,"whoami.exe");
        var temp = Directory.CreateTempSubdirectory("wumgr-path-");
        try
        {
            var results = new List<object>();
            using var source = new FileStream(original,FileMode.Open,FileAccess.Read,FileShare.Read);
            var expected = SHA256.HashData(source);
            foreach (var dir in new[]{temp.FullName,Path.Combine(temp.FullName,new string('a',120),new string('b',120),new string('c',50))})
            {
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir,"whoami.exe");
                File.Copy(original,file);
                using var lease = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
                if (!SHA256.HashData(lease).SequenceEqual(expected)) throw new IOException("Diagnostic copy differs.");
                int exit = InstallerProcess.Run(file,["/user"],CancellationToken.None).GetAwaiter().GetResult();
                results.Add(new { pathLength=file.Length, sha256=Convert.ToHexStringLower(expected),exit });
                if (exit != 0) return exit;
            }
            Console.WriteLine(JsonSerializer.Serialize(results));
            return 0;
        }
        finally { temp.Delete(true); }
    }
}
