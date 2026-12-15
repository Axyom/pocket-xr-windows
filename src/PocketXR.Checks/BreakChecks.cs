using System;
using System.Text;
using PocketXR.Core;

namespace PocketXR.Checks;

/// <summary>Break reminders and the saved arrangements a shortcut steps through (dann1551, December 2026).</summary>
public static class BreakChecks
{
    /// <summary>Runs [b] every quarter second from [from] for [seconds]; how many reminders came.</summary>
    private static int Run(BreakReminder b, ref double t, double seconds, bool wearing, int minutes)
    {
        int shown = 0;
        double end = t + seconds;
        for (; t < end; t += 0.25)
            if (b.Tick(t, wearing, minutes)) shown++;
        return shown;
    }

    public static void Run()
    {
        // Off: never, and nothing counted.
        var off = new BreakReminder();
        double t = 100;
        Check.That(Run(off, ref t, 3 * 3600, true, 0) == 0 && off.WornSeconds == 0, "breaks: off never reminds");

        // 30 minutes: once at 30 of wearing, again at 60.
        var b = new BreakReminder();
        t = 100;
        Check.That(Run(b, ref t, 29 * 60 + 59, true, 30) == 0, "breaks: nothing before 30 minutes");
        Check.That(Run(b, ref t, 2, true, 30) == 1, "breaks: a reminder at 30 minutes");
        Check.That(Run(b, ref t, 30 * 60, true, 30) == 1, "breaks: the next one 30 minutes later");

        // A short pause keeps the count; a pause of 5 minutes or more is a break.
        var p = new BreakReminder();
        t = 100;
        Run(p, ref t, 20 * 60, true, 30);
        Run(p, ref t, 2 * 60, false, 30);
        Check.That(Run(p, ref t, 10 * 60 + 1, true, 30) == 1, "breaks: a 2 minute pause does not start the count again");
        var q = new BreakReminder();
        t = 100;
        Run(q, ref t, 20 * 60, true, 30);
        Run(q, ref t, 6 * 60, false, 30);
        Check.That(Run(q, ref t, 29 * 60, true, 30) == 0 && Run(q, ref t, 2 * 60, true, 30) == 1,
            "breaks: a 6 minute pause starts the count again");

        // The PC asleep (a long gap between ticks while drawn) is not wearing time.
        var s = new BreakReminder();
        Check.That(!s.Tick(0, true, 20) && !s.Tick(10, true, 20) && !s.Tick(3600, true, 20) && s.WornSeconds < 1,
            "breaks: an hour asleep is not counted");

        // Turned off part way: the count is gone.
        var r = new BreakReminder();
        t = 0;
        Run(r, ref t, 15 * 60, true, 20);
        r.Tick(t, true, 0);
        Check.That(r.WornSeconds == 0, "breaks: turning it off clears the count");

        // Settings: off at first, kept, and brought to a choice.
        var settings = new SpaceSettings();
        Check.That(settings.BreakMinutes == 0, "breaks: off at first");
        settings.BreakMinutes = 45;
        SpaceSettings back = SpaceSettings.Decode(settings.Encode());
        Check.That(back.BreakMinutes == 45 && back == settings, "breaks: kept in the settings file");
        Check.That(SpaceSettings.Decode(Encoding.UTF8.GetBytes("{}")).BreakMinutes == 0, "breaks: an older file is off");
        settings.BreakMinutes = 33;
        Check.That(settings.Clamped.BreakMinutes == 30, "breaks: 33 comes back as 30");
        settings.BreakMinutes = -5;
        Check.That(settings.Clamped.BreakMinutes == 0, "breaks: below 0 is off");
        Check.That(BreakReminder.Title(0) == "Off" && BreakReminder.Title(45) == "45 min", "breaks: titles");
        Check.That(!BreakReminder.Words(30).Line.Contains(':'), "breaks: the note has no colon");

        // Saved arrangements: Apply then Matches, which the shortcut uses to find the next one.
        var a = new SpaceSettings();
        a.SaveArrangement();
        a.Layout = ArrangeLayout.Stacked;
        a.WidthDeg = 55;
        a.SaveArrangement();
        Check.That(a.Presets.Count == 2 && a.Matches(a.Presets[1]) && !a.Matches(a.Presets[0]), "arrangements: the second is in use");
        a.Apply(a.Presets[0]);
        Check.That(a.Matches(a.Presets[0]) && a.Layout == ArrangeLayout.Row && a.WidthDeg == 40, "arrangements: the first put back");
    }
}
