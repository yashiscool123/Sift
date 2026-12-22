using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Sift.Core.Engine;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class HomeViewModel : PageViewModel
{
    private DateTimeOffset? _pauseUntil;
    private DispatcherTimer? _pauseTimer;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private bool _isDnsLeakRunning;

    public HomeViewModel(IShell host, ShellState state) : base(host, state)
    {
        WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            State.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
        WeakEventManager<QuerySession, EventArgs>.AddHandler(
            State.App.Queries, nameof(QuerySession.Changed), OnQueriesChanged);
        RefreshQueries();
    }

    private EngineProcessHost Engine => State.App.Engine;
    private QuerySession Session => State.App.Queries;
    private bool IsPaused => _pauseUntil is not null;

    public string StatusTitle => IsPaused ? "Paused" : Engine.State switch
    {
        EngineState.Running => State.App.LocalTunnelActive ? "Local VPN active" : "Local filtering active",
        EngineState.Starting => "Starting local filtering",
        EngineState.Faulted => "Engine error",
        _ => "Not connected",
    };

    public string StatusText => IsPaused
        ? $"Local filtering is paused until {_pauseUntil!.Value:HH:mm}. Use Resume filtering to start it again."
        : Engine.State switch
        {
            EngineState.Running when State.App.LocalTunnelActive =>
                $"Local VPN tunnel is active: Windows DNS points to {EngineOptions.DefaultHost} and passes through Sift's filter engine on port 53. " +
                "Enabled filter lists, Domain Rules and ML rules apply. Stop filtering restores Windows DNS.",
            EngineState.Running =>
                $"DNS filtering runs on {EngineOptions.DefaultHost}:{Engine.Port}. " +
                "Enabled filter lists, Domain Rules and ML rules apply. Windows DNS is not changed.",
            EngineState.Starting => "Starting the local DNS helper on the loopback address.",
            EngineState.Faulted => Engine.LastError ?? "The local engine could not start.",
            _ => "Protection is not set up yet. Start filtering to create the local tunnel and send Windows DNS through Sift.",
        };

    public string PowerCaption => IsPaused ? "Start filtering" : Engine.State switch
    {
        EngineState.Running => "Stop filtering",
        EngineState.Starting => "Starting…",
        _ => "Start filtering",
    };

    public string PauseLabel => IsPaused ? "Resume filtering" : "Pause 15 min";
    public bool CanPause => IsPaused || Engine.State == EngineState.Running;
    public string LeakButtonLabel => IsDnsLeakRunning ? "Checking DNS leak…" : "DNS leak test";

    public string RoutingPill => IsPaused ? "Local DNS · paused" : Engine.State switch
    {
        EngineState.Running when State.App.LocalTunnelActive => $"Local VPN · {EngineOptions.DefaultHost}:53 · running",
        EngineState.Running => $"Local DNS · {EngineOptions.DefaultHost}:{Engine.Port} · running",
        EngineState.Starting => "Local DNS · starting",
        EngineState.Faulted => "Local DNS · error",
        _ => "Local DNS · not running",
    };

    public string BrandTag => "Private ad blocking for Windows";
    public string QueriesText => Session.Count.ToString();
    public string BlockedText => Session.BlockedCount.ToString();
    public string BlockRateText => QuerySession.FormatBlockRate(Session.BlockedCount, Session.Count);
    public string RuleCountText => Engine.State == EngineState.Running ? (Engine.LastRules?.Loaded ?? 0).ToString() : "0";

    public ObservableCollection<string> TrafficLines { get; } = [];
    public ObservableCollection<string> TopBlockedLines { get; } = [];
    public bool HasTraffic => TrafficLines.Count > 0;
    public bool HasTopBlocked => TopBlockedLines.Count > 0;

    public bool ShowTip => Settings.HomeTips;
    public bool ShowOverview => Settings.DashboardWidgets.Contains("overview");
    public bool ShowTraffic => Settings.DashboardWidgets.Contains("traffic");
    public bool ShowTopBlocked => Settings.DashboardWidgets.Contains("top-blocked");
    public bool CanAddOverview => !ShowOverview;
    public bool CanAddTraffic => !ShowTraffic;
    public bool CanAddTopBlocked => !ShowTopBlocked;
    public bool HasWidgets => ShowOverview || ShowTraffic || ShowTopBlocked;

    partial void OnIsDnsLeakRunningChanged(bool value) => OnPropertyChanged(nameof(LeakButtonLabel));

    [RelayCommand]
    private async Task ToggleEngineAsync()
    {
        if (Engine.State == EngineState.Starting) return;
        if (Engine.State == EngineState.Running)
        {
            ClearPause();
            var stopped = await State.App.StopLocalTunnelAsync();
            RaiseEngineState();
            Host.ShowSnackbar(stopped.Message);
            return;
        }
        ClearPause();
        var result = await State.App.StartLocalTunnelAsync();
        RaiseEngineState();
        if (result.Success)
        {
            Host.ShowSnackbar(State.App.LocalTunnelActive
                ? $"Local VPN tunnel active. Windows DNS points to {EngineOptions.DefaultHost}."
                : $"Local filtering started on {EngineOptions.DefaultHost}:{Engine.Port}.");
        }
        else
        {
            Host.ShowSnackbar("Local filtering could not start: " + result.Message);
        }
    }

    [RelayCommand]
    private async Task TogglePauseAsync()
    {
        if (Engine.State == EngineState.Starting) return;
        if (IsPaused)
        {
            ClearPause();
            var resumed = await State.App.ResumeLocalTunnelAsync();
            RaiseEngineState();
            Host.ShowSnackbar(resumed.Success
                ? (State.App.LocalTunnelActive ? "Local VPN tunnel resumed." : "Local filtering resumed.")
                : "Local filtering could not start: " + resumed.Message);
            return;
        }
        if (Engine.State != EngineState.Running)
        {
            Host.ShowSnackbar("Start filtering first to pause it.");
            return;
        }
        var wasTunnel = State.App.LocalTunnelActive;
        var paused = await State.App.PauseLocalTunnelAsync();
        if (!paused.Success)
        {
            Host.ShowSnackbar("Local filtering could not pause: " + paused.Message);
            return;
        }
        _pauseUntil = DateTimeOffset.Now.AddMinutes(15);
        _pauseTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _pauseTimer.Tick += OnPauseTimerTick;
        _pauseTimer.Start();
        RaiseEngineState();
        Host.ShowSnackbar(wasTunnel
            ? "Local filtering paused for 15 minutes. Windows DNS restored."
            : "Local filtering paused for 15 minutes.");
    }

    private void OnPauseTimerTick(object? sender, EventArgs e)
    {
        _pauseTimer?.Stop();
        _pauseTimer = null;
        _ = ResumeAfterPauseAsync();
    }

    private async Task ResumeAfterPauseAsync()
    {
        _pauseUntil = null;
        var resumed = await State.App.ResumeLocalTunnelAsync();
        RaiseEngineState();
        Host.ShowSnackbar(resumed.Success
            ? (State.App.LocalTunnelActive ? "Pause ended. Local VPN tunnel started again." : "Pause ended. Local filtering started again.")
            : "Pause ended. Local filtering could not start: " + resumed.Message);
    }

    private void ClearPause()
    {
        _pauseTimer?.Stop();
        _pauseTimer = null;
        _pauseUntil = null;
    }

    [RelayCommand]
    private void ToggleEdit() => IsEditing = !IsEditing;

    [RelayCommand]
    private void DismissTip()
    {
        Settings.HomeTips = false;
        State.Save();
        OnPropertyChanged(nameof(ShowTip));
    }

    [RelayCommand]
    private void RemoveWidget(string? key)
    {
        if (key is null) return;
        if (Settings.DashboardWidgets.Remove(key))
        {
            State.Save();
            RaiseWidgetState();
        }
    }

    [RelayCommand]
    private void AddWidget(string? key)
    {
        if (key is null) return;
        if (!Settings.DashboardWidgets.Contains(key))
        {
            Settings.DashboardWidgets.Add(key);
            State.Save();
            RaiseWidgetState();
        }
    }

    private void OnEngineChanged(object? sender, EventArgs e) => RunOnUi(RaiseEngineState);

    private void OnQueriesChanged(object? sender, EventArgs e) => RunOnUi(RefreshQueries);

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    private void RefreshQueries()
    {
        TrafficLines.Clear();
        foreach (var record in Session.Snapshot(QueryFilter.All, 5))
        {
            var state = record.Blocked ? "Blocked" : "Allowed";
            TrafficLines.Add($"{record.Domain} — {state} · {record.Ms} ms");
        }
        TopBlockedLines.Clear();
        foreach (var line in Session.TopBlocked(5)) TopBlockedLines.Add(line);

        OnPropertyChanged(nameof(QueriesText));
        OnPropertyChanged(nameof(BlockedText));
        OnPropertyChanged(nameof(BlockRateText));
        OnPropertyChanged(nameof(RuleCountText));
        OnPropertyChanged(nameof(HasTraffic));
        OnPropertyChanged(nameof(HasTopBlocked));
    }

    private void RaiseEngineState()
    {
        OnPropertyChanged(nameof(StatusTitle));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(PowerCaption));
        OnPropertyChanged(nameof(PauseLabel));
        OnPropertyChanged(nameof(CanPause));
        OnPropertyChanged(nameof(RoutingPill));
        OnPropertyChanged(nameof(RuleCountText));
    }

    private void RaiseWidgetState()
    {
        OnPropertyChanged(nameof(ShowOverview));
        OnPropertyChanged(nameof(ShowTraffic));
        OnPropertyChanged(nameof(ShowTopBlocked));
        OnPropertyChanged(nameof(CanAddOverview));
        OnPropertyChanged(nameof(CanAddTraffic));
        OnPropertyChanged(nameof(CanAddTopBlocked));
        OnPropertyChanged(nameof(HasWidgets));
    }
}
