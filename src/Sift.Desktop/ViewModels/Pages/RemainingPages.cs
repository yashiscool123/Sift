using System.Collections.ObjectModel;
using System.Windows;
using Sift.Core.TrustedNetworks;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Lists trusted Wi-Fi networks that pause local filtering while connected.</summary>
public sealed partial class TrustedNetworksViewModel : PageViewModel
{
    [ObservableProperty]
    private string _currentSsid = "";

    [ObservableProperty]
    private string _currentStatus = "Checking the current Wi-Fi network…";

    [ObservableProperty]
    private string _newSsid = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private bool _isRefreshing;

    public TrustedNetworksViewModel(IShell host, ShellState state) : base(host, state)
    {
        foreach (var ssid in Settings.TrustedSsids) Networks.Add(ssid);
        _ = RefreshCurrentAsync();
    }

    public ObservableCollection<string> Networks { get; } = [];
    public bool HasNetworks => Networks.Count > 0;
    public bool ShowEmpty => Networks.Count == 0;
    public string EmptyText => "No trusted networks yet. Add your home Wi-Fi to pause local filtering there.";
    public string PauseNote => "When pause is on and this PC connects to a trusted Wi-Fi network, the app stops local filtering. It starts again when you leave the network and Auto-reconnect is on. System protection in the Windows service is not paused.";
    public string CurrentButtonLabel => "Add current Wi-Fi";

    public bool PauseOnTrusted
    {
        get => Settings.PauseOnTrustedNetwork;
        set
        {
            if (Settings.PauseOnTrustedNetwork == value) return;
            Settings.PauseOnTrustedNetwork = value;
            State.Save();
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private async Task RefreshCurrentAsync()
    {
        if (IsRefreshing) return;
        IsRefreshing = true;
        CurrentStatus = "Checking the current Wi-Fi network…";
        Progress.Start("Checking current Wi-Fi", "Reading the connected Wi-Fi network name…");
        try
        {
            var ssid = await TrustedNetworkService.CurrentWifiSsidAsync();
            CurrentSsid = ssid ?? "";
            CurrentStatus = ssid is null
                ? "Not connected to Wi-Fi (Ethernet or no Wi-Fi adapter)."
                : TrustedNetworkService.IsTrusted(Settings.TrustedSsids, ssid)
                    ? $"{ssid} · trusted"
                    : $"{ssid} · not trusted";
        }
        finally
        {
            Progress.Stop();
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void AddCurrent()
    {
        if (string.IsNullOrWhiteSpace(CurrentSsid))
        {
            Message = "No Wi-Fi network is connected. Type a network name below.";
            return;
        }
        AddSsid(CurrentSsid, "Current Wi-Fi added to trusted networks.");
    }

    [RelayCommand]
    private void AddManual()
    {
        var ssid = NewSsid.Trim();
        if (ssid.Length == 0)
        {
            Message = "Enter a Wi-Fi network name.";
            return;
        }
        if (AddSsid(ssid, "Network added to trusted networks.")) NewSsid = "";
    }

    [RelayCommand]
    private void Remove(string? ssid)
    {
        if (!TrustedNetworkService.Remove(Settings.TrustedSsids, ssid)) return;
        State.Save();
        Rebuild();
        Message = $"{ssid} removed from trusted networks.";
    }

    private bool AddSsid(string ssid, string success)
    {
        if (!TrustedNetworkService.Add(Settings.TrustedSsids, ssid))
        {
            Message = "This network is already in the trusted list.";
            return false;
        }
        State.Save();
        Rebuild();
        Message = success;
        _ = RefreshCurrentAsync();
        return true;
    }

    private void Rebuild()
    {
        Networks.Clear();
        foreach (var ssid in Settings.TrustedSsids) Networks.Add(ssid);
        OnPropertyChanged(nameof(HasNetworks));
        OnPropertyChanged(nameof(ShowEmpty));
    }
}

/// <summary>Shows installed apps on Windows; per-app usage data is Android-only.</summary>
public sealed partial class AppManagementViewModel : PageViewModel
{
    private List<InstalledApp> _all = [];

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _status = "Loading installed apps…";

    public AppManagementViewModel(IShell host, ShellState state) : base(host, state) => _ = LoadAsync();

    public ObservableCollection<string> Apps { get; } = [];
    public bool HasApps => Apps.Count > 0;
    public bool ShowEmpty => Apps.Count == 0;
    public string EmptyText => "No installed app matches your search.";
    public string Note => "App Management on Windows is a read-only list of installed apps for Firewall blocking. Android features such as per-app VPN routing, data usage, and per-app DNS query counts are not available on Windows. Per-app query counts need an administrator ETW or WFP session, which Sift does not use. Use Firewall to block an app with a Windows Firewall rule.";

    partial void OnSearchTextChanged(string value) => Rebuild();

    private async Task LoadAsync()
    {
        Progress.Start("Loading installed apps", "Scanning installed programs on this PC…");
        State.App.Activities.Begin("app-management", "Installed app scan", "Scanning installed programs on this PC…", isBackground: true);
        try
        {
            var apps = await Task.Run(InstalledAppCatalog.Load);
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
                _ = dispatcher.BeginInvoke(() => Apply(apps));
            else
                Apply(apps);
        }
        catch (Exception ex)
        {
            Status = "Could not load installed apps: " + ex.Message;
            Progress.Fail(Status, "App scan failed");
            State.App.Activities.Fail("app-management", Status);
        }
    }

    private void Apply(List<InstalledApp> apps)
    {
        _all = apps;
        Status = $"{apps.Count} installed app{(apps.Count == 1 ? "" : "s")} · read-only list · no per-app usage data on Windows";
        Progress.Stop();
        State.App.Activities.Complete("app-management", Status);
        Rebuild();
    }

    private void Rebuild()
    {
        var text = SearchText.Trim();
        Apps.Clear();
        foreach (var app in _all)
        {
            if (text.Length > 0 &&
                !app.Name.Contains(text, StringComparison.OrdinalIgnoreCase) &&
                !app.Path.Contains(text, StringComparison.OrdinalIgnoreCase))
                continue;
            Apps.Add($"{app.Name}\n{app.Path}");
        }
        OnPropertyChanged(nameof(HasApps));
        OnPropertyChanged(nameof(ShowEmpty));
    }
}
