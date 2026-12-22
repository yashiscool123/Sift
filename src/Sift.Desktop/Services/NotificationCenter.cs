using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Sift.Desktop.Infrastructure;
using Forms = System.Windows.Forms;

namespace Sift.Desktop.Services;

/// <summary>Broadcasts app notifications to the tray icon or another sink.</summary>
public static class NotificationService
{
    public static Action<string, string>? Sink { get; set; }

    public static void Notify(string title, string message)
    {
        try { Sink?.Invoke(title, message); }
        catch (Exception)
        {
            // Notifications must never break background work.
        }
    }
}

/// <summary>Windows tray icon with notifications for filter updates, milestones and daily summary.</summary>
public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private bool _disposed;

    public TrayService(Action openWindow, Action exitApp)
    {
        Icon icon;
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "sift.ico");
            icon = File.Exists(icoPath) ? new Icon(icoPath) : SystemIcons.Shield;
        }
        catch (Exception)
        {
            icon = SystemIcons.Shield;
        }
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Sift", null, (_, _) => openWindow());
        menu.Items.Add("Exit", null, (_, _) => exitApp());
        _icon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "Sift",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _icon.DoubleClick += (_, _) => openWindow();
        _icon.BalloonTipClicked += (_, _) => openWindow();
        NotificationService.Sink = (title, message) =>
        {
            _icon.BalloonTipTitle = title;
            _icon.BalloonTipText = message;
            _icon.ShowBalloonTip(5000);
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        NotificationService.Sink = null;
        try
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
        catch (Exception) { }
    }
}

/// <summary>Checks once per day after 20:00 local time for the daily summary notification.</summary>
public sealed class NotificationScheduler : IDisposable
{
    private static readonly long[] Milestones = [100, 1000, 5000, 10000, 50000, 100000, 500000, 1000000];
    private readonly AppState _app;
    private readonly DispatcherTimer _timer;

    public NotificationScheduler(AppState app)
    {
        _app = app;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _timer.Tick += (_, _) => CheckDailySummary();
        _timer.Start();
        CheckDailySummary();
    }

    public static long NextMilestone(long blocked, long lastNotified)
    {
        foreach (var milestone in Milestones)
            if (blocked >= milestone && milestone > lastNotified) return milestone;
        return 0;
    }

    private void CheckDailySummary()
    {
        var settings = _app.Settings;
        if (!settings.DailySummary) return;
        var now = DateTimeOffset.Now;
        if (now.Hour < 20) return;
        var todayStart = new DateTimeOffset(now.Date, now.Offset);
        var last = settings.LastDailySummaryUnix > 0
            ? DateTimeOffset.FromUnixTimeSeconds(settings.LastDailySummaryUnix).ToLocalTime()
            : DateTimeOffset.MinValue;
        if (last.Date >= now.Date) return;
        var queries = _app.Queries.CountSince(todayStart);
        var blocked = _app.Queries.BlockedCountSince(todayStart);
        var rate = Sift.Core.Engine.QuerySession.FormatBlockRate(blocked, queries);
        settings.LastDailySummaryUnix = now.ToUnixTimeSeconds();
        _app.Save();
        NotificationService.Notify("Sift daily summary",
            $"Today: {queries:N0} queries, {blocked:N0} blocked ({rate}).");
    }

    public void Dispose() => _timer.Stop();
}
