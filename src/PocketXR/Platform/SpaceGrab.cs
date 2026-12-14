using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using PocketXR.Core;

namespace PocketXR.Platform;

/// <summary>
/// Moving the Space from anywhere, hand on the mouse: hold Ctrl and Alt, and moving the pointer carries the whole
/// Space with it (in Steady mode it slides the row of screens along the glasses' picture). The same two keys as every
/// Pocket XR shortcut.
///
/// Windows tells an app about the mouse in other apps only through a hook into every mouse event on the PC, which
/// Pocket XR does not install. So the two keys are looked at 15 times a second, and while they are held the pointer's
/// place 60 times a second, only while there are floating screens. The wheel cannot be read that way, so resizing with Ctrl+Alt and the wheel
/// (as on the Mac) is left out: Ctrl+Alt+= and Ctrl+Alt+- do it.
///
/// The pointer's travel is taken up over a few ticks, so the Space glides after the hand rather than stepping. A jump
/// of the pointer (Pocket XR or Windows putting it somewhere else) is not a movement of the hand and moves nothing.
/// </summary>
public sealed class SpaceGrab
{
    private readonly Func<bool> enabled;
    private readonly Action<double, double> move;
    private readonly Action ended;
    private readonly DispatcherTimer timer;
    /// <summary>Pointer travel since the keys went down, in pixels: the Space starts to follow only past the dead
    /// zone, so the hand's small movements while pressing a shortcut do not move it.</summary>
    private double travelled;
    private (int X, int Y)? last;
    /// <summary>Travel not yet passed on, degrees.</summary>
    private double owedYaw, owedPitch;
    private bool moved;
    private const double DeadZone = 18.0;
    /// <summary>Degrees of turn for a pixel of pointer travel.</summary>
    private const double DegreesPerPixel = 0.045;
    /// <summary>More than this in one tick is a jump of the pointer, not the hand (a flick across a 1920 pixel screen
    /// in a tenth of a second is 320 a tick).</summary>
    internal const double JumpPixels = 400;
    /// <summary>The share of the owed travel passed on each tick: about 100 ms to catch up with the hand.</summary>
    internal const double Take = 0.35;

    /// <summary>[move] gets each step (yaw, pitch in degrees, left and up positive); [ended] is told when the keys
    /// are let go after a move.</summary>
    public SpaceGrab(Func<bool> enabled, Action<double, double> move, Action ended)
    {
        this.enabled = enabled;
        this.move = move;
        this.ended = ended;
        timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = Idle };
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    public void Stop() => timer.Stop();

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(1.0 / 15), Moving = TimeSpan.FromSeconds(1.0 / 60);

    private void SetPace(TimeSpan interval)
    {
        if (timer.Interval != interval) timer.Interval = interval;
    }

    private void Tick()
    {
        // Ctrl and Alt alone: not with Shift or the Windows key.
        bool held = Down(0x11) && Down(0x12) && !Down(0x10) && !Down(0x5B) && !Down(0x5C);
        if (!held || !enabled() || Pointer.Position is not (int x, int y))
        {
            SetPace(Idle);
            // What is still owed is passed on at once: the Space ends where the hand put it.
            if (owedYaw != 0 || owedPitch != 0) move(owedYaw, owedPitch);
            owedYaw = owedPitch = 0;
            travelled = 0;
            last = null;
            if (moved)
            {
                moved = false;
                ended();
            }
            return;
        }
        if (last is (int lx, int ly))
        {
            double dx = x - lx, dy = y - ly;
            if (Math.Abs(dx) > JumpPixels || Math.Abs(dy) > JumpPixels)
            {
                // Not the hand: start again from here.
            }
            else if (travelled < DeadZone)
            {
                travelled += Math.Sqrt(dx * dx + dy * dy);
            }
            else
            {
                // Pointer right carries the Space right (left is positive), pointer up carries it up (y grows down).
                owedYaw += -dx * DegreesPerPixel;
                owedPitch += -dy * DegreesPerPixel;
            }
        }
        SetPace(Moving);
        last = (x, y);
        if (owedYaw == 0 && owedPitch == 0) return;
        double stepYaw = Math.Abs(owedYaw) < 0.02 ? owedYaw : owedYaw * Take;
        double stepPitch = Math.Abs(owedPitch) < 0.02 ? owedPitch : owedPitch * Take;
        owedYaw -= stepYaw;
        owedPitch -= stepPitch;
        moved = true;
        move(stepYaw, stepPitch);
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
