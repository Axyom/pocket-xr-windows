using System;
using System.Collections.Generic;

namespace PocketXR.Core;

/// <summary>
/// The glasses plugged in, their display connected, but left off Windows' desktop: Windows' Settings, Display,
/// "Disconnect this display" on them, or Win+P, "PC screen only". Windows keeps that choice for that set of displays
/// (in its own display database, not in Pocket XR's folder), and the glasses' 3D mode is a new monitor to Windows,
/// so every time the glasses switch to 3D with the floating screens on, their display went again. Pocket XR then took
/// the floating screens away after 25 s, the glasses came back without them, the screens were made again and the
/// glasses went again: the displays cycled for ever and each eye showed a different half of Windows' desktop (dann1551,
/// GPD Pocket 4 with XREAL One Pro glasses, 0.4.24, 14 Dec 2026: he had disconnected Windows' display 2, which was the
/// glasses). The rules here pick the path that puts the glasses' display back; the Windows call is in Platform.Displays.
/// </summary>
public static class GlassesOffDesktop
{
    private const int PathSize = PcScreenOff.PathSize;
    private const uint InvalidMode = 0xFFFFFFFF;
    private const uint PathActive = 1;

    /// <summary>One of Windows' paths (DISPLAYCONFIG_PATH_INFO) as QueryDisplayConfig with QDC_ALL_PATHS gives it.</summary>
    public readonly record struct PathView(long SourceAdapter, uint SourceId, long TargetAdapter, uint TargetId, bool Active, bool TargetAvailable);

    public static PathView View(byte[] paths, int i)
    {
        int at = i * PathSize;
        return new PathView(
            BitConverter.ToInt64(paths, at), BitConverter.ToUInt32(paths, at + 8),
            BitConverter.ToInt64(paths, at + 20), BitConverter.ToUInt32(paths, at + 28),
            (BitConverter.ToUInt32(paths, at + 68) & PathActive) != 0,
            BitConverter.ToUInt32(paths, at + 60) != 0);
    }

    /// <summary>
    /// The index of a path that would put a connected target that [isGlasses] says is the glasses' back on the
    /// desktop: not on now (no active path shows it), connected (target available), from a source no active path
    /// uses. Null when there is none: the glasses' display is on, unplugged, or the adapter has no free source.
    /// </summary>
    public static int? PathToTurnOn(byte[] paths, uint pathCount, Func<long, uint, bool> isGlasses)
    {
        var views = new List<PathView>();
        for (int i = 0; i < pathCount; i++) views.Add(View(paths, i));
        for (int i = 0; i < views.Count; i++)
        {
            PathView p = views[i];
            if (p.Active || !p.TargetAvailable) continue;
            if (views.Exists(o => o.Active && o.TargetAdapter == p.TargetAdapter && o.TargetId == p.TargetId)) continue;
            if (views.Exists(o => o.Active && o.SourceAdapter == p.SourceAdapter && o.SourceId == p.SourceId)) continue;
            if (!isGlasses(p.TargetAdapter, p.TargetId)) continue;
            return i;
        }
        return null;
    }

    /// <summary>
    /// The active paths in [paths] (their mode indices unchanged, so [modes] goes with them as it is) and path [on]
    /// after them, made active with no modes of its own: Windows picks its size and place (SDC_ALLOW_CHANGES), as it
    /// does when "Extend desktop to this display" is chosen in its Settings.
    /// </summary>
    public static (byte[] Paths, uint PathCount) WithOn(byte[] paths, uint pathCount, int on)
    {
        var keep = new List<int>();
        for (int i = 0; i < pathCount; i++) if (i != on && View(paths, i).Active) keep.Add(i);
        keep.Add(on);
        var output = new byte[keep.Count * PathSize];
        for (int k = 0; k < keep.Count; k++) Array.Copy(paths, keep[k] * PathSize, output, k * PathSize, PathSize);
        int at = (keep.Count - 1) * PathSize;
        BitConverter.TryWriteBytes(output.AsSpan(at + 12, 4), InvalidMode); // source mode
        BitConverter.TryWriteBytes(output.AsSpan(at + 32, 4), InvalidMode); // target mode
        // An unused path can carry zeros where Windows wants a value: no turn (1), and the preferred scaling (128).
        if (BitConverter.ToUInt32(output, at + 40) == 0) BitConverter.TryWriteBytes(output.AsSpan(at + 40, 4), 1u);
        if (BitConverter.ToUInt32(output, at + 44) == 0) BitConverter.TryWriteBytes(output.AsSpan(at + 44, 4), 128u);
        BitConverter.TryWriteBytes(output.AsSpan(at + 68, 4), BitConverter.ToUInt32(output, at + 68) | PathActive);
        return (output, (uint)keep.Count);
    }
}
