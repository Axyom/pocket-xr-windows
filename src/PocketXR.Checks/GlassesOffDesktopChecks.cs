using System;
using System.Collections.Generic;
using PocketXR.Core;

namespace PocketXR.Checks;

/// <summary>The glasses' display plugged in but kept off Windows' desktop ("Disconnect this display"), which made the
/// displays cycle for ever (dann1551, GPD Pocket 4 with XREAL One Pro glasses, 0.4.24, 14 Dec 2026).</summary>
public static class GlassesOffDesktopChecks
{
    private const long Gpu = 0x1234, Vda = 0x9999;
    private const uint Laptop = 100, GlassesTarget = 101, Floating1 = 200, Floating2 = 201;

    public static void Run()
    {
        // As in his log: the laptop's screen and two floating screens on; the glasses' display connected, not on.
        var paths = new List<byte[]>
        {
            Path(Gpu, 0, Gpu, Laptop, active: true, available: true, sourceMode: 0, targetMode: 1),
            Path(Vda, 0, Vda, Floating1, true, true, 2, 3),
            Path(Vda, 1, Vda, Floating2, true, true, 4, 5),
            // Every source the glasses could use: source 0 is the laptop's, so not that one.
            Path(Gpu, 0, Gpu, GlassesTarget, false, true),
            Path(Gpu, 1, Gpu, GlassesTarget, false, true),
            Path(Gpu, 2, Gpu, GlassesTarget, false, true),
            // A monitor port with nothing plugged in.
            Path(Gpu, 1, Gpu, 102, false, false),
        };
        byte[] all = Join(paths);
        uint count = (uint)paths.Count;
        Func<long, uint, bool> isGlasses = (adapter, id) => adapter == Gpu && id == GlassesTarget;

        int? at = GlassesOffDesktop.PathToTurnOn(all, count, isGlasses);
        Check.That(at == 4, "the glasses' display off the desktop: found, with a source no display on uses");
        Check.That(GlassesOffDesktop.PathToTurnOn(all, count, (_, _) => false) == null, "a display that is not the glasses' is left off");
        Check.That(GlassesOffDesktop.PathToTurnOn(all, count, (a, id) => id == 102) == null, "a port with nothing plugged in is not turned on");

        if (at is int on)
        {
            var (p, pc) = GlassesOffDesktop.WithOn(all, count, on);
            Check.That(pc == 4, "the three displays on, and the glasses' after them");
            Check.That(BitConverter.ToUInt32(p, 28) == Laptop && BitConverter.ToUInt32(p, 72 + 28) == Floating1
                && BitConverter.ToUInt32(p, 144 + 28) == Floating2, "the displays on now kept, in order");
            Check.That(BitConverter.ToUInt32(p, 12) == 0 && BitConverter.ToUInt32(p, 32) == 1 && BitConverter.ToUInt32(p, 144 + 12) == 4,
                "their mode numbers kept, so Windows' modes go with them unchanged");
            var g = GlassesOffDesktop.View(p, 3);
            Check.That(g.Active && g.TargetId == GlassesTarget && g.SourceId == 1, "the glasses' path made active, from the free source");
            Check.That(BitConverter.ToUInt32(p, 216 + 12) == 0xFFFFFFFF && BitConverter.ToUInt32(p, 216 + 32) == 0xFFFFFFFF,
                "no modes of its own: Windows picks its size and place");
            Check.That(BitConverter.ToUInt32(p, 216 + 40) == 1 && BitConverter.ToUInt32(p, 216 + 44) == 128,
                "zero rotation and scaling filled with Windows' defaults");
        }

        // The glasses' display on: nothing to do, even with its other sources listed.
        var onNow = new List<byte[]>(paths);
        onNow[3] = Path(Gpu, 3, Gpu, GlassesTarget, true, true, 6, 7);
        Check.That(GlassesOffDesktop.PathToTurnOn(Join(onNow), (uint)onNow.Count, isGlasses) == null, "the glasses' display on already: left alone");

        // Every source of the adapter taken: Windows could not show it anyway.
        var full = new List<byte[]>
        {
            Path(Gpu, 0, Gpu, Laptop, true, true, 0, 1),
            Path(Gpu, 0, Gpu, GlassesTarget, false, true),
        };
        Check.That(GlassesOffDesktop.PathToTurnOn(Join(full), 2, isGlasses) == null, "no free source: nothing asked");
    }

    private static byte[] Path(long sourceAdapter, uint sourceId, long targetAdapter, uint targetId, bool active, bool available,
        uint sourceMode = 0xFFFFFFFF, uint targetMode = 0xFFFFFFFF)
    {
        var b = new byte[72];
        BitConverter.TryWriteBytes(b.AsSpan(0, 8), sourceAdapter);
        BitConverter.TryWriteBytes(b.AsSpan(8, 4), sourceId);
        BitConverter.TryWriteBytes(b.AsSpan(12, 4), sourceMode);
        BitConverter.TryWriteBytes(b.AsSpan(20, 8), targetAdapter);
        BitConverter.TryWriteBytes(b.AsSpan(28, 4), targetId);
        BitConverter.TryWriteBytes(b.AsSpan(32, 4), targetMode);
        if (active)
        {
            BitConverter.TryWriteBytes(b.AsSpan(40, 4), 1u);
            BitConverter.TryWriteBytes(b.AsSpan(44, 4), 1u);
        }
        BitConverter.TryWriteBytes(b.AsSpan(60, 4), available ? 1u : 0u);
        BitConverter.TryWriteBytes(b.AsSpan(68, 4), active ? 1u : 0u);
        return b;
    }

    private static byte[] Join(List<byte[]> paths)
    {
        var all = new byte[paths.Count * 72];
        for (int i = 0; i < paths.Count; i++) Array.Copy(paths[i], 0, all, i * 72, 72);
        return all;
    }
}
