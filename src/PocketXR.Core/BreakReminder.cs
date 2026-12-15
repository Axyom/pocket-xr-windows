using System;

namespace PocketXR.Core;

/// <summary>
/// Break reminders: a short note in the glasses after a set time of wearing them, off at first. Time counts while the
/// Space is drawn; a pause of a few minutes (glasses unplugged or the Space stopped) counts as a break and starts the
/// count again. Asked for with a list of ideas from a tester's own build (dann1551, December 2026).
/// </summary>
public sealed class BreakReminder
{
    /// <summary>The choices in Settings, minutes; 0 is off.</summary>
    public static readonly int[] Choices = { 0, 20, 30, 45, 60 };

    /// <summary>A pause at least this long, seconds, counts as a break.</summary>
    public const double BreakSeconds = 5 * 60;

    /// <summary>How long the note stays in the glasses, seconds.</summary>
    public const double ShowSeconds = 12;

    private double worn;
    private double? lastSeen;
    private double? pausedSince;

    /// <summary>Seconds of wearing counted towards the next reminder.</summary>
    public double WornSeconds => worn;

    /// <summary>The nearest choice to [minutes] (a hand-edited or older file).</summary>
    public static int Nearest(int minutes)
    {
        int best = Choices[0];
        foreach (int c in Choices)
            if (Math.Abs(c - minutes) < Math.Abs(best - minutes)) best = c;
        return best;
    }

    /// <summary>"Off" or "30 min".</summary>
    public static string Title(int minutes) => minutes <= 0 ? "Off" : $"{minutes} min";

    /// <summary>
    /// Called often (each quarter second) with the time now, seconds, and whether the Space is being drawn. True once
    /// each time [minutes] of wearing have passed, when the note should show; the count then starts again. Off (0)
    /// never shows and keeps the count at 0.
    /// </summary>
    public bool Tick(double now, bool wearing, int minutes)
    {
        if (minutes <= 0)
        {
            Reset();
            return false;
        }
        if (!wearing)
        {
            pausedSince ??= now;
            lastSeen = null;
            if (now - pausedSince.Value >= BreakSeconds) worn = 0;
            return false;
        }
        if (pausedSince is double since && now - since >= BreakSeconds) worn = 0;
        pausedSince = null;
        // A long gap between calls (the PC asleep) is not wearing time.
        if (lastSeen is double last)
        {
            double step = now - last;
            if (step >= BreakSeconds) worn = 0;
            else if (step > 0) worn += step;
        }
        lastSeen = now;
        if (worn < minutes * 60.0) return false;
        worn = 0;
        return true;
    }

    /// <summary>Starts the count again from 0.</summary>
    public void Reset()
    {
        worn = 0;
        lastSeen = null;
        pausedSince = null;
    }

    /// <summary>The note's two lines for [minutes] of wearing.</summary>
    public static (string Title, string Line) Words(int minutes) =>
        ("Time for a short break", $"You have had the glasses on for {minutes} minutes. Look at something far away for a moment.");
}
