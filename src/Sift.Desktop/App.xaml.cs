using System.Windows;
using Sift.Core.Vpn;
using Sift.Desktop.Infrastructure;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels;

namespace Sift.Desktop;

public partial class App : Application
{
    private const string RefreshVpnCatalogsArgument = VpnCatalogRefreshSchedule.RefreshArgument;
    private AppState? _state;
    private TrayService? _tray;
    private NotificationScheduler? _notifications;
    private AutoUpdateScheduler? _autoUpdate;
    private AutomationService? _automation;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Any(arg => arg.Equals(RefreshVpnCatalogsArgument, StringComparison.OrdinalIgnoreCase)))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = RunHeadlessCatalogRefreshAsync();
            return;
        }

        var state = new AppState();
        _state = state;
        CrashReporter.Install(state);
        ThemeManager.Apply(state.Settings);
        state.SettingsChanged += () => ThemeManager.Apply(state.Settings);
        state.SettingsChanged += () => VpnCatalogTaskScheduler.Sync(state.Settings);
        VpnCatalogTaskScheduler.Sync(state.Settings);
        SystemParameters.StaticPropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SystemParameters.HighContrast))
                ThemeManager.Apply(state.Settings);
        };

        var viewModel = new MainViewModel(state);
        var window = new MainWindow(viewModel);
        MainWindow = window;
        _tray = new TrayService(
            () =>
            {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Show();
                window.Activate();
            },
            () => Shutdown());
        _notifications = new NotificationScheduler(state);
        _automation = new AutomationService(state);
        window.Show();
        state.AppUpdates.InstallerStarted += (_, _) => Dispatcher.Invoke(() => Shutdown());
        _autoUpdate = new AutoUpdateScheduler(state);
        state.AppUpdates.TriggerBackground();
        if (state.Settings.OnboardingCompleted)
            state.TriggerStartupAutoUpdatesInBackground();
        else
            state.TriggerAdditionalVpnStartupSync();
    }

    private async Task RunHeadlessCatalogRefreshAsync()
    {
        var exitCode = 1;
        try
        {
            var state = new AppState();
            var result = await state.RunScheduledVpnAutoUpdateAsync().ConfigureAwait(false);
            exitCode = result.Success ? 0 : 1;
        }
        catch (Exception)
        {
            // Scheduled runs are silent; the exit code reports failure.
        }
        Dispatcher.Invoke(() => Shutdown(exitCode));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _automation?.Dispose();
        _autoUpdate?.Dispose();
        _notifications?.Dispose();
        _tray?.Dispose();
        _state?.StopVpnOnExit();
        _state?.StopHttpsOnExit();
        _state?.StopEngineOnExit();
        base.OnExit(e);
    }
}
