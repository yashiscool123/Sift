using System.Collections.ObjectModel;
using System.Windows;
using Sift.Core.Engine;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class HomeViewModel : PageViewModel
{
    [ObservableProperty]
    private bool _isEditing;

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

    public string StatusTitle => Engine.State switch
    {
        EngineState.Running => "Local test mode",
        EngineState.Starting => "Starting local test",
        EngineState.Faulted => "Engine error",
        _ => "Not connected",
    };

    public string StatusText => Engine.State switch
    {
        EngineState.Running =>
            $"DNS filtering runs on {EngineOptions.DefaultHost}:{Engine.Port} for manual tests. " +
            "Enabled filter lists, Domain Rules and ML rules apply. Windows DNS is not changed.",
        EngineState.Starting => "Starting the local DNS helper on the loopback address.",
        EngineState.Faulted => Engine.LastError ?? "The local engine could not start.",
        _ => "Protection is not set up yet. Start local test, or open System protection in Settings to send system DNS through Sift.",
    };

    public string PowerCaption => Engine.State switch
    {
        EngineState.Running => "Stop local test",
        EngineState.Starting => "Starting…",
        _ => "Start local test",
    };

    public string RoutingPill => Engine.State switch
    {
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

    [RelayCommand]
    private async Task ToggleEngineAsync()
    {
        if (Engine.State == EngineState.Starting) return;
        if (Engine.State == EngineState.Running)
        {
            await State.App.StopLocalEngineAsync();
            RaiseEngineState();
            Host.ShowSnackbar("Local test mode stopped.");
            return;
        }

        var started = await State.App.StartLocalEngineAsync();
        RaiseEngineState();
        if (started)
        {
            Host.ShowSnackbar($"Local test mode started on {EngineOptions.DefaultHost}:{Engine.Port}.");
        }
        else
        {
            var reason = Engine.LastError ?? "unknown error";
            Host.ShowSnackbar("Engine could not start: " + reason);
        }
    }

    [RelayCommand]
    private void ToggleEdit() => IsEditing = !IsEditing;

    [RelayCommand]
    private void OpenStatistics() => Host.Navigate(new StatisticsViewModel(Host, State));

    [RelayCommand]
    private void OpenLogs() => Host.Navigate(new LogsViewModel(Host, State));

    [RelayCommand]
    private void OpenBrowser() => Host.Navigate(new BrowserViewModel(Host, State));

    [RelayCommand]
    private void OpenTestPage() =>
        Host.ShowOverlay(new InfoSheetViewModel("Test ad blocking",
            $"Local test mode runs a DNS server on {EngineOptions.DefaultHost}:{Engine.Port} only. To use a browser with it, install System protection in Settings so system DNS uses Sift, or point the browser to {EngineOptions.DefaultHost}:{Engine.Port}."));

    [RelayCommand]
    private void OpenDns() => Host.OpenSettingsPage(new DnsServerViewModel(Host, State));

    [RelayCommand]
    private void OpenFirewall() => Host.SelectTab(TabKind.Firewall);

    [RelayCommand]
    private void OpenFilter() => Host.SelectTab(TabKind.Filter);

    [RelayCommand]
    private void OpenDomainRules() => Host.SelectTab(TabKind.DomainRules);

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
