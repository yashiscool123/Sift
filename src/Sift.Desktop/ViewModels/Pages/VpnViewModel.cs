using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Sift.Core.Engine;
using Sift.Core.Vpn;
using Sift.Desktop.Infrastructure;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Lists free public VPN Gate servers, scans them, and controls the selected VPN tunnel.</summary>
public sealed partial class VpnViewModel : PageViewModel
{
    private readonly VpnServerStore _store;
    private readonly VpnConnectionService _vpn;
    private readonly PublicVpnConfigService _publicConfigs = new();
    private List<VpnServer> _all = [];
    private bool _startedLocalForVpn;
    private bool _startedHttpsForVpn;
    private string _lastFilteringError = "";

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedFilter;

    [ObservableProperty]
    private string _selectedProtocolChoice = "Auto";

    [ObservableProperty]
    private string _catalogNote = "Loading VPN server lists…";

    [ObservableProperty]
    private string _catalogError = "";

    [ObservableProperty]
    private string _autoUpdateNote = "";

    [ObservableProperty]
    private string _scanNote = "";

    [ObservableProperty]
    private string _statusHeadline = "Not connected";

    [ObservableProperty]
    private string _statusServer = "";

    [ObservableProperty]
    private string _internetStatus = "Internet check runs after connect.";

    [ObservableProperty]
    private string _statusDetail = "";

    public PageProgress ConnectionProgress { get; } = new();

    [ObservableProperty]
    private string _filteringStatus = "";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private bool _canDisconnect;

    [ObservableProperty]
    private bool _canCheckInternet;

    public VpnViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedFilter = "All";
        _store = state.App.VpnStore;
        _vpn = state.App.Vpn;
        WeakEventManager<VpnConnectionService, EventArgs>.AddHandler(_vpn, nameof(VpnConnectionService.StatusChanged), OnVpnStatusChanged);
        WeakEventManager<AppState, EventArgs>.AddHandler(state.App, nameof(AppState.VpnServersChanged), OnVpnServersChanged);
        ApplyStatus(_vpn.Status);
        UpdateFilteringStatus();
        _ = InitializeAsync();
    }

    public ObservableCollection<VpnServerRow> Servers { get; } = [];
    public IReadOnlyList<string> Filters { get; } = ["All", "SSTP", "L2TP", "OpenVPN", "WireGuard", "SSL-VPN", "Online"];
    public IReadOnlyList<string> ProtocolChoices { get; } = ["Auto", "MS-SSTP", "L2TP/IPsec", "OpenVPN", "WireGuard", "SoftEther SSL-VPN"];
    public bool IsEmpty => Servers.Count == 0 && !IsBusy;
    public bool HasCatalogError => CatalogError.Length > 0;
    public bool HasAutoUpdateNote => AutoUpdateNote.Length > 0;
    public bool IsProxyConnectionActive => SystemProxyNotice.IsActive(_vpn.Status);
    public string SystemProxyTitle => SystemProxyNotice.Title;
    public string SystemProxySummary => SystemProxyNotice.Summary(_vpn.Status);
    public string SystemProxyTunneledApps => SystemProxyNotice.TunneledApps;
    public string SystemProxyNotTunneledApps => SystemProxyNotice.NotTunneledApps;
    public string Disclaimer => "DISCLAIMER: When you connect to a VPN server, all data you send and receive — browsing activity, IP address, DNS queries and other traffic that is not blocked — is shared with that VPN server and its operator. Free public VPN servers are often run by unknown third parties and can read or log your traffic. Use them only for non-sensitive traffic, and never for banking, passwords or private accounts.";
    public string HowItWorks => "Sift downloads the live list of free public VPN Gate servers (University of Tsukuba) and, at every app start, scrapes publicvpnlist.com (OpenVPN list plus all-servers VPN and proxy protocols), proxyfreeonly.com/free-vpn-list, public proxy subscription feeds, and X4BNet/lists_vpn VPN IP ranges. It saves servers in a local VPN server database and scans each server for reachability and latency. Import public configs downloads public OpenVPN (.ovpn) files from the third-party GitHub lists 9xN/auto-ovpn and onfarooq0008-eng/FetchOvpn, checks that each server is reachable, and adds only reachable ones to the same database. Refresh and Scan all offer to purge non-working servers from the database after your confirmation. Import profile adds local WireGuard (.conf) or OpenVPN (.ovpn) files; these stay on this PC and are not removed by refresh or purge. Use a self-contained profile with inline keys or certificates. Connect picks the first protocol the server offers that this PC can use: MS-SSTP or L2TP/IPsec through the built-in Windows VPN client (username vpn, password vpn; L2TP also uses pre-shared key vpn), OpenVPN through openvpn.exe, WireGuard through wireguard.exe, and SoftEther SSL-VPN through vpncmd.exe. When a server needs OpenVPN or WireGuard and that client is missing, Resolve & connect installs the official client after Windows approval, then connects. If the client is already installed and the server fails, Sift shows the real error from the client. Resolve & connect all tries the shown servers in order, installs a missing OpenVPN or WireGuard client when needed, and stops at the first working server. When connected, all Windows internet traffic goes through the full-tunnel VPN and is shared with the VPN server. Sift checks internet access through the tunnel and compares the public IP before and after connect. Sift filtering always stays on together with the VPN: when you connect, Sift starts its local DNS tunnel so Windows DNS points to 127.0.0.1 through the filter engine on all active adapters, including the VPN adapter. Configured HTTPS filtering also stays on when its certificate is trusted. If Sift filtering cannot start, the VPN connection is closed so traffic does not run unfiltered. VLESS, VMess, Trojan, Shadowsocks and Hysteria2 servers in the PublicVPNList all-servers list download their config on connect, run through Sift's local proxy helper, and use the Windows system proxy; HTTPS filtering must be off, and apps that ignore Windows proxy settings are not tunneled.";
    public string ProxyVpnModeNote => "Sift filtering stays on automatically while a VPN server is connected. Connect starts the local DNS tunnel so Windows DNS goes through the filter engine on 127.0.0.1. Configured HTTPS filtering also stays on. If filtering cannot start, the VPN connection is closed.";

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedProtocolChoiceChanged(string value) => ApplyFilter();

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanConnectAll));
    }

    partial void OnIsConnectedChanged(bool value) => OnPropertyChanged(nameof(CanConnectAll));

    partial void OnCatalogErrorChanged(string value) => OnPropertyChanged(nameof(HasCatalogError));

    partial void OnAutoUpdateNoteChanged(string value) => OnPropertyChanged(nameof(HasAutoUpdateNote));

    private async Task InitializeAsync()
    {
        var loaded = await LoadStoreAsync();
        RunOnUi(() =>
        {
            _all = loaded;
            ApplyFilter();
            ApplyAutoUpdateMessage();
        });
        if (loaded.Count > 0)
        {
            RunOnUi(UpdateCatalogNote);
            return;
        }
        RunOnUi(() => CatalogNote = "Downloading VPN Gate, PublicVPNList, ProxyFreeOnly, public proxy feeds and X4BNet lists…");
        await RefreshCatalogAsync();
    }

    private async Task<List<VpnServer>> LoadStoreAsync()
    {
        try { return await Task.Run(() => _store.Load()); }
        catch (Exception) { return []; }
    }

    private void OnVpnServersChanged(object? sender, EventArgs e) => _ = ReloadAfterAutoUpdateAsync();

    private async Task ReloadAfterAutoUpdateAsync()
    {
        var latest = await LoadStoreAsync();
        RunOnUi(() =>
        {
            _all = latest;
            ApplyFilter();
            UpdateCatalogNote();
            ApplyAutoUpdateMessage();
        });
    }

    private void ApplyAutoUpdateMessage()
    {
        CatalogError = State.App.LastVpnAutoUpdateError;
        AutoUpdateNote = State.App.LastVpnAutoUpdateNote;
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    [RelayCommand]
    private async Task ConnectAsync(VpnServerRow? row)
    {
        if (row is null || IsBusy) return;
        if (!row.CanConnect)
        {
            var reason = row.ConnectProtocolLine + " · " + VpnClientTools.UnavailableReason(row.Server, PreferredProtocol);
            ConnectionProgress.Fail(reason, "Cannot connect");
            Host.ShowSnackbar(reason);
            return;
        }
        IsBusy = true;
        ConnectionProgress.Start("Connecting", "Preparing the VPN connection…");
        State.App.Activities.Begin("vpn-connect", "VPN connection", "Preparing the VPN connection…");
        try
        {
            var server = row.Server;
            var isProxy = row.IsProxyServer;
            if (isProxy && State.App.HttpsFiltering.GetStatus().Enabled)
            {
                var reason = "Turn off HTTPS filtering before connecting to a proxy server.";
                ConnectionProgress.Fail(reason, "Cannot connect");
                State.App.Activities.Fail("vpn-connect", reason);
                Host.ShowSnackbar(reason);
                return;
            }
            var protocol = row.SelectedProtocol;
            if (!isProxy && protocol is null)
            {
                var missing = VpnClientTools.MissingClient(server, PreferredProtocol);
                if (missing is null || !VpnClientTools.CanAutoInstall(missing.Value))
                {
                    var reason = VpnClientTools.UnavailableReason(server, PreferredProtocol);
                    ConnectionProgress.Fail(reason, "Cannot connect");
                    State.App.Activities.Fail("vpn-connect", reason);
                    Host.ShowSnackbar(reason);
                    return;
                }
                var prerequisiteName = VpnProtocolPlanner.DisplayName(missing.Value);
                var preparing = $"Preparing the {prerequisiteName} installer…";
                ConnectionProgress.Update(preparing, indeterminate: true);
                State.App.Activities.ReportIndeterminate("vpn-connect", preparing);
                var setupActive = true;
                var progress = new Progress<VpnInstallProgress>(update => RunOnUi(() =>
                {
                    if (!setupActive) return;
                    if (update.Percent is { } percent)
                    {
                        ConnectionProgress.Report(percent, update.Message);
                        State.App.Activities.Report("vpn-connect", percent, update.Message);
                    }
                    else
                    {
                        ConnectionProgress.Update(update.Message, indeterminate: true);
                        State.App.Activities.ReportIndeterminate("vpn-connect", update.Message);
                    }
                    if (!update.Message.Contains('%')) Host.ShowSnackbar(update.Message);
                }));
                VpnPrerequisiteInstallResult install;
                try
                {
                    install = await VpnPrerequisiteInstaller.EnsureInstalledAsync(missing.Value, progress);
                }
                finally
                {
                    setupActive = false;
                }
                if (!install.Success)
                {
                    ConnectionProgress.Fail(install.Message, "Setup failed");
                    State.App.Activities.Fail("vpn-connect", "Setup failed: " + install.Message);
                    Host.ShowSnackbar(install.Message);
                    return;
                }
                ApplyFilter();
                protocol = VpnClientTools.SelectProtocol(server, PreferredProtocol);
                if (protocol is null)
                {
                    var reason = VpnClientTools.UnavailableReason(server, PreferredProtocol);
                    ConnectionProgress.Fail(reason, "Cannot connect");
                    State.App.Activities.Fail("vpn-connect", reason);
                    Host.ShowSnackbar(reason);
                    return;
                }
                var connecting = $"{prerequisiteName} installed. Connecting to {server.ProfileName}…";
                ConnectionProgress.Update(connecting, indeterminate: true);
                State.App.Activities.ReportIndeterminate("vpn-connect", connecting);
                Host.ShowSnackbar(connecting);
            }
            _lastFilteringError = "";
            var status = await _vpn.ConnectAsync(server, protocol, isProxy ? StartFilteringForProxyAsync : StartCombinedFilteringAsync);
            if (!string.IsNullOrWhiteSpace(server.OpenVpnConfig) || !string.IsNullOrWhiteSpace(server.ProxyConfig)) SaveCatalog();
            ApplyStatus(status);
            UpdateFilteringStatus();
            if (status.State == VpnConnectionState.Connected)
            {
                var verified = await VerifyInternetWithFilteringAsync();
                ApplyStatus(verified);
                if (verified.State != VpnConnectionState.Connected || !verified.InternetOk)
                {
                    var reason = "VPN closed because internet is unreachable through Sift filtering: " + verified.Message;
                    await _vpn.DisconnectAsync();
                    ApplyStatus(_vpn.Status);
                    await StopCombinedFilteringAsync();
                    UpdateFilteringStatus();
                    ConnectionProgress.Fail(reason, "Internet check failed");
                    State.App.Activities.Fail("vpn-connect", reason);
                    Host.ShowSnackbar(reason);
                    return;
                }
                ConnectionProgress.Stop();
                State.App.Activities.Complete("vpn-connect", "VPN connected. Sift filtering is active.");
                Host.ShowSnackbar((verified is { InternetOk: true, TunnelVerified: true }
                    ? $"VPN connected. Internet OK, exit IP {verified.ExitIp}."
                    : "VPN connected. " + verified.Message) + " " + FilteringStatus);
            }
            else
            {
                var failureMessage = _lastFilteringError.Length > 0
                    ? "VPN closed because Sift filtering could not start: " + _lastFilteringError
                    : status.Message;
                ConnectionProgress.Fail(failureMessage, _lastFilteringError.Length > 0 ? "Protection failed" : "Connection failed");
                State.App.Activities.Fail("vpn-connect", failureMessage);
                await StopCombinedFilteringAsync();
                Host.ShowSnackbar(failureMessage);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ConnectionProgress.Start("Disconnecting", "Closing the VPN tunnel and removing the temporary profile…");
        State.App.Activities.Begin("vpn-connect", "VPN disconnect", "Closing the VPN tunnel…");
        try
        {
            await _vpn.DisconnectAsync();
            await StopCombinedFilteringAsync();
            ApplyStatus(_vpn.Status);
            UpdateFilteringStatus();
            ConnectionProgress.Stop();
            State.App.Activities.Complete("vpn-connect", "VPN disconnected.");
            Host.ShowSnackbar("VPN disconnected. Temporary profile removed.");
        }
        catch (Exception ex)
        {
            ConnectionProgress.Fail(ex.Message, "Disconnect failed");
            State.App.Activities.Fail("vpn-connect", ex.Message);
            Host.ShowSnackbar("VPN disconnect failed: " + ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CheckInternetAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ConnectionProgress.Start("Checking VPN internet", "Testing internet access through the tunnel…");
        State.App.Activities.Begin("vpn-connect", "VPN internet check", "Testing internet access through the tunnel…");
        try
        {
            var status = await _vpn.RefreshInternetAsync();
            ApplyStatus(status);
            if (status is { InternetOk: true, TunnelVerified: true })
            {
                ConnectionProgress.Stop();
                State.App.Activities.Complete("vpn-connect", $"Internet OK through VPN. Exit IP {status.ExitIp}.");
            }
            else
            {
                ConnectionProgress.Fail(status.Message, "Internet check failed");
                State.App.Activities.Fail("vpn-connect", status.Message);
            }
            Host.ShowSnackbar(status is { InternetOk: true, TunnelVerified: true }
                ? $"Internet OK through VPN. Exit IP {status.ExitIp}."
                : status.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private VpnProtocol? PreferredProtocol => SelectedProtocolChoice switch
    {
        "MS-SSTP" => VpnProtocol.Sstp,
        "L2TP/IPsec" => VpnProtocol.L2tp,
        "OpenVPN" => VpnProtocol.OpenVpn,
        "WireGuard" => VpnProtocol.WireGuard,
        "SoftEther SSL-VPN" => VpnProtocol.SoftEther,
        _ => null,
    };

    private void ApplyFilter()
    {
        var text = SearchText.Trim();
        IEnumerable<VpnServer> query = _all;
        if (SelectedFilter == "L2TP") query = query.Where(s => s.SupportsL2tp);
        else if (SelectedFilter == "SSTP") query = query.Where(s => s.SupportsSstp && VpnProtocolPlanner.SstpHost(s).Length > 0);
        else if (SelectedFilter == "OpenVPN") query = query.Where(s => s.SupportsOpenVpn || s.HasOpenVpnConfig);
        else if (SelectedFilter == "WireGuard") query = query.Where(s => s.SupportsWireGuard);
        else if (SelectedFilter == "SSL-VPN") query = query.Where(s => s.SupportsSoftEther);
        else if (SelectedFilter == "Online") query = query.Where(s => s.IsOnline == true);
        if (text.Length > 0)
        {
            query = query.Where(s =>
                s.CountryLong.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.CountryShort.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.IP.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.HostName.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.Operator.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.ProfileName.Contains(text, StringComparison.OrdinalIgnoreCase));
        }
        Servers.Clear();
        var preferred = PreferredProtocol;
        foreach (var server in query.OrderByDescending(s => s.Score))
            Servers.Add(new VpnServerRow(server, preferred));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanConnectAll));
    }

    private void OnVpnStatusChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) HandleVpnStatusChanged();
        else dispatcher.BeginInvoke(HandleVpnStatusChanged);
    }

    private void HandleVpnStatusChanged()
    {
        ApplyStatus(_vpn.Status);
        if (_vpn.Status.State != VpnConnectionState.Connected &&
            (_startedLocalForVpn || _startedHttpsForVpn))
            _ = StopCombinedFilteringAsync();
        UpdateFilteringStatus();
    }

    private void ApplyStatus(VpnConnectionStatus status)
    {
        var isProxy = status.Server is not null && VpnProtocolPlanner.IsProxyOnlyCatalogEntry(status.Server);
        StatusHeadline = status.State switch
        {
            VpnConnectionState.Connecting => "Connecting…",
            VpnConnectionState.Connected => isProxy ? "Connected through proxy" : "Connected",
            VpnConnectionState.Disconnecting => "Disconnecting…",
            VpnConnectionState.Faulted => "Connection failed",
            _ => "Not connected",
        };
        IsConnected = status.State == VpnConnectionState.Connected;
        CanDisconnect = status.State == VpnConnectionState.Connected;
        CanCheckInternet = status.State == VpnConnectionState.Connected;
        OnPropertyChanged(nameof(IsProxyConnectionActive));
        OnPropertyChanged(nameof(SystemProxySummary));
        var label = isProxy ? "Proxy" : "VPN";
        StatusServer = status.Server is null
            ? ""
            : status.Protocol is { } protocol
                ? $"Server: {(status.Server.IsImportedProfile ? status.Server.ProfileName : status.Server.CountryLong)} · {status.Server.IP} · {VpnProtocolPlanner.DisplayName(protocol)}"
                : isProxy
                    ? $"Server: {(status.Server.CountryLong.Length > 0 ? status.Server.CountryLong : status.Server.HostName)} · {status.Server.CatalogProtocol} proxy (system proxy)"
                    : $"Server: {(status.Server.IsImportedProfile ? status.Server.ProfileName : status.Server.CountryLong)} · {status.Server.IP}";
        InternetStatus = (status.State, status.InternetOk, status.TunnelVerified) switch
        {
            (VpnConnectionState.Disconnected, _, _) => "Internet check runs after connect.",
            (VpnConnectionState.Connecting, _, _) => "Connecting the VPN and checking the direct IP…",
            (VpnConnectionState.Connected, true, true) => isProxy
                ? $"Internet OK · traffic exits through the {label.ToLowerInvariant()} ({status.ExitIp})"
                : $"Internet OK · traffic exits through the VPN ({status.ExitIp})",
            (VpnConnectionState.Connected, true, false) => isProxy
                ? "Internet OK · exit IP did not change, proxy not verified"
                : "Internet OK · exit IP did not change, tunnel not verified",
            (VpnConnectionState.Connected, false, _) => $"Internet is not reachable through the {label.ToLowerInvariant()}",
            (VpnConnectionState.Faulted, _, _) => "Internet check did not run",
            _ => status.Message,
        };

        var lines = new List<string>();
        if (status.State == VpnConnectionState.Connected)
            lines.Add(isProxy
                ? (status.TunnelVerified ? "Proxy: verified exit IP (Windows system proxy)" : "Proxy: not verified")
                : (status.TunnelVerified ? "Tunnel: verified full tunnel" : "Tunnel: not verified"));
        if (status.DirectIp.Length > 0) lines.Add($"Direct IP: {status.DirectIp}");
        if (status.ExitIp.Length > 0) lines.Add($"Tunnel exit IP: {status.ExitIp}");
        if (status.Message.Length > 0) lines.Add(status.Message);
        StatusDetail = string.Join(Environment.NewLine, lines);
        UpdateFilteringStatus();
    }
}
