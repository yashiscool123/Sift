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
    }

    public string StatusTitle => "Not connected";
    public string StatusText => "Protection is not set up yet. This build does not change DNS or filter traffic.";
    public string PowerCaption => "Set up protection";
    public string RoutingPill => "Local DNS · not running";
    public string BrandTag => "Private ad blocking for Windows";
    public string QueriesText => "0";
    public string BlockedText => "0";
    public string BlockRateText => "0%";
    public string RuleCountText => "0";

    public bool ShowTip => Settings.HomeTips;
    public bool ShowOverview => Settings.DashboardWidgets.Contains("overview");
    public bool ShowTraffic => Settings.DashboardWidgets.Contains("traffic");
    public bool ShowTopBlocked => Settings.DashboardWidgets.Contains("top-blocked");
    public bool CanAddOverview => !ShowOverview;
    public bool CanAddTraffic => !ShowTraffic;
    public bool CanAddTopBlocked => !ShowTopBlocked;
    public bool HasWidgets => ShowOverview || ShowTraffic || ShowTopBlocked;

    [RelayCommand]
    private void SetupProtection()
    {
        Host.ShowOverlay(new InfoSheetViewModel("Protection is not connected",
            "This build contains the interface only. The local filtering engine arrives in Stage 2. The Windows service and system DNS connection arrive in Stage 3. No DNS setting and no network traffic are changed in this build."));
    }

    [RelayCommand]
    private void ToggleEdit() => IsEditing = !IsEditing;

    [RelayCommand]
    private void OpenStatistics() => Host.Navigate(new StatisticsViewModel(Host, State));

    [RelayCommand]
    private void OpenLogs() => Host.Navigate(new LogsViewModel(Host, State));

    [RelayCommand]
    private void OpenBrowser() =>
        Host.ShowOverlay(new InfoSheetViewModel("In-app browser",
            "The in-app browser needs the filtering engine. It arrives in a later stage."));

    [RelayCommand]
    private void OpenTestPage() =>
        Host.ShowOverlay(new InfoSheetViewModel("Test ad blocking",
            "The test page opens in your default browser. Ad blocking is not active in this build, so the test page would show no blocked ads. This action is enabled after the engine is connected."));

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
