using System.Windows;
using Sift.Desktop.Infrastructure;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels;

namespace Sift.Desktop;

public partial class App : Application
{
    private AppState? _state;
    private TrayService? _tray;
    private NotificationScheduler? _notifications;
    private AutoUpdateScheduler? _autoUpdate;
    private AutomationService? _automation;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var state = new AppState();
        _state = state;
        CrashReporter.Install(state);
        ThemeManager.Apply(state.Settings);
        state.SettingsChanged += () => ThemeManager.Apply(state.Settings);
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
        _autoUpdate = new AutoUpdateScheduler(state);
        if (state.Settings.OnboardingCompleted)
            state.TriggerStartupAutoUpdatesInBackground();
        else
            state.TriggerAdditionalVpnStartupSync();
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
