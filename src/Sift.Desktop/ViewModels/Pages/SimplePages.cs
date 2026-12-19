using System.Collections.ObjectModel;
using Sift.Core.Dns;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class StatisticsViewModel : PageViewModel
{
    [ObservableProperty]
    private string _selectedRange;

    public StatisticsViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedRange = "24 Hours";
        System.Windows.WeakEventManager<QuerySession, EventArgs>.AddHandler(
            state.App.Queries, nameof(QuerySession.Changed), OnQueriesChanged);
        Refresh();
    }

    private QuerySession Session => State.App.Queries;
    public IReadOnlyList<string> Ranges { get; } = ["24 Hours", "7 Days", "4 Weeks", "12 Months"];
    public string AllTimeQueries => Session.Count.ToString();
    public string AllTimeBlocked => Session.BlockedCount.ToString();
    public string TodayQueries => AllTimeQueries;
    public string TodayBlocked => AllTimeBlocked;
    public string BlockRate => QuerySession.FormatBlockRate(Session.BlockedCount, Session.Count);
    public bool HasData => Session.Count > 0;
    public bool HasReasons => ReasonLines.Count > 0;
    public ObservableCollection<string> ReasonLines { get; } = [];
    public string EmptyTitle => HasData ? "Session in progress" : "No activity yet";
    public string EmptyText => HasData
        ? "The activity graph is not included in this build. The counts and lists on this page are real session data."
        : "Statistics appear after you start local test on Home and send DNS queries to 127.0.0.1:53053.";
    public string DestinationsEmpty => "Traffic destinations need the GeoIP database, which is not included in this build.";
    public string ReasonsEmpty => "Block reasons appear after the engine blocks a query.";

    private void OnQueriesChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) Refresh();
        else dispatcher.BeginInvoke(Refresh);
    }

    private void Refresh()
    {
        ReasonLines.Clear();
        foreach (var line in Session.BlockReasons(5)) ReasonLines.Add(line);
        OnPropertyChanged(nameof(AllTimeQueries));
        OnPropertyChanged(nameof(AllTimeBlocked));
        OnPropertyChanged(nameof(TodayQueries));
        OnPropertyChanged(nameof(TodayBlocked));
        OnPropertyChanged(nameof(BlockRate));
        OnPropertyChanged(nameof(HasData));
        OnPropertyChanged(nameof(HasReasons));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }
}

public sealed record LogRow(string Domain, string Status, string Detail);

public sealed partial class LogsViewModel : PageViewModel
{
    [ObservableProperty]
    private string _selectedFilter;

    public LogsViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedFilter = "All";
        System.Windows.WeakEventManager<QuerySession, EventArgs>.AddHandler(
            state.App.Queries, nameof(QuerySession.Changed), OnQueriesChanged);
        Refresh();
    }

    private QuerySession Session => State.App.Queries;
    public IReadOnlyList<string> Filters { get; } = ["All", "Blocked", "Allowed"];
    public ObservableCollection<LogRow> Rows { get; } = [];
    public bool HasLogs => Rows.Count > 0;
    public bool ShowEmpty => !HasLogs;
    public bool IsFilterAll => SelectedFilter == "All";
    public bool IsFilterBlocked => SelectedFilter == "Blocked";
    public bool IsFilterAllowed => SelectedFilter == "Allowed";
    public string ClearLabel => Session.Count == 0
        ? "No logs to clear"
        : $"{Session.Count} session {(Session.Count == 1 ? "entry" : "entries")} · memory only";
    public string EmptyTitle => Session.Count == 0 ? "No DNS query logs yet" : "No matching entries";
    public string EmptyText => Session.Count == 0
        ? "Start local test on Home, then send DNS queries to 127.0.0.1:53053. Logs stay in memory on this PC and clear when the app closes."
        : "Choose another filter to see other entries.";
    public string SortLabel => "Newest first";

    partial void OnSelectedFilterChanged(string value) => Refresh();

    [RelayCommand]
    private void SetFilter(string? filter)
    {
        if (filter is "All" or "Blocked" or "Allowed") SelectedFilter = filter;
    }

    [RelayCommand]
    private void ClearLogs()
    {
        if (Session.Count == 0) return;
        Session.Clear();
        Host.ShowSnackbar("Logs cleared.");
    }

    private QueryFilter Filter => SelectedFilter switch
    {
        "Blocked" => QueryFilter.Blocked,
        "Allowed" => QueryFilter.Allowed,
        _ => QueryFilter.All,
    };

    private void OnQueriesChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) Refresh();
        else dispatcher.BeginInvoke(Refresh);
    }

    private void Refresh()
    {
        Rows.Clear();
        foreach (var r in Session.Snapshot(Filter, 300))
        {
            var status = r.Blocked ? "Blocked" : "Allowed";
            var detail = r.Blocked
                ? $"{r.Time:HH:mm:ss} · {r.Ms} ms · {QuerySession.BlockReasonLabel(r.BlockedBy)}"
                : $"{r.Time:HH:mm:ss} · {r.Ms} ms · {(r.Ip.Length > 0 ? r.Ip : "no answer")}";
            Rows.Add(new LogRow(r.Domain, status, detail));
        }
        OnPropertyChanged(nameof(HasLogs));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterBlocked));
        OnPropertyChanged(nameof(IsFilterAllowed));
        OnPropertyChanged(nameof(ClearLabel));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }
}

public sealed partial class FilterViewModel : PageViewModel
{
    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedChip;

    public FilterViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedChip = "All";
        System.Windows.WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            state.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
    }

    public IReadOnlyList<string> Chips { get; } = ["All", "Starred", "Ad Blocking"];
    public bool HasLists => false;
    public bool IsSearching => SearchText.Trim().Length > 0;
    public string EmptyTitle => IsSearching ? "No matches" : "No filter lists yet";
    public string EmptyText => IsSearching
        ? "No filter list matches your search."
        : "Filter downloads and the built-in catalog are not included in this build. Domain Rules entries are applied in local test mode.";
    public string ServiceNote => State.App.Engine.State switch
    {
        EngineState.Running => $"Engine: local test mode on 127.0.0.1:{State.App.Engine.Port}",
        EngineState.Starting => "Engine: starting local test mode…",
        EngineState.Faulted => "Engine: error",
        _ => "Engine: not running",
    };

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) OnPropertyChanged(nameof(ServiceNote));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(ServiceNote)));
    }

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }

    [RelayCommand]
    private void AddFilter() =>
        Host.ShowOverlay(new InfoSheetViewModel("Add a filter list",
            "Custom filter lists and URL downloads are not included in this build. Use Domain Rules to add domains."));

    [RelayCommand]
    private void UpdateAll() =>
        Host.ShowOverlay(new InfoSheetViewModel("Update filter lists",
            "Filter list updates are not included in this build. No list was downloaded."));
}

public sealed partial class FirewallViewModel : PageViewModel
{
    [ObservableProperty]
    private string _selectedAppTab;

    [ObservableProperty]
    private string _selectedFilter;

    public FirewallViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedAppTab = "User Apps";
        _selectedFilter = "All";
    }

    public IReadOnlyList<string> AppTabs { get; } = ["User Apps", "System Apps"];
    public IReadOnlyList<string> Filters { get; } = ["All", "Blocked", "Allowed"];
    public bool IsFirewallAvailable => false;
    public bool HasApps => false;
    public string StatusText => "Not available in this build";
    public string EmptyTitle => "Windows firewall is not set up";
    public string EmptyText => "Per-app blocking and port rules apply with Windows Filtering Platform (WFP) in a later stage. No app list is shown because no rules can be applied yet.";
    public string MobileDataNote => "Windows PCs use Wi-Fi and Ethernet. Android's mobile-data rules have no direct Windows equivalent.";

    [RelayCommand]
    private void OpenPortRules() =>
        Host.ShowOverlay(new InfoSheetViewModel("Port Rules",
            "Port rules arrive with the Windows firewall stage. No rule was added."));

    [RelayCommand]
    private void RefreshApps() =>
        Host.ShowOverlay(new InfoSheetViewModel("Refresh apps",
            "The installed app list arrives with the Windows firewall stage."));
}

public sealed partial class UnavailableViewModel : PageViewModel
{
    public UnavailableViewModel(IShell host, ShellState state, string title, string message, string icon = Glyphs.Info)
        : base(host, state)
    {
        Title = title;
        Message = message;
        Icon = icon;
    }

    public string Title { get; }
    public string Message { get; }
    public string Icon { get; }
    public string BackLabel => "Back to Home";
}

public sealed partial class DnsServerViewModel : PageViewModel
{
    [ObservableProperty]
    private DnsProvider _selectedProvider;

    [ObservableProperty]
    private string _pingNote = "";

    [ObservableProperty]
    private bool _isPinging;

    public DnsServerViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedProvider = DnsProviderCatalog.Get(Settings.DnsProviderId);
        System.Windows.WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            State.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
    }

    public IReadOnlyList<DnsProvider> Providers => DnsProviderCatalog.All;
    public string EngineNote => State.App.Engine.State switch
    {
        EngineState.Running => $"Filtering engine: local test mode on 127.0.0.1:{State.App.Engine.Port}",
        EngineState.Starting => "Filtering engine: starting local test mode…",
        EngineState.Faulted => "Filtering engine: error (" + (State.App.Engine.LastError ?? "unknown") + ")",
        _ => "Filtering engine: not running",
    };
    public string ActiveName => SelectedProvider.Name;
    public string ActiveProtocol => "Plain UDP";
    public string ActiveAddress => SelectedProvider.Address;
    public string ActiveFallback => Settings.FallbackDnsAddress;
    public string ResponseLabel => Settings.DnsResponseType switch
    {
        DnsResponseType.Nxdomain => "NXDOMAIN",
        DnsResponseType.Refused => "REFUSED",
        _ => $"Custom IP ({Settings.CustomBlockIp})",
    };
    public string SortLabel => "Sort: Fastest";
    public string ProviderCountLabel => $"{Providers.Count} providers";

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) OnPropertyChanged(nameof(EngineNote));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(EngineNote)));
    }

    partial void OnSelectedProviderChanged(DnsProvider value)
    {
        if (value is null) return;
        Settings.DnsProviderId = value.Id;
        State.Save();
        OnPropertyChanged(nameof(ActiveName));
        OnPropertyChanged(nameof(ActiveAddress));
        _ = RestartIfRunningAsync();
    }

    private async Task RestartIfRunningAsync()
    {
        if (State.App.Engine.State != EngineState.Running) return;
        try
        {
            var ok = await State.App.RefreshEngineIfRunningAsync();
            if (!ok) Host.ShowSnackbar("Local test could not restart: " + (State.App.Engine.LastError ?? "unknown error"));
        }
        catch (Exception ex)
        {
            Host.ShowSnackbar("Local test could not restart: " + ex.Message);
        }
    }

    [RelayCommand]
    private void OpenResponseType() =>
        Host.ShowOverlay(new DnsResponseSheetViewModel(Host, State), () => OnPropertyChanged(nameof(ResponseLabel)));

    [RelayCommand]
    private void CheckLeak() =>
        Host.ShowOverlay(new InfoSheetViewModel("Check DNS leak",
            "The DNS leak test needs system DNS and an authorized leak-test endpoint. It is not available in this build."));

    [RelayCommand]
    private async Task PingAllAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        PingNote = "Testing DNS servers…";
        try
        {
            var results = await DnsPinger.PingAllAsync(Providers);
            var lines = results.Select(r => r.Line).ToList();
            lines.Add("");
            lines.Add("Test query: example.com over UDP port 53. No reply means a timeout or blocked network. System Default is not tested.");
            Host.ShowOverlay(new InfoSheetViewModel("Ping all DNS servers", string.Join(Environment.NewLine, lines)));
        }
        finally
        {
            IsPinging = false;
            PingNote = "";
        }
    }

    [RelayCommand]
    private async Task FastestDnsAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        PingNote = "Testing DNS servers…";
        try
        {
            var results = await DnsPinger.PingAllAsync(Providers);
            var fastest = DnsPinger.Fastest(results);
            if (fastest is null)
            {
                Host.ShowOverlay(new InfoSheetViewModel("Fastest DNS",
                    "No DNS server replied. Check the network connection and try again. No setting was changed."));
                return;
            }
            SelectedProvider = fastest.Provider;
            Host.ShowSnackbar($"Fastest DNS: {fastest.Provider.Name} ({fastest.LatencyMs} ms).");
        }
        finally
        {
            IsPinging = false;
            PingNote = "";
        }
    }
}

public sealed class LanguageViewModel : PageViewModel
{
    public LanguageViewModel(IShell host, ShellState state) : base(host, state)
    {
    }

    public IReadOnlyList<string> Languages { get; } = ["English"];
    public string SelectedLanguage { get; set; } = "English";
    public string SystemLabel => "System language";
    public string SystemValue => "English (Windows)";
    public string Note => "English is the only translated language in this build. Vietnamese will be added after translation review.";
}

public sealed class AboutViewModel : PageViewModel
{
    public AboutViewModel(IShell host, ShellState state) : base(host, state)
    {
    }

    public string Brand => AppSettings.PlaceholderBrand;
    public string Version => "0.1.0 — Local test build";
    public string License => "GPL-3.0";
    public string BrandNotice => "Sift is the app name for this build. It uses a generic mark; the BlockAds logo and app icon are not used.";
    public string Attribution => "Derived from the Sift Android project (GPL-3.0). Modified for Windows.";
    public string PrivacyNote => "All data stays on this PC. There is no telemetry in this build.";
    public string DataFolderNote => "Settings and rules: %LOCALAPPDATA%\\Sift";
}
