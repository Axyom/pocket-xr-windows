using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using PocketXR.Core;

namespace PocketXR.Platform;

// Keeps the glasses' own display clear while the glasses show floating screens (XREAL Air 2, 19 Dec 2026).
//
// Windows treats the glasses as one more monitor, beside the floating screens. Pocket XR draws the Space over it, so an
// app that opens there, or remembers it from last time, is hidden behind the picture: it looks like a second desktop
// that cannot be reached. The pointer can wander there too, off every floating screen.
//
// So, while the picture is up with at least one floating screen:
// - an app window found on the glasses' display is moved to Windows' main display, centred, its size kept where it fits
//   (maximised windows are maximised again there);
// - the pointer is put back on the nearest other display when it crosses onto the glasses' display.
// Pocket XR's own windows are never moved. Nothing happens while the glasses show this PC's own screen (no floating
// screens), where the glasses' display is the one to use.

/// <summary>Moves app windows and the pointer off the glasses' display while floating screens are shown.</summary>
public sealed class GlassesGuard
{
    private readonly Func<DisplayInfo?> guarded;
    private DispatcherTimer? timer;
    private int ticks;
    private List<DisplayInfo>? others;
    private readonly uint ownPid = (uint)Environment.ProcessId;

    /// <param name="guarded">The glasses' display while it is to be kept clear, otherwise null.</param>
    public GlassesGuard(Func<DisplayInfo?> guarded) => this.guarded = guarded;

    public void Start()
    {
        if (timer != null) return;
        timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromSeconds(1.0 / 30) };
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    public void Stop()
    {
        timer?.Stop();
        timer = null;
    }

    private void Tick()
    {
        DisplayInfo? glasses;
        try { glasses = guarded(); }
        catch { return; }
        if (glasses == null) { others = null; return; }
        ticks++;
        try
        {
            // The displays are asked for twice a second, not on every tick.
            if (others == null || ticks % 15 == 0) others = Displays.List().Where(d => d.GdiName != glasses.GdiName).ToList();
            if (others.Count == 0) return;
            KeepPointerOff(glasses, others);
            // Windows twice a second: enough for one that has just opened, light on the PC.
            if (ticks % 15 == 0) MoveWindowsOff(glasses, others);
        }
        catch (Exception e)
        {
            if (ticks % 300 == 0) Log.P($"glasses guard: {e.Message}");
        }
    }

    private static void KeepPointerOff(DisplayInfo glasses, List<DisplayInfo> others)
    {
        if (Pointer.Position is not (int x, int y) || !glasses.Contains(x, y)) return;
        // While a button is held something may be being dragged: it is still kept off, at the nearest edge.
        (int nx, int ny) = Nearest(others, x, y);
        Pointer.MoveTo(nx, ny);
    }

    /// <summary>The nearest point to (x, y) on any of [screens].</summary>
    private static (int, int) Nearest(List<DisplayInfo> screens, int x, int y)
    {
        (int, int) best = (screens[0].X, screens[0].Y);
        long bestD = long.MaxValue;
        foreach (DisplayInfo s in screens)
        {
            int cx = Math.Clamp(x, s.X, s.X + s.Width - 1), cy = Math.Clamp(y, s.Y, s.Y + s.Height - 1);
            long d = (long)(cx - x) * (cx - x) + (long)(cy - y) * (cy - y);
            if (d < bestD) { bestD = d; best = (cx, cy); }
        }
        return best;
    }

    private void MoveWindowsOff(DisplayInfo glasses, List<DisplayInfo> others)
    {
        DisplayInfo target = others.FirstOrDefault(d => d.Primary) ?? others[0];
        var found = new List<IntPtr>();
        EnumWindows((h, _) => { found.Add(h); return true; }, IntPtr.Zero);
        foreach (IntPtr h in found)
        {
            if (!IsWindowVisible(h) || GetWindow(h, 4 /* GW_OWNER */) != IntPtr.Zero) continue;
            long ex = GetWindowLongPtr(h, -20).ToInt64();
            if ((ex & 0x00000080L) != 0) continue; // tool windows
            if (DwmGetWindowAttribute(h, 14 /* DWMWA_CLOAKED */, out int cloaked, 4) == 0 && cloaked != 0) continue;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == ownPid) continue;
            if (GetWindowTextLength(h) == 0) continue;
            var cls = new StringBuilder(64);
            GetClassName(h, cls, cls.Capacity);
            string c = cls.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") continue;
            if (!GetWindowRect(h, out Rect r)) continue;
            // On the glasses' display: its middle is there.
            int mx = r.L + (r.R - r.L) / 2, my = r.T + (r.B - r.T) / 2;
            if (!glasses.Contains(mx, my)) continue;
            Move(h, r, target);
        }
    }

    private static void Move(IntPtr h, Rect r, DisplayInfo target)
    {
        bool maximised = IsZoomed(h);
        if (maximised || IsIconic(h)) ShowWindow(h, 4 /* SW_SHOWNOACTIVATE */);
        if (maximised) GetWindowRect(h, out r);
        int w = Math.Min(r.R - r.L, target.Width), hh = Math.Min(r.B - r.T, target.Height);
        int x = target.X + (target.Width - w) / 2, y = target.Y + (target.Height - hh) / 2;
        SetWindowPos(h, IntPtr.Zero, x, y, w, hh, 0x0004 | 0x0010); // no z-order change, no activation
        if (maximised) ShowWindow(h, 3 /* SW_MAXIMIZE */);
        var title = new StringBuilder(128);
        GetWindowText(h, title, title.Capacity);
        Log.P($"glasses guard: moved \"{title}\" off the glasses' display onto {target.GdiName}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int L, T, R, B; }

    private delegate bool EnumProc(IntPtr h, IntPtr l);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
}
