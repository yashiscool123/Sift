using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Sift.Core.Vpn;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Lists free public VPN Gate servers, scans them, and controls the Windows L2TP/IPsec tunnel.</summary>
public sealed partial class VpnViewModel : PageViewModel
{
    private readonly VpnServerStore _store;
    private readonly VpnCatalogService _catalog;
    private readonly VpnConnectionService _vpn;
    private List<VpnServer> _all = [];

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedFilter;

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
    public IReadOnlyList<string> Filters { get; } = ["All", "L2TP", "Online"];
    public bool IsEmpty => Servers.Count == 0 && !IsBusy;
    public string HowItWorks => "Sift downloads the live list of free public VPN Gate servers (University of Tsukuba) and scans each server for reachability and latency. Connect uses the Windows built-in L2TP/IPsec VPN client with username vpn, password vpn and pre-shared key vpn. When connected, all Windows internet traffic goes through the full-tunnel VPN. Sift checks internet access through the tunnel and compares the public IP before and after connect. Servers without L2TP cannot connect with the Windows client.";

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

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
        var l2tp = _all.Count(s => s.SupportsL2tp);
        CatalogNote = $"{_all.Count} VPN Gate servers · {l2tp} support L2TP/IPsec";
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
        try
        {
            var result = await _catalog.FetchAsync(_all);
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
            _all = result.Servers.ToList();
            SaveCatalog();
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
    }

    [RelayCommand]
    private async Task ScanAllAsync()
    {
        if (IsBusy || _all.Count == 0) return;
        IsBusy = true;
        ScanNote = $"Scanning 0/{_all.Count} servers…";
        try
        {
            var progress = new Progress<int>(done => ScanNote = $"Scanning {done}/{_all.Count} servers…");
            var scanned = await VpnServerScanner.ScanAsync(_all, progress);
            _all = scanned.ToList();
            SaveCatalog();
            ApplyFilter();
            var online = _all.Count(s => s.IsOnline == true);
            ScanNote = $"Scan done: {online} online, {_all.Count - online} offline · {DateTime.Now:HH:mm}";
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
    }

    [RelayCommand]
    private async Task ConnectAsync(VpnServerRow? row)
    {
        if (row is null || IsBusy) return;
        if (!row.CanConnect)
        {
            Host.ShowSnackbar("This server does not offer L2TP/IPsec, so the Windows VPN client cannot connect to it.");
            return;
        }
        IsBusy = true;
        try
        {
            var status = await _vpn.ConnectAsync(row.Server);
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

    private void SaveCatalog()
    {
        try
        {
            _store.Save(_all);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not save the VPN server list: " + ex.Message;
        }
    }

    private void ApplyFilter()
    {
        var text = SearchText.Trim();
        IEnumerable<VpnServer> query = _all;
        if (SelectedFilter == "L2TP") query = query.Where(s => s.SupportsL2tp);
        else if (SelectedFilter == "Online") query = query.Where(s => s.IsOnline == true);
        if (text.Length > 0)
        {
            query = query.Where(s =>
                s.CountryLong.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.CountryShort.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.IP.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.HostName.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.Operator.Contains(text, StringComparison.OrdinalIgnoreCase));
        }
        Servers.Clear();
        foreach (var server in query.OrderByDescending(s => s.Score))
            Servers.Add(new VpnServerRow(server));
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
        StatusServer = status.Server is null ? "" : $"Server: {status.Server.CountryLong} · {status.Server.IP}";
        InternetStatus = (status.State, status.InternetOk, status.TunnelVerified) switch
        {
            (VpnConnectionState.Disconnected, _, _) => "Internet check runs after connect.",
            (VpnConnectionState.Connecting, _, _) => "Checking internet through the VPN tunnel…",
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
