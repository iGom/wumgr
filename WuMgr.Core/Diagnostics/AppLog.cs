namespace WuMgr.Core;

public static class AppLog
{
    private static readonly Queue<string> Lines = new();
    public sealed class LogEventArgs(string text) : EventArgs { public string line { get; } = text; }
    public static event EventHandler<LogEventArgs>? Logger;

    public static string[] GetLog() { lock (Lines) return Lines.ToArray(); }
    public static void Line(string format, params object?[] args) => Line(string.Format(format, args));
    public static void Line(string text)
    {
        lock (Lines)
        {
            Lines.Enqueue(text);
            if (Lines.Count > 100) Lines.Dequeue();
        }
        Logger?.Invoke(null, new(text));
    }
}
