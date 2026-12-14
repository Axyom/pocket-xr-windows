using System;
using System.Collections.Generic;

namespace PocketXR.Core;

/// <summary>
/// Head scroll, ported from Pocket XR's HeadScroll.kt (1.4.6), off by default.
///
/// Where the screens are held in front (Smooth Follow, where they move with the head), a small turn of the head past a
/// dead zone slides the row of screens that way, like a joystick: turn a little right and the screens on the right
/// come towards the middle. The further past the dead zone, the faster, up to a limit; looking back to the middle stops
/// it. The speed eases in and out so the row never jumps.
///
/// Reading a screen near the middle stays still: the dead zone is wider than a glance across the screen in front.
/// Looking down or up past [maxPitchDeg] does not scroll.
///
/// Angles here are as in Pocket XR: the head's turn from where the screens are held, right positive. Not thread safe:
/// HeadPose holds its lock for every call.
/// </summary>
public sealed class HeadScroll
{
    public const double DeadZoneDeg = 10;
    public const double GainPerS = 3;
    public const double MaxDegS = 45;
    public const double EaseS = 0.18;
    public const double MaxPitchDeg = 30;
    /// <summary>
    /// Smooth Follow's anchor rate while Head scroll is on (a 2 s time constant, not 0.5 s): the screens stay in front
    /// long enough for a small turn to scroll them, then come round to where the head settles.
    /// </summary>
    public const double FollowRate = 0.5;
    public const double MaxStepS = 0.1;
    internal const double StopDegS = 0.5;

    /// <summary>The row's speed now, degrees a second (right positive).</summary>
    public double SpeedDegS { get; private set; }

    public HeadScroll() { }

    /// <summary>
    /// The turn to add to the view's yaw for a frame [dtS] seconds long, the head [offsetYawDeg] off (right positive)
    /// and [pitchDeg] up.
    /// </summary>
    public double Step(double offsetYawDeg, double pitchDeg, double dtS)
    {
        if (!double.IsFinite(offsetYawDeg) || !double.IsFinite(pitchDeg) || !double.IsFinite(dtS) || dtS <= 0) return 0;
        double dt = HeadMath.Min(dtS, MaxStepS);
        double target = TargetSpeed(offsetYawDeg: offsetYawDeg, pitchDeg: pitchDeg);
        double k = 1 - Math.Exp(-dt / EaseS);
        SpeedDegS += (target - SpeedDegS) * k;
        if (Math.Abs(SpeedDegS) < StopDegS && target == 0) SpeedDegS = 0;
        return SpeedDegS * dt;
    }

    /// <summary>The speed wanted with the head [offsetYawDeg] off and [pitchDeg] up, before easing.</summary>
    public static double TargetSpeed(double offsetYawDeg, double pitchDeg)
    {
        if (Math.Abs(pitchDeg) > MaxPitchDeg) return 0;
        double past = Math.Abs(offsetYawDeg) - DeadZoneDeg;
        if (past <= 0) return 0;
        double speed = HeadMath.Min(past * GainPerS, MaxDegS);
        return offsetYawDeg < 0 ? -speed : speed;
    }

    /// <summary>Still at once (a recentre, the mode left).</summary>
    public void Stop()
    {
        SpeedDegS = 0;
    }

    /// <summary>
    /// The view's yaw after adding [deltaDeg] to [viewYawDeg], kept between [lowDeg] and [highDeg] (the first and last
    /// screens' middles) so the row stops at its ends. A view already outside them is only kept from going further out.
    /// </summary>
    public static double Clamp(double viewYawDeg, double deltaDeg, double lowDeg, double highDeg)
    {
        double then = viewYawDeg + deltaDeg;
        if (deltaDeg > 0) return then > highDeg ? HeadMath.Max(viewYawDeg, highDeg) : then;
        if (deltaDeg < 0) return then < lowDeg ? HeadMath.Min(viewYawDeg, lowDeg) : then;
        return viewYawDeg;
    }
}

/// <summary>
/// The row's slide along the canvas in Steady mode, where the glasses hold the picture and the app moves the screens
/// along it: by Head scroll, and by hand (Ctrl+Alt and the pointer, or the Ctrl+Alt+[ and ] shortcuts).
///
/// Head scroll here reads the head's turn since Steady mode came on (HeadPose.HeadYawPitchDeg), never the turn
/// relative to Smooth Follow's anchor. That anchor creeps after a head held to one side, so a head brought back to
/// rest read as a turn the other way and the row slid back to where it was (SHINEx9, December 2026).
///
/// A slide by hand is eased in over a few frames, so the row glides rather than steps with the pointer. Thread safe:
/// the drawing thread steps it, the app's thread slides it.
/// </summary>
public sealed class SteadyScroll
{
    /// <summary>The canvas is drawn through a narrow lens, so a real degree of slide is fewer of its degrees.</summary>
    public const double Scale = 0.6;
    /// <summary>How quickly a slide by hand is taken up: a time constant, seconds.</summary>
    public const double SlideEaseS = 0.06;

    private readonly object gate = new();
    private readonly HeadScroll head = new();
    private double yaw;
    private double pending;
    private double low = -45, high = 45;

    /// <summary>The row's slide now, degrees (added to each screen's yaw: positive moves the row left).</summary>
    public double YawDeg { get { lock (gate) return yaw; } }

    /// <summary>
    /// One frame [dtS] long: the row may slide between [lowDeg] and [highDeg] (the first and last screens' yaws). With
    /// [headScroll], the head [headYawDeg] turned (left positive) and [pitchDeg] up since Steady mode came on moves it as
    /// Head scroll does. Returns the slide to draw with.
    /// </summary>
    public double Step(double headYawDeg, double pitchDeg, double dtS, double lowDeg, double highDeg, bool headScroll)
    {
        lock (gate)
        {
            low = HeadMath.Min(lowDeg, highDeg);
            high = HeadMath.Max(lowDeg, highDeg);
            double dt = double.IsFinite(dtS) && dtS > 0 ? HeadMath.Min(dtS, HeadScroll.MaxStepS) : 0;
            if (headScroll)
            {
                // Head scroll counts the head's turn right positive.
                double delta = head.Step(offsetYawDeg: -headYawDeg, pitchDeg: pitchDeg, dtS: dt) * Scale;
                yaw = HeadScroll.Clamp(yaw, delta, low, high);
            }
            else
            {
                head.Stop();
            }
            if (pending != 0 && dt > 0)
            {
                double take = Math.Abs(pending) < 0.01 ? pending : pending * (1 - Math.Exp(-dt / SlideEaseS));
                pending -= take;
                yaw = HeadScroll.Clamp(yaw, take, low, high);
                // Nothing is kept for later past the row's ends.
                if ((yaw >= high && pending > 0) || (yaw <= low && pending < 0)) pending = 0;
            }
            return yaw;
        }
    }

    /// <summary>Slides the row by [deltaDeg] (positive moves it left), eased in over the next frames.</summary>
    public void Slide(double deltaDeg)
    {
        if (!double.IsFinite(deltaDeg)) return;
        lock (gate)
        {
            // No further than the row's ends from where it is going.
            double to = HeadMath.Clamp(yaw + pending + deltaDeg, HeadMath.Min(low, yaw), HeadMath.Max(high, yaw));
            pending = to - yaw;
        }
    }

    /// <summary>
    /// Slides the screen beside the one in the middle, on the left ([step] -1) or the right (+1), to the middle. The
    /// screens are at [yawsDeg] before any slide. Nothing past the row's end.
    /// </summary>
    public void SlideToNext(double[] yawsDeg, int step)
    {
        lock (gate)
        {
            if (NextStop(yawsDeg, yaw + pending, step) is double d) Slide(d);
        }
    }

    /// <summary>
    /// With the screens at [yawsDeg] (left positive) shifted by [shiftDeg], the shift still to add to bring the screen
    /// beside the one nearest the middle, on the left ([step] -1) or the right (+1), to the middle; null with none there.
    /// </summary>
    public static double? NextStop(IReadOnlyList<double> yawsDeg, double shiftDeg, int step)
    {
        if (yawsDeg.Count == 0 || step == 0) return null;
        // Distinct places, right to left (stacked screens share one).
        var at = new List<double>();
        foreach (double y in yawsDeg)
        {
            double p = y + shiftDeg;
            if (double.IsFinite(p) && !at.Exists(o => Math.Abs(o - p) < 0.5)) at.Add(p);
        }
        at.Sort();
        int nearest = 0;
        for (int i = 1; i < at.Count; i++)
            if (Math.Abs(at[i]) < Math.Abs(at[nearest])) nearest = i;
        // Left is positive yaw: the screen on the left is the next one up the list.
        int next = nearest + (step < 0 ? 1 : -1);
        if (next < 0 || next >= at.Count) return null;
        return -at[next];
    }

    /// <summary>
    /// Back to the start at once (Steady mode on or off, a recentre): the middle of the row, or with [yawDeg] that
    /// slide (positive moves the row left), as for a bigger screen brought in front.
    /// </summary>
    public void Reset(double yawDeg = 0)
    {
        lock (gate)
        {
            head.Stop();
            yaw = double.IsFinite(yawDeg) ? yawDeg : 0;
            pending = 0;
        }
    }
}
