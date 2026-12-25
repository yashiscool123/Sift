using System.Windows.Threading;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

/// <summary>Checks filter, VPN and app auto-update intervals in the background.</summary>
public sealed class AutoUpdateScheduler : IDisposable
{
    private readonly AppState _app;
    private readonly DispatcherTimer _timer;

    public AutoUpdateScheduler(AppState app)
    {
        _app = app;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _timer.Tick += (_, _) =>
        {
            _app.TriggerScheduledAutoUpdatesInBackground();
            _app.AppUpdates.TriggerBackground();
        };
        _timer.Start();
    }

    public void Dispose() => _timer.Stop();
}
