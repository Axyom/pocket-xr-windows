using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PocketXR.Core;
using PocketXR.Platform;
using PocketXR.Ui;

namespace PocketXR.Windows;

/// <summary>
/// A short note near the top of a floating screen, so it is seen in the glasses: a break reminder, or the saved
/// arrangement a shortcut has just put. Clicks go through it, it never takes the focus, and it goes by itself.
/// </summary>
public sealed class GlassesNote
{
    private Window? window;
    private Face? face;
    private DispatcherTimer? timer;
    private const double Width = 460, Height = 84;

    /// <summary>Shows [title] and [line] at the top middle of [screen] for [seconds], replacing a note already shown.</summary>
    public void Show(DisplayInfo screen, string title, string line, double seconds)
    {
        if (window == null)
        {
            face = new Face();
            window = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
                Topmost = true, ShowActivated = false, Focusable = false, ResizeMode = ResizeMode.NoResize, Content = face,
                Width = Width, Height = Height, Left = -32000, Top = -32000, WindowStartupLocation = WindowStartupLocation.Manual,
                Title = "Pocket XR note",
            };
            window.SourceInitialized += (_, _) =>
            {
                IntPtr h = new WindowInteropHelper(window).Handle;
                // Clicks pass through; no activation; not in Alt+Tab.
                SetWindowLongPtr(h, -20, new IntPtr(GetWindowLongPtr(h, -20).ToInt64() | 0x20L | 0x08000000L | 0x80L));
            };
            window.Show();
        }
        face!.Set(title, line);
        window.Title = $"Pocket XR: {title}";
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        int w = (int)Math.Round(Width * scale), h2 = (int)Math.Round(Height * scale);
        int x = screen.X + (screen.Width - w) / 2, y = screen.Y + (int)Math.Round(screen.Height * 0.08);
        SetWindowPos(hwnd, new IntPtr(-1), x, y, w, h2, 0x0010 | 0x0040);
        timer?.Stop();
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => Close();
        timer.Start();
    }

    public void Close()
    {
        timer?.Stop();
        timer = null;
        window?.Close();
        window = null;
        face = null;
    }

    /// <summary>A card: the title in the accent colour's rim, the line under it.</summary>
    public sealed class Face : FrameworkElement
    {
        private string title = "", line = "";

        public Face()
        {
            Width = GlassesNote.Width;
            Height = GlassesNote.Height;
            IsHitTestVisible = false;
        }

        public void Set(string title, string line)
        {
            this.title = title;
            this.line = line;
            AutomationProperties.SetName(this, $"{title}. {line}");
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var card = new Rect(0.5, 0.5, Width - 1, Height - 1);
            dc.DrawRoundedRectangle(Theme.B(Look.Card.Alpha(0.96)), new Pen(Theme.B(Look.Accent.Alpha(0.6)), 1.5), card, 18, 18);
            const double pad = 22;
            FormattedText head = Draw.Text(title, 18, Theme.Ink, FontWeights.SemiBold, dip);
            head.MaxTextWidth = Width - 2 * pad;
            head.MaxLineCount = 1;
            head.Trimming = TextTrimming.CharacterEllipsis;
            FormattedText words = Draw.Text(line, 14, Theme.Ink2, FontWeights.Normal, dip);
            words.MaxTextWidth = Width - 2 * pad;
            words.MaxLineCount = 2;
            words.Trimming = TextTrimming.CharacterEllipsis;
            double total = head.Height + (line.Length > 0 ? 4 + words.Height : 0);
            double top = (Height - total) / 2;
            dc.DrawText(head, new Point(pad, top));
            if (line.Length > 0) dc.DrawText(words, new Point(pad, top + head.Height + 4));
        }
    }

    public static void Pictures(string folder)
    {
        (string t, string l) = BreakReminder.Words(30);
        var face = new Face();
        face.Set(t, l);
        UiRender.Png(Path.Combine(folder, "glasses-note-break.png"), face);
        var saved = new Face();
        saved.Set("Arrangement 2", "Saved arrangement 2 of 3");
        UiRender.Png(Path.Combine(folder, "glasses-note-arrangement.png"), saved);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
}
