using System.Runtime.InteropServices;
using System.Text.Json;

namespace Blackout;

/// <summary>
/// Turns monitor backlights down and back up over DDC/CI. Original levels are
/// written to disk before anything changes, so a crash or power cut while dark
/// is repaired the next time the app starts.
/// </summary>
sealed class Backlight
{
    const byte Brightness = 0x10; // VCP code
    static readonly string StatePath = Path.Combine(Settings.Folder, "saved-brightness.json");

    readonly Lock _queueLock = new();
    Task _queue = Task.CompletedTask;

    // Only touched from the queue, which runs one job at a time.
    readonly Dictionary<string, uint> _saved = LoadState();

    // DDC/CI is slow (tens of ms per command), so it runs off the UI thread, in order.
    public Task DimAsync(IReadOnlyCollection<string> screens) => Enqueue(() => Dim(screens));
    public Task RestoreAsync() => Enqueue(Restore);

    Task Enqueue(Action job)
    {
        lock (_queueLock)
            return _queue = _queue.ContinueWith(_ =>
            {
                // Losing the backlight step is acceptable; the black windows still work.
                try { job(); }
                catch (Exception e) { System.Diagnostics.Trace.WriteLine(e); }
            }, TaskScheduler.Default);
    }

    void Dim(IReadOnlyCollection<string> screens)
    {
        ForEachMonitor((screen, id, handle) =>
        {
            if (!screens.Contains(screen)) return;
            // An existing entry is the true original; never replace it with a dimmed level.
            if (!_saved.ContainsKey(id))
            {
                if (!Retry(() => GetVCPFeatureAndVCPFeatureReply(handle, Brightness, IntPtr.Zero, out _, out _))) return;
                if (!GetVCPFeatureAndVCPFeatureReply(handle, Brightness, IntPtr.Zero, out uint current, out _)) return;
                _saved[id] = current;
                SaveState();
            }
            Retry(() => SetVCPFeature(handle, Brightness, 0));
        });
    }

    void Restore()
    {
        if (_saved.Count == 0) return;
        ForEachMonitor((_, id, handle) =>
        {
            if (_saved.TryGetValue(id, out uint level) && Retry(() => SetVCPFeature(handle, Brightness, level)))
                _saved.Remove(id);
        });
        SaveState(); // anything unplugged or unresponsive stays saved for next time
    }

    static bool Retry(Func<bool> command)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (command()) return true;
            Thread.Sleep(60);
        }
        return false;
    }

    static Dictionary<string, uint> LoadState()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(StatePath)) ?? []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    void SaveState()
    {
        Directory.CreateDirectory(Settings.Folder);
        if (_saved.Count == 0) File.Delete(StatePath);
        else File.WriteAllText(StatePath, JsonSerializer.Serialize(_saved));
    }

    /// <summary>Calls back with (screen name such as \\.\DISPLAY1, stable monitor id, DDC handle).</summary>
    static void ForEachMonitor(Action<string, string, IntPtr> action)
    {
        var monitors = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) => { monitors.Add(monitor); return true; }, IntPtr.Zero);

        foreach (IntPtr monitor in monitors)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) continue;

            // DISPLAY numbers can change between sessions; the device interface path does not.
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            string id = EnumDisplayDevices(info.Name, 0, ref device, 1) && device.Id != "" ? device.Id : info.Name;

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) continue;
            var physical = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) continue;
            try
            {
                for (int i = 0; i < physical.Length; i++)
                    action(info.Name, i == 0 ? id : $"{id}#{i}", physical[i].Handle);
            }
            finally { DestroyPhysicalMonitors(count, physical); }
        }
    }

    delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorInfo
    {
        public int Size;
        public int Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("user32.dll")]
    static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice result, uint flags);

    [DllImport("dxva2.dll")]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);

    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll")]
    static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr handle, byte code, IntPtr type, out uint current, out uint maximum);

    [DllImport("dxva2.dll")]
    static extern bool SetVCPFeature(IntPtr handle, byte code, uint value);
}
