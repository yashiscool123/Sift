using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sift.Core.Dns;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Core.SystemIntegration;
using Sift.Desktop.ViewModels.Overlays;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class DnsServerViewModel : PageViewModel
{
    private readonly List<DnsProviderRow> _defaultOrder;
    private string _lastProviderId;
    private DnsProviderRow? _selectedRow;

    [ObservableProperty]
    private DnsProvider _selectedProvider;

    [ObservableProperty]
    private string _pingNote = "";

    [ObservableProperty]
    private bool _isPinging;

    [ObservableProperty]
    private bool _sortByPing;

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
        var resolvedSystem = SystemDnsResolver.Resolve().Primary;
        ProviderRows = new ObservableCollection<DnsProviderRow>(
            DnsProviderCatalog.All.Select(p => new DnsProviderRow(p, p.Id == "system" ? resolvedSystem : null)));
        _defaultOrder = ProviderRows.ToList();
        _selectedProvider = DnsProviderCatalog.Get(Settings.DnsProviderId);
        _selectedRow = ProviderRows.FirstOrDefault(r => r.Provider.Id == _selectedProvider.Id);
        System.Windows.WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            State.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
    }

    public ObservableCollection<DnsProviderRow> ProviderRows { get; }

    public DnsProviderRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (ReferenceEquals(_selectedRow, value)) return;
            _selectedRow = value;
            OnPropertyChanged();
            if (value is not null && !ReferenceEquals(SelectedProvider, value.Provider))
                SelectedProvider = value.Provider;
        }
    }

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
            if (SelectedProvider.Id == "system")
            {
                var resolved = SystemDnsResolver.Resolve();
                return resolved.AdapterName.Length > 0
                    ? $"{resolved.Primary} ({resolved.AdapterName})"
                    : resolved.Primary;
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
    public string ProviderCountLabel => $"{ProviderRows.Count} providers";
    public string SortButtonLabel => SortByPing ? "Sorted by ping time · click to clear" : "Sort by ping time";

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
        Action update = () =>
        {
            OnPropertyChanged(nameof(EngineNote));
            RefreshSystemDnsDisplay();
        };
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) update();
        else dispatcher.BeginInvoke(update);
    }

    private void RefreshSystemDnsDisplay()
    {
        var primary = SystemDnsResolver.Resolve().Primary;
        foreach (var row in ProviderRows) row.UpdateSystemAddress(primary);
        OnPropertyChanged(nameof(ActiveAddress));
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
        SyncSelectedRow();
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
}
