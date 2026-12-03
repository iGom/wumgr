using Terminal.Gui.App;
using Terminal.Gui.Drivers;
using Terminal.Gui.Input;

namespace WuMgr.Tui;

// Subscribed only by the dedicated, interactive owner diagnostic.
internal sealed class OwnerSortTrace : IDisposable
{
    private readonly IApplication app;
    private readonly IDriver driver;
    private readonly IInputProcessor processor;
    private readonly Action<string, string> record;

    internal OwnerSortTrace(IApplication app, Action<string, string> record)
    {
        this.app = app;
        this.record = record;
        driver = app.Driver ?? throw new InvalidOperationException("No Terminal.Gui driver.");
        processor = driver.GetInputProcessor();
        driver.KeyDown += OnDriverKey;
        app.Keyboard.KeyDown += OnAppKey;
        processor.AnsiSequenceSwallowed += OnSwallowed;
        Record("driver", driver.GetType().Name);
    }

    internal void KeyAt(string layer, Key key)
    {
        var basic = key.KeyCode & ~(KeyCode.CtrlMask | KeyCode.ShiftMask | KeyCode.AltMask);
        if (basic is KeyCode.F2 or KeyCode.F3)
            Record(layer, (key.IsCtrl ? "Ctrl+" : "") + (key.IsAlt ? "Alt+" : "") + (key.IsShift ? "Shift+" : "") + basic);
    }

    internal void Record(string layer, string value) => record(layer, value);
    private void OnDriverKey(object? sender, Key key) => KeyAt("driver-key", key);
    private void OnAppKey(object? sender, Key key) => KeyAt("app-key", key);
    private void OnSwallowed(object? sender, string bytes)
    {
        if (OwnerSortKeySequence.Identify(bytes) is {} label) Record("swallowed-sequence", label);
    }

    public void Dispose()
    {
        processor.AnsiSequenceSwallowed -= OnSwallowed;
        app.Keyboard.KeyDown -= OnAppKey;
        driver.KeyDown -= OnDriverKey;
    }
}
