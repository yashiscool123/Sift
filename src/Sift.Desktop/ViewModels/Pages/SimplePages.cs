using System.Collections.ObjectModel;
using Sift.Core.Dns;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed record ActivityBar(string Label, int Count, double BarWidth, string Detail);

public sealed partial class StatisticsViewModel : PageViewModel
{
    [ObservableProperty]
    private string _selectedRange;

    public StatisticsViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedRange = "24 Hours";
        System.Windows.WeakEventManager<QuerySession, EventArgs>.AddHandler(
            state.App.Queries, nameof(QuerySession.Changed), OnQueriesChanged);
        System.Windows.WeakEventManager<Sift.Core.GeoIp.GeoIpService, EventArgs>.AddHandler(
            state.App.GeoIp, nameof(Sift.Core.GeoIp.GeoIpService.Changed), OnQueriesChanged);
        Refresh();
    }

    private QuerySession Session => State.App.Queries;
    public IReadOnlyList<string> Ranges { get; } = ["24 Hours", "7 Days", "4 Weeks", "12 Months"];
    public string AllTimeQueries => Session.Count.ToString();
    public string AllTimeBlocked => Session.BlockedCount.ToString();
    public string TodayQueries => Session.CountSince(TodayStart).ToString();
    public string TodayBlocked => Session.BlockedCountSince(TodayStart).ToString();
    public string BlockRate => QuerySession.FormatBlockRate(Session.BlockedCount, Session.Count);
    public bool HasData => Session.Count > 0;
    public bool HasReasons => ReasonLines.Count > 0;
    public bool HasActivity => ActivityRows.Any(a => a.Count > 0);
    public ObservableCollection<string> ReasonLines { get; } = [];
    public ObservableCollection<ActivityBar> ActivityRows { get; } = [];
    public ObservableCollection<string> TopBlockedLines { get; } = [];
    public bool HasTopBlocked => TopBlockedLines.Count > 0;
    public string TopBlockedEmpty => "No blocked domains in this session yet.";
    public string EmptyTitle => HasData ? "Session in progress" : "No activity yet";
    public string EmptyText => HasData
        ? "No queries in this time range. The session only holds queries since the local test started."
        : "Statistics appear after you start local test on Home and send DNS queries to 127.0.0.1:53053.";
    public ObservableCollection<string> DestinationLines { get; } = [];
    public bool HasDestinations => DestinationLines.Count > 0;
    public string DestinationsEmpty => !State.App.GeoIp.GetStatus().Available
        ? "Traffic destinations need the GeoIP database. Download it in Settings > GeoIP Database."
        : "No resolved destination addresses in this session yet.";
    public string ReasonsEmpty => "Block reasons appear after the engine blocks a query.";

    private static DateTimeOffset TodayStart => new(DateTimeOffset.Now.Date);

    partial void OnSelectedRangeChanged(string value) => Refresh();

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
        TopBlockedLines.Clear();
        foreach (var line in Session.TopBlocked(8)) TopBlockedLines.Add(line);
        BuildActivity();
        DestinationLines.Clear();
        var db = State.App.GeoIp.GetDatabase();
        if (db is not null)
        {
            var groups = Session.Snapshot(QueryFilter.All, 1000)
                .Where(r => !r.Blocked && System.Net.IPAddress.TryParse(r.Ip, out _))
                .Select(r => db.Lookup(r.Ip))
                .Where(c => c is not null)
                .GroupBy(c => c!)
                .OrderByDescending(g => g.Count())
                .Take(8);
            foreach (var group in groups)
                DestinationLines.Add($"{Sift.Core.GeoIp.GeoIpDatabase.CountryName(group.Key)} ({group.Key}) · {group.Count()} queries");
        }
        OnPropertyChanged(nameof(HasDestinations));
        OnPropertyChanged(nameof(DestinationsEmpty));
        OnPropertyChanged(nameof(AllTimeQueries));
        OnPropertyChanged(nameof(AllTimeBlocked));
        OnPropertyChanged(nameof(TodayQueries));
        OnPropertyChanged(nameof(TodayBlocked));
        OnPropertyChanged(nameof(BlockRate));
        OnPropertyChanged(nameof(HasData));
        OnPropertyChanged(nameof(HasReasons));
        OnPropertyChanged(nameof(HasActivity));
        OnPropertyChanged(nameof(HasTopBlocked));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }

    private void BuildActivity()
    {
        ActivityRows.Clear();
        var records = Session.Snapshot(QueryFilter.All, 1000);
        var now = DateTimeOffset.Now;
        var buckets = new List<(string Label, DateTimeOffset From, DateTimeOffset To)>();
        if (SelectedRange == "24 Hours")
        {
            var start = new DateTimeOffset(now.Date.AddHours(now.Hour), now.Offset).AddHours(-23);
            for (var i = 0; i < 24; i++)
            {
                var from = start.AddHours(i);
                buckets.Add((from.ToLocalTime().ToString("HH:00"), from, from.AddHours(1)));
            }
        }
        else if (SelectedRange == "12 Months")
        {
            var first = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset).AddMonths(-11);
            for (var i = 0; i < 12; i++)
            {
                var from = first.AddMonths(i);
                buckets.Add((from.ToString("MMM"), from, from.AddMonths(1)));
            }
        }
        else
        {
            var days = SelectedRange == "7 Days" ? 7 : 28;
            var firstDay = new DateTimeOffset(now.Date, now.Offset).AddDays(-(days - 1));
            for (var i = 0; i < days; i++)
            {
                var from = firstDay.AddDays(i);
                buckets.Add((from.ToString("MM-dd"), from, from.AddDays(1)));
            }
        }
        var counts = buckets.Select(b => records.Count(r => r.Time >= b.From && r.Time < b.To)).ToList();
        var max = counts.Count == 0 ? 0 : counts.Max();
        for (var i = 0; i < buckets.Count; i++)
        {
            var width = counts[i] == 0 || max == 0 ? 0 : Math.Max(4, 220.0 * counts[i] / max);
            ActivityRows.Add(new ActivityBar(buckets[i].Label, counts[i], width, $"{buckets[i].Label}: {counts[i]} quer{(counts[i] == 1 ? "y" : "ies")}"));
        }
    }
}

public sealed record LogRow(QueryRecord Record, string Domain, string Status, string Detail);

public sealed partial class LogsViewModel : PageViewModel
{
    [ObservableProperty]
    private string _selectedFilter;

    [ObservableProperty]
    private string _searchText = "";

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
        : "Choose another filter or clear the search to see other entries.";
    public string SortLabel => "Newest first";

    partial void OnSelectedFilterChanged(string value) => Refresh();
    partial void OnSearchTextChanged(string value) => Refresh();

    [RelayCommand]
    private void SetFilter(string? filter)
    {
        if (filter is "All" or "Blocked" or "Allowed") SelectedFilter = filter;
    }

    [RelayCommand]
    private void ShowDetail(LogRow? row)
    {
        if (row is null) return;
        Host.ShowOverlay(new LogDetailSheetViewModel(Host, State, row.Record));
    }

    [RelayCommand]
    private void ClearLogs()
    {
        if (Session.Count == 0) return;
        Host.ShowOverlay(new ConfirmDialogViewModel("Clear logs", "Delete all query logs from this session? This cannot be undone.", "Clear", () =>
        {
            Session.Clear();
            Host.ShowSnackbar("Logs cleared.");
        }));
    }

    [RelayCommand]
    private void ExportLogs()
    {
        var message = Sift.Desktop.Services.LogFileExporter.ExportWithDialog(Host, State);
        if (message.Length > 0) Host.ShowSnackbar(message);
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
        var search = SearchText.Trim();
        foreach (var r in Session.Snapshot(Filter, 300))
        {
            if (search.Length > 0 && !r.Domain.Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
            var status = r.Blocked ? "Blocked" : "Allowed";
            var detail = r.Blocked
                ? $"{r.Time:HH:mm:ss} · {r.Ms} ms · {QuerySession.BlockReasonLabel(r.BlockedBy)}"
                : $"{r.Time:HH:mm:ss} · {r.Ms} ms · {(r.Ip.Length > 0 ? r.Ip : "no answer")}";
            Rows.Add(new LogRow(r, r.Domain, status, detail));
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
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) OnPropertyChanged(nameof(EngineNote));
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
            if (!ok && State.App.Engine.State == EngineState.Faulted)
                Host.ShowSnackbar("Local test could not restart: " + (State.App.Engine.LastError ?? "unknown error"));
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
            "DNS leak testing is not implemented on Windows. Use System protection to check whether system DNS points to 127.0.0.1, and check the DNS Server page for the active upstream server."));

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
    public string Note => "English is the current interface language on Windows.";
}

public sealed partial class AboutViewModel : PageViewModel
{
    public AboutViewModel(IShell host, ShellState state) : base(host, state)
    {
    }

    public string Brand => AppSettings.AppName;
    public string Version => $"{Sift.Desktop.Services.AppVersion.Display} — Windows release";
    public string License => "GPL-3.0";
    public string BrandNotice => "Sift is a free, open-source ad blocker for Windows. It shares the Sift name and GPL-3.0 code with the Android project.";
    public string Attribution => "Derived from the Sift Android project (GPL-3.0). Modified for Windows.";
    public string PrivacyNote => "All data stays on this PC unless you opt in to anonymous crash reports, which upload to GitHub Issues when configured.";
    public string DataFolderNote => "Settings and rules: %LOCALAPPDATA%\\Sift";
    public string SourceCodeUrl => "https://github.com/yashiscool123/Sift";
    public string WebsiteUrl => "https://github.com/yashiscool123/sift";
    public string PrivacyPolicyUrl => "https://github.com/yashiscool123/Sift/blob/main/PrivacyPolicy.md";
    public string LicenseUrl => "https://github.com/yashiscool123/Sift/blob/main/LICENSE";
    public string ContactUrl => "mailto:yashiscool@gmail.com";

    [RelayCommand]
    private void OpenLink(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Host.ShowSnackbar("Could not open link: " + ex.Message);
        }
    }
}
