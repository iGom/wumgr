using System.Net.Http;

namespace WuMgr.Core;

internal sealed class PackageTransfer(HttpClient client)
{
    internal async Task<string> Get(Uri uri, string directory, string? fixedName, Action<int>? report, CancellationToken token)
    {
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            throw new InvalidDataException("An HTTP(S) package URL is required.");
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var headers = response.Content.Headers;
        string? offered = headers.ContentDisposition?.FileNameStar ?? headers.ContentDisposition?.FileName;
        var actualUri = response.RequestMessage?.RequestUri ?? uri;
        string name = fixedName ?? SafeName(offered?.Trim('"') ?? Uri.UnescapeDataString(actualUri.Segments.Last()));
        Directory.CreateDirectory(directory);
        var dest = Path.Combine(directory, name);
        var temp = dest + "." + Guid.NewGuid().ToString("N") + ".part";
        var length = headers.ContentLength;
        var modified = headers.LastModified;
        var old = new FileInfo(dest);
        if (old.Exists && length > 0 && old.Length == length && modified.HasValue && old.LastWriteTimeUtc == modified.Value.UtcDateTime)
        { report?.Invoke(100); token.ThrowIfCancellationRequested(); return dest; }
        try
        {
            using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            long total = 0;
            int previous = -1;
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int count;
                while ((count = await input.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                    total += count;
                    int percent = length > 0 ? (int)Math.Min(100d, 100d * total / length.Value) : -1;
                    if (percent != previous) { report?.Invoke(percent); previous = percent; }
                }
                await output.FlushAsync(token).ConfigureAwait(false);
            }
            if (total == 0 || (length.HasValue && length != total)) throw new InvalidDataException("Incomplete package body.");
            if (modified.HasValue) File.SetLastWriteTimeUtc(temp, modified.Value.UtcDateTime);
            token.ThrowIfCancellationRequested();
            File.Move(temp, dest, overwrite: true);
            return dest;
        }
        finally { File.Delete(temp); }
    }

    private static string SafeName(string name)
    {
        // CDN paths and Content-Disposition describe a file, never a destination directory.
        name = name.Replace('\\', '/').Split('/').Last().Trim().TrimEnd('.', ' ');
        var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        bool device = stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            || (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "123456789¹²³".Contains(stem[3]));
        if (name.Length == 0 || device || name.Any(c => c < 32 || "<>:\"|?*".Contains(c)))
            return "download.bin";
        return name;
    }
}
