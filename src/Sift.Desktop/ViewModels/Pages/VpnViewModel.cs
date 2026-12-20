using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Sift.Core.Vpn;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Lists free public VPN Gate servers, scans them, and controls the selected VPN tunnel.</summary>
public sealed partial class VpnViewModel : PageViewModel
{
    private readonly VpnServerStore _store;
    private readonly VpnCatalogService _catalog;
    private readonly VpnConnectionService _vpn;
    private readonly PublicVpnConfigService _publicConfigs = new();
    private List<VpnServer> _all = [];

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedFilter;

    [ObservableProperty]
    private string _selectedProtocolChoice = "Auto";

    [ObservableProperty]
    private string _catalogNote = "Loading VPN Gate servers…";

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
        _catalog = state.App.VpnCatalog;
        _vpn = state.App.Vpn;
        WeakEventManager<VpnConnectionService, EventArgs>.AddHandler(_vpn, nameof(VpnConnectionService.StatusChanged), OnVpnStatusChanged);
        ApplyStatus(_vpn.Status);
        _ = InitializeAsync();
    }

    public ObservableCollection<VpnServerRow> Servers { get; } = [];
    public IReadOnlyList<string> Filters { get; } = ["All", "SSTP", "L2TP", "OpenVPN", "WireGuard", "SSL-VPN", "Online"];
    public IReadOnlyList<string> ProtocolChoices { get; } = ["Auto", "MS-SSTP", "L2TP/IPsec", "OpenVPN", "WireGuard", "SoftEther SSL-VPN"];
    public bool IsEmpty => Servers.Count == 0 && !IsBusy;
    public string Disclaimer => "DISCLAIMER: When you connect to a VPN server, all data you send and receive — browsing activity, IP address, DNS queries and other traffic that is not blocked — is shared with that VPN server and its operator. Free public VPN servers are often run by unknown third parties and can read or log your traffic. Use them only for non-sensitive traffic, and never for banking, passwords or private accounts.";
    public string HowItWorks => "Sift downloads the live list of free public VPN Gate servers (University of Tsukuba), saves them in a local VPN server database, and scans each server for reachability and latency. Import public configs downloads public OpenVPN (.ovpn) files from the third-party GitHub list 9xN/auto-ovpn, checks that each server is reachable, and adds only reachable ones to the same database. Refresh and Scan all offer to purge non-working servers from the database after your confirmation. Import profile adds local WireGuard (.conf) or OpenVPN (.ovpn) files; these stay on this PC and are not removed by refresh or purge. Use a self-contained profile with inline keys or certificates. Connect picks the first protocol the server offers that this PC can use: MS-SSTP or L2TP/IPsec through the built-in Windows VPN client (username vpn, password vpn; L2TP also uses pre-shared key vpn), OpenVPN through openvpn.exe when installed, WireGuard through wireguard.exe when installed, and SoftEther SSL-VPN through vpncmd.exe when installed. When connected, all Windows internet traffic goes through the full-tunnel VPN and is shared with the VPN server. Sift checks internet access through the tunnel and compares the public IP before and after connect.";

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedProtocolChoiceChanged(string value) => ApplyFilter();

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsEmpty));

    private async Task InitializeAsync()
    {
        try
        {
            _all = _store.Load();
        }
        catch (Exception)
        {
            _all = [];
        }
        ApplyFilter();
        if (_all.Count > 0)
        {
            UpdateCatalogNote();
            return;
        }
        CatalogNote = "Downloading the free VPN Gate server list…";
        await RefreshCatalogAsync();
    }

    private void UpdateCatalogNote()
    {
        var custom = _all.Count(s => s.IsCustomProfile);
        var publicConfigs = _all.Count(s => s.IsPublicConfig);
        var gate = _all.Where(s => !s.IsImportedProfile).ToList();
        var sstp = gate.Count(s => s.SupportsSstp && VpnProtocolPlanner.SstpHost(s).Length > 0);
        var l2tp = gate.Count(s => s.SupportsL2tp);
        var openVpn = gate.Count(s => s.SupportsOpenVpn || s.HasOpenVpnConfig);
        var softEther = gate.Count(s => s.SupportsSoftEther);
        var customNote = custom > 0 ? $" · {custom} custom profile(s)" : "";
        var publicNote = publicConfigs > 0 ? $" · {publicConfigs} public config(s)" : "";
        CatalogNote = $"{gate.Count} VPN Gate servers · {sstp} SSTP · {l2tp} L2TP · {openVpn} OpenVPN · {softEther} SSL-VPN{customNote}{publicNote}";
    }

    [RelayCommand]
    private async Task ImportPublicConfigsAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ScanNote = "Downloading public .ovpn and .conf files…";
        var previous = _all.ToList();
        try
        {
            var result = await _publicConfigs.FetchAsync();
            if (result.Servers.Count == 0)
            {
                Host.ShowSnackbar(result.Error ?? "No public VPN configs were found.");
                return;
            }
            var added = 0;
            var replaced = 0;
            var fetchedIds = result.Servers.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var removedDead = _all.RemoveAll(s => s.IsPublicConfig && !fetchedIds.Contains(s.Id));
            foreach (var server in result.Servers)
            {
                var index = _all.FindIndex(s => s.Id == server.Id);
                if (index >= 0) { _all[index] = server; replaced++; }
                else { _all.Add(server); added++; }
            }
            if (!SaveCatalog())
            {
                _all = previous;
                Host.ShowSnackbar(ScanNote);
                return;
            }
            ApplyFilter();
            UpdateCatalogNote();
            var deadNote = result.UnreachableCount + removedDead > 0 ? $" · {result.UnreachableCount + removedDead} dead removed" : "";
            ScanNote = $"Public configs: {added} added, {replaced} updated, reachable only{deadNote} · {DateTime.Now:HH:mm}";
            var failed = result.SourcesFailed > 0 ? $" {result.SourcesFailed} source(s) failed." : "";
            Host.ShowSnackbar($"Imported {result.Servers.Count} reachable public VPN config(s).{deadNote}. Traffic is shared with the VPN server when connected.{failed}");
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    [RelayCommand]
    private void ImportProfile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import VPN profile",
            Filter = "VPN profiles (*.conf;*.ovpn)|*.conf;*.ovpn|WireGuard profile (*.conf)|*.conf|OpenVPN profile (*.ovpn)|*.ovpn",
            Multiselect = true,
        };
        if (dialog.ShowDialog() != true) return;
        var previous = _all.ToList();
        var added = 0;
        var replaced = 0;
        string? firstError = null;
        foreach (var path in dialog.FileNames)
        {
            var result = CustomVpnProfileParser.ImportFile(path);
            if (result.Profile is null)
            {
                firstError ??= Path.GetFileName(path) + ": " + result.Error;
                continue;
            }
            var index = _all.FindIndex(s => s.Id == result.Profile.Id);
            if (index >= 0)
            {
                _all[index] = result.Profile;
                replaced++;
            }
            else
            {
                _all.Add(result.Profile);
                added++;
            }
        }
        if (added + replaced > 0 && !SaveCatalog())
        {
            _all = previous;
            ApplyFilter();
            UpdateCatalogNote();
            Host.ShowSnackbar(ScanNote);
            return;
        }
        if (added + replaced > 0)
        {
            ApplyFilter();
            UpdateCatalogNote();
        }
        if (firstError is not null) Host.ShowSnackbar(firstError);
        else if (added + replaced > 0) Host.ShowSnackbar($"Imported {added} and replaced {replaced} profile(s).");
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;
        await RefreshCatalogAsync();
    }

    private async Task RefreshCatalogAsync()
    {
        IsBusy = true;
        CatalogNote = "Downloading the free VPN Gate server list…";
        var saved = false;
        try
        {
            var result = await _catalog.FetchAsync();
            if (result.Error is not null)
            {
                if (_all.Count > 0)
                {
                    UpdateCatalogNote();
                    Host.ShowSnackbar(result.Error);
                }
                else
                {
                    CatalogNote = result.Error;
                }
                return;
            }
            var previous = _all;
            _all = VpnServerStore.Merge(_all, result.Servers);
            saved = SaveCatalog();
            if (!saved) _all = previous;
            ApplyFilter();
            UpdateCatalogNote();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CatalogNote = "Could not save the VPN server list: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
        if (saved) OfferPurgeNonWorking();
    }

    [RelayCommand]
    private async Task ScanAllAsync()
    {
        if (IsBusy || _all.Count == 0) return;
        IsBusy = true;
        ScanNote = $"Scanning 0/{_all.Count} servers…";
        var saved = false;
        try
        {
            var progress = new Progress<int>(done => ScanNote = $"Scanning {done}/{_all.Count} servers…");
            var scanned = await VpnServerScanner.ScanAsync(_all, progress);
            var previous = _all;
            _all = scanned.ToList();
            saved = SaveCatalog();
            if (!saved) _all = previous;
            ApplyFilter();
            if (!saved) return;
            var online = _all.Count(s => !s.IsImportedProfile && s.IsOnline == true);
            var imported = _all.Count(s => s.IsImportedProfile);
            var gateCount = _all.Count - imported;
            ScanNote = $"Scan done: {online} online, {gateCount - online} offline" + (imported > 0 ? $" · {imported} imported profile(s) kept" : "") + $" · {DateTime.Now:HH:mm}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not save scan results: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
        if (saved) OfferPurgeNonWorking();
    }

    private void OfferPurgeNonWorking()
    {
        var nonWorking = _all.Where(s => !s.IsImportedProfile && s.IsNonWorking).ToList();
        if (nonWorking.Count == 0) return;
        Host.ShowOverlay(new VpnPurgeDialogViewModel(nonWorking, PurgeServers));
    }

    private void PurgeServers(IReadOnlyList<VpnServer> servers)
    {
        try
        {
            var removed = _store.PurgeNonWorking(servers.SelectMany(s => new[] { s.Id, s.IP }));
            if (removed == 0)
            {
                Host.ShowSnackbar("No non-working servers were removed.");
                return;
            }
            _all = _store.Load();
            ApplyFilter();
            UpdateCatalogNote();
            ScanNote = $"Purged {removed} non-working server(s) · {_all.Count} servers kept";
            Host.ShowSnackbar($"Purged {removed} non-working VPN server(s).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not purge VPN servers: " + ex.Message;
            Host.ShowSnackbar(ScanNote);
        }
    }

    [RelayCommand]
    private async Task ConnectAsync(VpnServerRow? row)
    {
        if (row is null || IsBusy) return;
        if (!row.CanConnect)
        {
            Host.ShowSnackbar(row.ConnectProtocolLine + " · " + VpnClientTools.UnavailableReason(row.Server, PreferredProtocol));
            return;
        }
        IsBusy = true;
        try
        {
            var status = await _vpn.ConnectAsync(row.Server, row.SelectedProtocol);
            ApplyStatus(status);
            if (status.State == VpnConnectionState.Connected)
            {
                Host.ShowSnackbar(status is { InternetOk: true, TunnelVerified: true }
                    ? $"VPN connected. Internet OK, exit IP {status.ExitIp}."
                    : "VPN connected. " + status.Message);
            }
            else
            {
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
        try
        {
            await _vpn.DisconnectAsync();
            ApplyStatus(_vpn.Status);
            Host.ShowSnackbar("VPN disconnected. Temporary profile removed.");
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
        try
        {
            var status = await _vpn.RefreshInternetAsync();
            ApplyStatus(status);
            Host.ShowSnackbar(status is { InternetOk: true, TunnelVerified: true }
                ? $"Internet OK through VPN. Exit IP {status.ExitIp}."
                : status.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool SaveCatalog()
    {
        try
        {
            _store.Save(_all);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not save the VPN server list: " + ex.Message;
            return false;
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
    }

    private void OnVpnStatusChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) ApplyStatus(_vpn.Status);
        else dispatcher.BeginInvoke(() => ApplyStatus(_vpn.Status));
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
    }
}
