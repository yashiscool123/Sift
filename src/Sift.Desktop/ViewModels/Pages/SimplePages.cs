using System.Collections.ObjectModel;
using System.IO;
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
    public string TopBlockedEmpty => "No blocked domains yet.";
    public string EmptyTitle => HasData ? "History in progress" : "No activity yet";
    public string EmptyText => HasData
        ? "No queries in this time range. Query history is saved on this PC and trimmed by the retention setting."
        : "Statistics appear after you start filtering on Home and send DNS queries to 127.0.0.1:53053. History stays saved on this PC.";
    public ObservableCollection<string> DestinationLines { get; } = [];
    public bool HasDestinations => DestinationLines.Count > 0;
    public string DestinationsEmpty => !State.App.GeoIp.GetStatus().Available
        ? "Traffic destinations need the GeoIP database. Download it in Settings > GeoIP Database."
        : "No resolved destination addresses in saved history yet.";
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
        : $"{Session.Count} saved {(Session.Count == 1 ? "entry" : "entries")} · kept on this PC";
    public string EmptyTitle => Session.Count == 0 ? "No DNS query logs yet" : "No matching entries";
    public string EmptyText => Session.Count == 0
        ? "Start filtering on Home, then send DNS queries to 127.0.0.1:53053. Logs are saved on this PC and survive restarts until retention removes them."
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
            State.App.ClearQueryHistory();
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
    private string _lastProviderId;

    [ObservableProperty]
    private DnsProvider _selectedProvider;

    [ObservableProperty]
    private string _pingNote = "";

    [ObservableProperty]
    private bool _isPinging;

    [ObservableProperty]
    private string _customAddress;

    [ObservableProperty]
    private string _customDohUrl;

    [ObservableProperty]
    private string _customOdoHRelay;

    [ObservableProperty]
    private string _fallbackAddress;

    public DnsServerViewModel(IShell host, ShellState state) : base(host, state)
    {
        _lastProviderId = Settings.DnsProviderId;
        _customAddress = Settings.CustomDnsAddress;
        _customDohUrl = Settings.DohUrl;
        _customOdoHRelay = Settings.OdoHRelayUrl;
        _fallbackAddress = Settings.FallbackDnsAddress;
        _selectedProvider = DnsProviderCatalog.Get(Settings.DnsProviderId);
        System.Windows.WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            State.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
    }

    public IReadOnlyList<DnsProvider> Providers => DnsProviderCatalog.All;
    public string EngineNote => State.App.Engine.State switch
    {
        EngineState.Running => $"Filtering engine: local filtering on 127.0.0.1:{State.App.Engine.Port}",
        EngineState.Starting => "Filtering engine: starting local filtering…",
        EngineState.Faulted => "Filtering engine: error (" + (State.App.Engine.LastError ?? "unknown") + ")",
        _ => "Filtering engine: not running",
    };
    public bool IsCustomProvider => SelectedProvider.Id == "custom";
    public string ActiveName => SelectedProvider.Name;
    public string ActiveProtocol => ProtocolLabel(EffectiveProtocol());
    public string ActiveAddress
    {
        get
        {
            var protocol = EffectiveProtocol();
            if (protocol is "DOH" or "ODOH" or "DOH3" or "DOQ")
            {
                var url = SelectedProvider.Id == "custom" ? Settings.DohUrl : (SelectedProvider.DohUrl.Length > 0 ? SelectedProvider.DohUrl : Settings.DohUrl);
                if (!string.IsNullOrWhiteSpace(url)) return url;
            }
            return SelectedProvider.Id == "custom"
                ? (Settings.CustomDnsAddress.Length > 0 ? Settings.CustomDnsAddress : "(not set)")
                : SelectedProvider.Address;
        }
    }
    public string ActiveFallback => Settings.FallbackDnsAddress;
    public string RelayText => string.IsNullOrWhiteSpace(Settings.OdoHRelayUrl) ? "No relay set" : Settings.OdoHRelayUrl;
    public string PreferredIpLabel => Settings.PreferredIpType switch
    {
        "ipv4" => "IPv4 only",
        "ipv6" => "IPv6 only",
        _ => "Automatic",
    };
    public string ResponseLabel => Settings.DnsResponseType switch
    {
        DnsResponseType.Nxdomain => "NXDOMAIN",
        DnsResponseType.Refused => "REFUSED",
        _ => $"Custom IP ({Settings.CustomBlockIp})",
    };
    public string SortLabel => "Protocols: Plain UDP, DoH, DoT, DoQ, ODoH, DoH3";
    public string ProviderCountLabel => $"{Providers.Count} providers";

    private string EffectiveProtocol() =>
        EngineOptions.NormalizeProtocol(Settings.DnsProtocol,
            Settings.DohUrl.Length > 0 ? Settings.DohUrl : SelectedProvider.DohUrl);

    private static string ProtocolLabel(string code) => code switch
    {
        "DOH" => "DNS-over-HTTPS (DoH)",
        "DOT" => "DNS-over-TLS (DoT)",
        "DOQ" => "DNS-over-QUIC (DoQ)",
        "ODOH" => "Oblivious DoH (ODoH)",
        "DOH3" => "DNS-over-HTTP/3 (DoH3)",
        _ => "Plain UDP",
    };

    private void RaiseActive()
    {
        OnPropertyChanged(nameof(IsCustomProvider));
        OnPropertyChanged(nameof(ActiveName));
        OnPropertyChanged(nameof(ActiveProtocol));
        OnPropertyChanged(nameof(ActiveAddress));
        OnPropertyChanged(nameof(ActiveFallback));
        OnPropertyChanged(nameof(RelayText));
        OnPropertyChanged(nameof(PreferredIpLabel));
        OnPropertyChanged(nameof(ResponseLabel));
        OnPropertyChanged(nameof(ProviderCountLabel));
    }

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) OnPropertyChanged(nameof(EngineNote));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(EngineNote)));
    }

    partial void OnSelectedProviderChanged(DnsProvider value)
    {
        if (value is null) return;
        var previous = DnsProviderCatalog.Get(_lastProviderId);
        _lastProviderId = value.Id;
        Settings.DnsProviderId = value.Id;
        if (value.Id == "custom")
        {
            CustomAddress = Settings.CustomDnsAddress;
            CustomDohUrl = Settings.DohUrl;
            CustomOdoHRelay = Settings.OdoHRelayUrl;
        }
        else if (value.Id == "system")
        {
            Settings.DnsProtocol = "PLAIN";
            Settings.DohUrl = "";
            Settings.OdoHRelayUrl = "";
        }
        else
        {
            Settings.DnsProtocol = value.ProtocolArg;
            Settings.DohUrl = value.DohUrl;
            Settings.OdoHRelayUrl = value.OdoHRelayUrl;
            if (!string.IsNullOrEmpty(previous.Address) &&
                string.Equals(Settings.FallbackDnsAddress, previous.Address, StringComparison.OrdinalIgnoreCase))
            {
                var fallback = value.SecondaryAddress.Length > 0 ? value.SecondaryAddress : "9.9.9.9";
                Settings.FallbackDnsAddress = fallback;
                FallbackAddress = fallback;
            }
        }
        State.Save();
        RaiseActive();
        _ = RestartIfRunningAsync();
    }

    [RelayCommand]
    private void OpenProtocol()
    {
        var options = new List<ChoiceOption>
        {
            new("PLAIN", "Plain UDP · port 53", Settings.DnsProtocol == "PLAIN"),
            new("DOH", "DNS-over-HTTPS · HTTPS endpoint", Settings.DnsProtocol == "DOH"),
            new("DOT", "DNS-over-TLS · port 853", Settings.DnsProtocol == "DOT"),
            new("DOQ", "DNS-over-QUIC · quic:// endpoint", Settings.DnsProtocol == "DOQ"),
            new("ODOH", "Oblivious DoH · target URL and relay", Settings.DnsProtocol == "ODOH"),
            new("DOH3", "DNS-over-HTTP/3 · h3:// endpoint", Settings.DnsProtocol == "DOH3"),
        };
        Host.ShowOverlay(new ChoiceSheetViewModel("DNS protocol",
            "Choose how Sift talks to the upstream resolver. Encrypted protocols use the DoH or endpoint URL saved for the selected provider.",
            options, choice =>
            {
                Settings.DnsProtocol = choice;
                var provider = DnsProviderCatalog.Get(Settings.DnsProviderId);
                if (Settings.DnsProviderId != "custom" && provider.Id != "system")
                {
                    if (provider.DohUrl.Length > 0) Settings.DohUrl = provider.DohUrl;
                    if (provider.OdoHRelayUrl.Length > 0) Settings.OdoHRelayUrl = provider.OdoHRelayUrl;
                    if (string.IsNullOrWhiteSpace(Settings.CustomDnsAddress)) Settings.CustomDnsAddress = provider.Address;
                }
                else if (choice == "PLAIN" && Settings.DnsProviderId == "custom")
                {
                    Settings.DohUrl = "";
                }
                State.Save();
                RaiseActive();
                _ = RestartIfRunningAsync();
            }));
    }

    [RelayCommand]
    private void SaveCustomDns()
    {
        var protocol = EngineOptions.NormalizeProtocol(Settings.DnsProtocol, CustomDohUrl);
        var address = CustomAddress.Trim();
        var doh = CustomDohUrl.Trim();
        var relay = CustomOdoHRelay.Trim();
        if (protocol is "PLAIN" or "DOT" or "DOQ" && address.Length == 0 && (protocol == "PLAIN" || protocol == "DOT"))
        {
            Host.ShowSnackbar("Enter an upstream IP address for this protocol.");
            return;
        }
        if (protocol is "DOH" or "ODOH" or "DOH3" && doh.Length == 0)
        {
            Host.ShowSnackbar("Enter a DoH endpoint URL, for example https://dns.quad9.net/dns-query.");
            return;
        }
        if (protocol == "DOQ" && doh.Length == 0)
        {
            Host.ShowSnackbar("Enter a DoQ endpoint, for example quic://dns.adguard-dns.com.");
            return;
        }
        Settings.DnsProviderId = "custom";
        Settings.DnsProtocol = protocol;
        Settings.CustomDnsAddress = address;
        Settings.DohUrl = doh;
        Settings.OdoHRelayUrl = relay;
        if (FallbackAddress.Trim().Length > 0) Settings.FallbackDnsAddress = FallbackAddress.Trim();
        _lastProviderId = "custom";
        State.Save();
        RaiseActive();
        _ = RestartIfRunningAsync();
        Host.ShowSnackbar("Custom DNS settings saved.");
    }

    [RelayCommand]
    private void OpenPreferredIp()
    {
        var options = new List<ChoiceOption>
        {
            new("auto", "Automatic · resolve IPv4 and IPv6", Settings.PreferredIpType == "auto"),
            new("ipv4", "IPv4 only · A records", Settings.PreferredIpType == "ipv4"),
            new("ipv6", "IPv6 only · AAAA records", Settings.PreferredIpType == "ipv6"),
        };
        Host.ShowOverlay(new ChoiceSheetViewModel("Preferred IP type",
            "Choose which DNS record types the engine resolves. IPv4 or IPv6 only suppresses the other type with an empty answer.",
            options, choice =>
            {
                Settings.PreferredIpType = choice;
                State.Save();
                RaiseActive();
                _ = RestartIfRunningAsync();
            }));
    }

    [RelayCommand]
    private void OpenFallback()
    {
        Host.ShowOverlay(new TextPromptSheetViewModel("Fallback DNS",
            "Fallback resolver IP address used when the primary resolver fails. Leave empty to disable fallback.",
            Settings.FallbackDnsAddress,
            value =>
            {
                if (value.Length > 0 && !System.Net.IPAddress.TryParse(value, out _))
                {
                    Host.ShowSnackbar("Fallback DNS must be an IP address.");
                    return;
                }
                Settings.FallbackDnsAddress = value;
                FallbackAddress = value;
                State.Save();
                RaiseActive();
                _ = RestartIfRunningAsync();
                Host.ShowSnackbar("Fallback DNS saved.");
            }));
    }

    private async Task RestartIfRunningAsync()
    {
        if (State.App.Engine.State != EngineState.Running) return;
        try
        {
            var ok = await State.App.RefreshEngineIfRunningAsync();
            if (!ok && State.App.Engine.State == EngineState.Faulted)
                Host.ShowSnackbar("Local filtering could not restart: " + (State.App.Engine.LastError ?? "unknown error"));
        }
        catch (Exception ex)
        {
            Host.ShowSnackbar("Local filtering could not restart: " + ex.Message);
        }
    }

    [RelayCommand]
    private void OpenResponseType() =>
        Host.ShowOverlay(new DnsResponseSheetViewModel(Host, State), () => OnPropertyChanged(nameof(ResponseLabel)));

    private static void RunOnUi(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    private static string LeakStageText(string stage) => stage switch
    {
        "init" => "Starting DNS leak test session…",
        "probing" => "Sending probe queries and watching for resolvers…",
        "analyzing" => "Analyzing detected DNS resolvers…",
        _ => "Checking DNS leak through the edge-dns probe service…",
    };

    [RelayCommand]
    private async Task CheckLeakAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        var initial = LeakStageText("init");
        PingNote = initial;
        Progress.Start("Checking DNS leak", initial);
        State.App.Activities.Begin("dns-leak", "DNS server leak test", initial);
        try
        {
            var result = await DnsLeakService.RunAsync(Settings, stage => RunOnUi(() =>
            {
                var detail = LeakStageText(stage);
                PingNote = detail;
                Progress.Update(detail, indeterminate: true);
                State.App.Activities.ReportIndeterminate("dns-leak", detail);
            }));
            if (result.Response is null)
            {
                var error = result.Error ?? "The DNS leak test could not complete.";
                Progress.Fail(error, "DNS leak test failed");
                State.App.Activities.Fail("dns-leak", error);
                Host.ShowOverlay(new InfoSheetViewModel("Check DNS leak", error));
                return;
            }
            var r = result.Response;
            var lines = new List<string>
            {
                "Verdict: " + r.Verdict,
                (r.IsLeak ? "Leak detected: yes" : "Leak detected: no"),
                (r.HasEcsLeak ? "EDNS Client Subnet leak: yes" : "EDNS Client Subnet leak: no"),
                $"Detected resolvers: {r.DetectedResolverCount}",
            };
            if (!string.IsNullOrWhiteSpace(r.Message)) lines.Add(r.Message);
            if (r.Client is not null && !string.IsNullOrWhiteSpace(r.Client.Ip))
                lines.Add($"Your IP: {r.Client.Ip} {r.Client.Country} {r.Client.AsOrg}".Trim());
            foreach (var resolver in r.Resolvers.Take(12))
            {
                var detail = string.Join(" ", new[] { resolver.Org, resolver.Country, resolver.City }.Where(s => !string.IsNullOrWhiteSpace(s)));
                lines.Add($"· {resolver.Ip}" + (detail.Length > 0 ? " — " + detail : "") +
                    (string.IsNullOrWhiteSpace(resolver.ClientSubnet) ? "" : $" (ECS {resolver.ClientSubnet})"));
            }
            if (r.Resolvers.Count == 0) lines.Add("The probe service did not observe any resolver. Check your connection or resolver protocol.");
            Progress.Stop();
            State.App.Activities.Complete("dns-leak", "DNS leak test complete.");
            Host.ShowOverlay(new InfoSheetViewModel("DNS leak test result", string.Join(Environment.NewLine, lines)));
        }
        catch (Exception ex)
        {
            Progress.Fail(ex.Message, "DNS leak test failed");
            State.App.Activities.Fail("dns-leak", ex.Message);
            Host.ShowOverlay(new InfoSheetViewModel("Check DNS leak", "DNS leak test failed: " + ex.Message));
        }
        finally
        {
            IsPinging = false;
            PingNote = "";
        }
    }

    private int PingableProviderCount() => Providers.Count(p => p.Id != "system" && p.Id != "custom" && p.Address.Length > 0);

    private async Task<IReadOnlyList<DnsPingResult>> PingProvidersAsync(string title, string activityId)
    {
        var total = PingableProviderCount();
        PingNote = "Testing DNS servers…";
        Progress.Start(title, $"Testing 0/{total} DNS servers…", indeterminate: false);
        State.App.Activities.Begin(activityId, title, $"Testing 0/{total} DNS servers…", indeterminate: false);
        var pingProgress = new Progress<int>(done => RunOnUi(() =>
        {
            var detail = $"Testing DNS servers… {done}/{total}";
            PingNote = detail;
            var percent = total == 0 ? 0 : done * 100.0 / total;
            Progress.Report(percent, detail);
            State.App.Activities.Report(activityId, percent, detail);
        }));
        try
        {
            var results = await DnsPinger.PingAllAsync(Providers, progress: pingProgress);
            Progress.Stop();
            State.App.Activities.Complete(activityId, "DNS server test complete.");
            return results;
        }
        catch (Exception ex)
        {
            Progress.Fail(ex.Message, "DNS server test failed");
            State.App.Activities.Fail(activityId, ex.Message);
            throw;
        }
    }

    [RelayCommand]
    private async Task PingAllAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        try
        {
            var results = await PingProvidersAsync("Testing DNS servers", "dns-ping");
            var lines = results.Select(r => r.Line).ToList();
            lines.Add("");
            lines.Add("Test query: example.com. Plain providers use UDP port 53, DoH providers use HTTPS, DoT and DoQ test TLS port 853, and DoH3/ODoH use their HTTPS endpoint when available. No reply means a timeout or blocked network. System Default and Custom DNS are not tested.");
            Host.ShowOverlay(new InfoSheetViewModel("Ping all DNS servers", string.Join(Environment.NewLine, lines)));
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or IOException or InvalidOperationException)
        {
            Host.ShowSnackbar("Ping all DNS failed: " + ex.Message);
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
        try
        {
            var results = await PingProvidersAsync("Finding fastest DNS", "dns-ping");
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
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or IOException or InvalidOperationException)
        {
            Host.ShowSnackbar("Fastest DNS failed: " + ex.Message);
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
