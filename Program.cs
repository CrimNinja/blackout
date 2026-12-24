namespace Blackout;

static class Program
{
    /// <summary>
    /// No arguments: toggle the screens (starting the app if needed).
    /// --tray: start quietly in the tray, for use at sign-in.
    /// --exit: restore the screens and close the running copy.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        bool tray = args.Contains("--tray");
        bool exit = args.Contains("--exit");

        // Created before the mutex check so a second copy can always signal the first.
        using var toggleSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Blackout.Toggle");
        using var exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Blackout.Exit");
        using var mutex = new Mutex(true, @"Local\Blackout.Running", out bool isFirst);

        if (!isFirst)
        {
            if (exit) exitSignal.Set();
            else if (!tray) toggleSignal.Set();
            return;
        }
        if (exit) return;

        ApplicationConfiguration.Initialize();
        using var app = new TrayApp(toggleSignal, exitSignal, startDark: !tray);
        Application.Run(app);
    }
}
