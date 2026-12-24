using System.Runtime.InteropServices;

namespace Blackout;

/// <summary>
/// A black window covering one screen. It never takes focus, so a fullscreen
/// game or video on the main screen is not minimised or paused.
/// </summary>
sealed class Overlay : Form
{
    const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    const int WM_SETCURSOR = 0x20, WM_MOUSEACTIVATE = 0x21, WM_DPICHANGED = 0x02E0;
    const int MA_NOACTIVATE = 3;
    const uint SWP_NOACTIVATE = 0x10;
    static readonly IntPtr HWND_TOPMOST = -1;

    readonly Rectangle _area;

    public Overlay(Rectangle area)
    {
        _area = area;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        Text = "Blackout";
        Bounds = area;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    /// <summary>Puts the window back over its whole screen, above everything else.</summary>
    public void Cover() =>
        SetWindowPos(Handle, HWND_TOPMOST, _area.X, _area.Y, _area.Width, _area.Height, SWP_NOACTIVATE);

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_SETCURSOR: // hide the mouse pointer while it is over the dark screen
                SetCursor(IntPtr.Zero);
                m.Result = 1;
                return;
            case WM_MOUSEACTIVATE:
                m.Result = MA_NOACTIVATE;
                return;
            case WM_DPICHANGED: // bounds are in physical pixels; don't let Windows rescale them
                return;
        }
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    static extern IntPtr SetCursor(IntPtr cursor);
}
