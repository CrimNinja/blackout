using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Blackout;

/// <summary>The tray icon, the global hotkey, and the dark/normal switch.</summary>
sealed class TrayApp : ApplicationContext
{
    readonly Settings _settings;
    readonly Backlight _backlight = new();
    readonly List<Overlay> _overlays = [];
    readonly HotkeyWindow _hotkey;
    readonly NotifyIcon _icon;
    readonly ToolStripMenuItem _toggleItem;
    readonly Icon _normalIcon = DrawIcon(dark: false), _darkIcon = DrawIcon(dark: true);
    readonly System.Windows.Forms.Timer _keepOnTop = new() { Interval = 1000 };
    readonly RegisteredWaitHandle _toggleWait, _exitWait;
    bool _dark;

    public TrayApp(WaitHandle toggleSignal, WaitHandle exitSignal, bool startDark)
    {
        _settings = Settings.Load(out string? error);

        _toggleItem = new ToolStripMenuItem("", null, (_, _) => Toggle());
        var menu = new ContextMenuStrip();
        menu.Items.Add(_toggleItem);
        menu.Items.Add("Open settings file", null, (_, _) =>
            Process.Start(new ProcessStartInfo("notepad.exe") { ArgumentList = { Settings.FilePath } })?.Dispose());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _icon = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };

        _hotkey = new HotkeyWindow(Toggle);
        if (!Settings.TryParseHotkey(_settings.Hotkey, out uint modifiers, out Keys key))
            error ??= $"\"{_settings.Hotkey}\" is not a valid hotkey. Edit settings.json and restart Blackout.";
        else if (!_hotkey.Register(modifiers, key))
            error ??= $"{_settings.Hotkey} is already used by another app. Pick a different hotkey in settings.json.";

        _keepOnTop.Tick += (_, _) => _overlays.ForEach(o => o.Cover());
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
        SystemEvents.SessionEnding += OnSessionEnding;

        // Signals arrive on a pool thread; hand them to the UI thread.
        SynchronizationContext ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _toggleWait = ThreadPool.RegisterWaitForSingleObject(toggleSignal, (_, _) => ui.Post(_ => Toggle(), null), null, -1, false);
        _exitWait = ThreadPool.RegisterWaitForSingleObject(exitSignal, (_, _) => ui.Post(_ => ExitThread(), null), null, -1, false);

        _ = _backlight.RestoreAsync(); // repairs brightness if the last run ended while dark
        SetDark(startDark);
        if (error != null) _icon.ShowBalloonTip(10000, "Blackout", error, ToolTipIcon.Warning);
    }

    void Toggle() => SetDark(!_dark);

    void SetDark(bool dark)
    {
        CloseOverlays();
        if (dark)
        {
            Screen[] others = Screen.AllScreens.Where(s => !s.Primary).ToArray();
            foreach (Screen screen in others)
            {
                var overlay = new Overlay(screen.Bounds);
                overlay.DoubleClick += (_, _) => _hotkey.Post(() => SetDark(false));
                overlay.Show();
                overlay.Cover();
                _overlays.Add(overlay);
            }
            if (_settings.DimBacklight)
                _ = _backlight.DimAsync(others.Select(s => s.DeviceName).ToHashSet());
        }
        else if (_dark)
        {
            _ = _backlight.RestoreAsync();
        }

        _dark = dark;
        _keepOnTop.Enabled = dark;
        _icon.Icon = dark ? _darkIcon : _normalIcon;
        _icon.Text = $"Blackout: {(dark ? "side screens dark" : "normal")} ({_settings.Hotkey})";
        _toggleItem.Text = dark ? "Restore screens" : "Darken side screens";
    }

    void CloseOverlays()
    {
        foreach (Overlay overlay in _overlays) overlay.Dispose();
        _overlays.Clear();
    }

    void OnDisplaysChanged(object? sender, EventArgs e) => _hotkey.Post(async () =>
    {
        if (!_dark) return;
        // Restore first, in case a different screen is now the main one.
        await _backlight.RestoreAsync();
        if (_dark) SetDark(true);
    });

    void OnSessionEnding(object? sender, SessionEndingEventArgs e) => _backlight.RestoreAsync().Wait(3000);

    protected override void ExitThreadCore()
    {
        _toggleWait.Unregister(null);
        _exitWait.Unregister(null);
        SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
        _keepOnTop.Dispose();
        CloseOverlays();
        _hotkey.Dispose();
        _icon.Dispose();
        _backlight.RestoreAsync().Wait(5000);
        base.ExitThreadCore();
    }

    /// <summary>Three little screens; the outer two go dark when active.</summary>
    static Icon DrawIcon(bool dark)
    {
        using var bitmap = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(bitmap))
        using (var side = new SolidBrush(dark ? Color.FromArgb(70, 70, 70) : Color.White))
        {
            g.FillRectangle(side, 0, 11, 6, 10);
            g.FillRectangle(side, 26, 11, 6, 10);
            g.FillRectangle(Brushes.DeepSkyBlue, 8, 8, 16, 16);
        }
        IntPtr handle = bitmap.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    /// <summary>Invisible window that receives the global hotkey and runs work on the UI thread.</summary>
    sealed class HotkeyWindow : Control
    {
        const int WM_HOTKEY = 0x0312;
        const uint MOD_NOREPEAT = 0x4000;
        readonly Action _pressed;

        public HotkeyWindow(Action pressed)
        {
            _pressed = pressed;
            CreateHandle();
        }

        public bool Register(uint modifiers, Keys key) => RegisterHotKey(Handle, 1, modifiers | MOD_NOREPEAT, (uint)key);

        public void Post(Action action)
        {
            if (IsHandleCreated) BeginInvoke(action);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY) _pressed();
            else base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (IsHandleCreated) UnregisterHotKey(Handle, 1);
            base.Dispose(disposing);
        }

        [DllImport("user32.dll")]
        static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
