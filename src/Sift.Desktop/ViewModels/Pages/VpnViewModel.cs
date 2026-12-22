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

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedFilter;

    [ObservableProperty]
    private string _selectedProtocolChoice = "Auto";

    [ObservableProperty]
    private string _catalogNote = "Loading VPN Gate servers…";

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
    private bool _isProxyVpnMode;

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
        _isProxyVpnMode = state.App.Settings.ProxyVpnMode;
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
    public string Disclaimer => "DISCLAIMER: When you connect to a VPN server, all data you send and receive — browsing activity, IP address, DNS queries and other traffic that is not blocked — is shared with that VPN server and its operator. Free public VPN servers are often run by unknown third parties and can read or log your traffic. Use them only for non-sensitive traffic, and never for banking, passwords or private accounts.";
    public string HowItWorks => "Sift downloads the live list of free public VPN Gate servers (University of Tsukuba), saves them in a local VPN server database, and scans each server for reachability and latency. Import public configs downloads public OpenVPN (.ovpn) files from the third-party GitHub list 9xN/auto-ovpn, checks that each server is reachable, and adds only reachable ones to the same database. Refresh and Scan all offer to purge non-working servers from the database after your confirmation. Import profile adds local WireGuard (.conf) or OpenVPN (.ovpn) files; these stay on this PC and are not removed by refresh or purge. Use a self-contained profile with inline keys or certificates. Connect picks the first protocol the server offers that this PC can use: MS-SSTP or L2TP/IPsec through the built-in Windows VPN client (username vpn, password vpn; L2TP also uses pre-shared key vpn), OpenVPN through openvpn.exe, WireGuard through wireguard.exe, and SoftEther SSL-VPN through vpncmd.exe. When a server needs OpenVPN or WireGuard and that client is missing, Resolve & connect installs the official client after Windows approval, then connects. If the client is already installed and the server fails, Sift shows the real error from the client. Resolve & connect all tries the shown servers in order, installs a missing OpenVPN or WireGuard client when needed, and stops at the first working server. When connected, all Windows internet traffic goes through the full-tunnel VPN and is shared with the VPN server. Sift checks internet access through the tunnel and compares the public IP before and after connect. Proxy + VPN mode keeps Sift filtering on together with the VPN: when you connect, Sift starts its local filtering engine, and HTTPS filtering when it is configured and its certificate is trusted, so tunnel traffic is filtered on this PC like the Android Proxy + VPN routing mode.";
    public string ProxyVpnModeNote => "Keep Sift filtering active while the VPN tunnel is connected. Connect starts the local filtering engine and keeps configured HTTPS filtering running with the VPN.";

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

    partial void OnIsProxyVpnModeChanged(bool value)
    {
        if (State.App.Settings.ProxyVpnMode == value) return;
        State.App.Settings.ProxyVpnMode = value;
        State.Save();
        UpdateFilteringStatus();
        Host.ShowSnackbar(value
            ? "Proxy + VPN mode on. Connect to a VPN server to start Sift filtering with the tunnel."
            : "Proxy + VPN mode off. Sift filtering is no longer started with the VPN.");
    }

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
        RunOnUi(() => CatalogNote = "Downloading the free VPN Gate server list…");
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
            var protocol = row.SelectedProtocol;
            if (protocol is null)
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
            var status = await _vpn.ConnectAsync(server, protocol);
            ApplyStatus(status);
            if (status.State == VpnConnectionState.Connected)
            {
                ConnectionProgress.Stop();
                State.App.Activities.Complete("vpn-connect", "VPN connected.");
                if (IsProxyVpnMode) await StartCombinedFilteringAsync();
                UpdateFilteringStatus();
                Host.ShowSnackbar(status is { InternetOk: true, TunnelVerified: true }
                    ? $"VPN connected. Internet OK, exit IP {status.ExitIp}." + (IsProxyVpnMode ? " " + FilteringStatus : "")
                    : "VPN connected. " + status.Message + (IsProxyVpnMode ? " " + FilteringStatus : ""));
            }
            else
            {
                ConnectionProgress.Fail(status.Message, "Connection failed");
                State.App.Activities.Fail("vpn-connect", status.Message);
                await StopCombinedFilteringAsync();
                Host.ShowSnackbar(status.Message);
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

    private async Task StartCombinedFilteringAsync()
    {
        if (!IsProxyVpnMode) return;
        if (State.App.Engine.State != EngineState.Running)
            _startedLocalForVpn = await State.App.StartLocalEngineAsync();
        var https = State.App.HttpsFiltering;
        var config = https.LoadConfig();
        var status = https.GetStatus();
        if (!status.Enabled && config.Enabled && status.CertInstalled)
            _startedHttpsForVpn = (await https.EnableAsync(config.Port)).Success;
        UpdateFilteringStatus();
    }

    private async Task StopCombinedFilteringAsync()
    {
        if (_startedLocalForVpn)
        {
            await State.App.StopLocalEngineAsync();
            _startedLocalForVpn = false;
        }
        if (_startedHttpsForVpn)
        {
            State.App.HttpsFiltering.Disable();
            _startedHttpsForVpn = false;
        }
        UpdateFilteringStatus();
    }

    private void UpdateFilteringStatus()
    {
        if (!IsProxyVpnMode)
        {
            FilteringStatus = "";
            return;
        }
        if (_vpn.Status.State != VpnConnectionState.Connected)
        {
            FilteringStatus = "Proxy + VPN mode is on. Connect to a VPN server to start Sift filtering with the tunnel.";
            return;
        }
        var parts = new List<string>();
        if (State.App.Engine.State == EngineState.Running)
            parts.Add($"local DNS filtering on 127.0.0.1:{State.App.Engine.Port}");
        var httpsStatus = State.App.HttpsFiltering.GetStatus();
        if (httpsStatus.Enabled)
            parts.Add($"HTTPS filtering proxy on 127.0.0.1:{httpsStatus.Port}");
        FilteringStatus = parts.Count > 0
            ? "Proxy + VPN active: " + string.Join(" + ", parts) + ". Tunnel traffic is filtered by Sift."
            : "Proxy + VPN: VPN is connected, but Sift filtering is not running. Enable System Protection or HTTPS filtering.";
    }

    private void ApplyStatus(VpnConnectionStatus status)
    {
        StatusHeadline = status.State switch
        {
            VpnConnectionState.Connecting => "Connecting…",
            VpnConnectionState.Connected => "Connected",
            VpnConnectionState.Disconnecting => "Disconnecting…",
            VpnConnectionState.Faulted => "Connection failed",
            _ => "Not connected",
        };
        IsConnected = status.State == VpnConnectionState.Connected;
        CanDisconnect = status.State == VpnConnectionState.Connected;
        CanCheckInternet = status.State == VpnConnectionState.Connected;
        StatusServer = status.Server is null
            ? ""
            : status.Protocol is { } protocol
                ? $"Server: {(status.Server.IsImportedProfile ? status.Server.ProfileName : status.Server.CountryLong)} · {status.Server.IP} · {VpnProtocolPlanner.DisplayName(protocol)}"
                : $"Server: {(status.Server.IsImportedProfile ? status.Server.ProfileName : status.Server.CountryLong)} · {status.Server.IP}";
        InternetStatus = (status.State, status.InternetOk, status.TunnelVerified) switch
        {
            (VpnConnectionState.Disconnected, _, _) => "Internet check runs after connect.",
            (VpnConnectionState.Connecting, _, _) => "Connecting the VPN and checking the direct IP…",
            (VpnConnectionState.Connected, true, true) => $"Internet OK · traffic exits through the VPN ({status.ExitIp})",
            (VpnConnectionState.Connected, true, false) => "Internet OK · exit IP did not change, tunnel not verified",
            (VpnConnectionState.Connected, false, _) => "Internet is not reachable through the VPN",
            (VpnConnectionState.Faulted, _, _) => "Internet check did not run",
            _ => status.Message,
        };

        var lines = new List<string>();
        if (status.State == VpnConnectionState.Connected)
            lines.Add(status.TunnelVerified ? "Tunnel: verified full tunnel" : "Tunnel: not verified");
        if (status.DirectIp.Length > 0) lines.Add($"Direct IP: {status.DirectIp}");
        if (status.ExitIp.Length > 0) lines.Add($"Tunnel exit IP: {status.ExitIp}");
        if (status.Message.Length > 0) lines.Add(status.Message);
        StatusDetail = string.Join(Environment.NewLine, lines);
        UpdateFilteringStatus();
    }
}
