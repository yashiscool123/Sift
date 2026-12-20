using System.Windows;
using Sift.Desktop.Infrastructure;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels;

namespace Sift.Desktop;

public partial class App : Application
{
    private AppState? _state;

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
        window.Show();
        if (state.Settings.OnboardingCompleted)
            state.TriggerFilterAutoUpdateInBackground();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _state?.StopVpnOnExit();
        _state?.StopHttpsOnExit();
        _state?.StopEngineOnExit();
        base.OnExit(e);
    }
}
