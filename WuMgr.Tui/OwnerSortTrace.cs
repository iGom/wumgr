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
        driver.MouseEvent += OnDriverMouse;
        app.Mouse.MouseEvent += OnAppMouse;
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

    internal void MouseAt(string layer,Mouse mouse)
    {
        var f=mouse.Flags;
        if (f.HasFlag(MouseFlags.PositionReport) || (f & (MouseFlags.LeftButtonPressed|MouseFlags.LeftButtonReleased|MouseFlags.LeftButtonClicked|MouseFlags.LeftButtonDoubleClicked))==0) return;
        Record(layer,f.ToString());
    }
    private void OnDriverMouse(object? sender,Mouse mouse)=>MouseAt("driver-mouse",mouse);
    private void OnAppMouse(object? sender,Mouse mouse)=>MouseAt("app-mouse",mouse);
    public void Dispose()
    {
        driver.MouseEvent -= OnDriverMouse;
        app.Mouse.MouseEvent -= OnAppMouse;
        processor.AnsiSequenceSwallowed -= OnSwallowed;
        app.Keyboard.KeyDown -= OnAppKey;
        driver.KeyDown -= OnDriverKey;
    }
}
