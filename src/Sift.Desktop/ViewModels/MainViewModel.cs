using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Core.TrustedNetworks;
using Sift.Desktop.Infrastructure;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Pages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IShell
{
    private readonly AppState _app;
    private readonly System.Windows.Threading.DispatcherTimer _trustedTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private Action? _overlayClosedCallback;
    private CancellationTokenSource? _snackbarCts;
    private bool _pausedByTrusted;
    private bool _checkingTrusted;

    [ObservableProperty]
    private bool _isOnboarding;

    [ObservableProperty]
    private PageViewModel? _currentPage;

    [ObservableProperty]
    private OverlayViewModel? _overlay;

    [ObservableProperty]
    private TabItemViewModel? _selectedTab;

    [ObservableProperty]
    private bool _hasSnackbar;

    [ObservableProperty]
    private string _snackbarText = "";

    [ObservableProperty]
    private bool _useBottomNav;

    [ObservableProperty]
    private Dock _railDock = Dock.Left;

    public MainViewModel(AppState app)
    {
        _app = app;
        State = new ShellState(app);
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellState.IsWide)) UpdateNavigationLayout();
        };
        _app.SettingsChanged += OnSettingsChanged;
        WeakEventManager<VpnConnectionService, EventArgs>.AddHandler(
            app.Vpn, nameof(VpnConnectionService.StatusChanged), OnVpnStatusChanged);

        Onboarding = new OnboardingViewModel(this, State);
        IsOnboarding = !app.Settings.OnboardingCompleted;
        if (!IsOnboarding) BuildShell();
        UpdateNavigationLayout();
        _trustedTimer.Tick += async (_, _) => await EvaluateTrustedNetworkAsync();
        _trustedTimer.Start();
    }

    private async Task EvaluateTrustedNetworkAsync()
    {
        if (_checkingTrusted) return;
        _checkingTrusted = true;
        try
        {
            if (!Settings.PauseOnTrustedNetwork && !_pausedByTrusted) return;
            var ssid = await TrustedNetworkService.CurrentWifiSsidAsync();
            var onTrusted = TrustedNetworkService.IsTrusted(Settings.TrustedSsids, ssid);
            if (onTrusted && Settings.PauseOnTrustedNetwork && _app.Engine.State == EngineState.Running)
            {
                var paused = await _app.PauseLocalTunnelAsync();
                if (!paused.Success) return;
                _pausedByTrusted = true;
                ShowSnackbar($"Paused local filtering on trusted network {ssid}.");
            }
            else if (!onTrusted && _pausedByTrusted)
            {
                _pausedByTrusted = false;
                if (Settings.AutoReconnect && (await _app.ResumeLocalTunnelAsync()).Success)
                    ShowSnackbar("Left trusted network. Local filtering started again.");
            }
        }
        catch (Exception)
        {
            // The monitor keeps running; the next tick retries.
        }
        finally
        {
            _checkingTrusted = false;
        }
    }

    public ShellState State { get; }
    System.Windows.Input.ICommand IShell.GoBackCommand => GoBackCommand;
    public OnboardingViewModel Onboarding { get; }
    public ObservableCollection<TabItemViewModel> Tabs { get; } = [];
    public AppSettings Settings => State.Settings;

    public string WindowTitle => AppSettings.AppName;
    public bool IsSystemProxyActive => SystemProxyNotice.IsActive(_app.Vpn.Status);
    public string SystemProxyTitle => SystemProxyNotice.Title;
    public string SystemProxySummary => SystemProxyNotice.Summary(_app.Vpn.Status);
    public string SystemProxyTunneledApps => SystemProxyNotice.TunneledApps;
    public string SystemProxyNotTunneledApps => SystemProxyNotice.NotTunneledApps;
    public bool IsShellVisible => !IsOnboarding;
    public bool IsRailVisible => !UseBottomNav;
    public bool HasOverlay => Overlay is not null;
    public bool ShowNavLabels => Settings.ShowNavLabels;
    public bool IsCapsule => Settings.CapsuleNavigation;

    partial void OnIsOnboardingChanged(bool value) => OnPropertyChanged(nameof(IsShellVisible));

    partial void OnOverlayChanged(OverlayViewModel? value) => OnPropertyChanged(nameof(HasOverlay));

    partial void OnSelectedTabChanged(TabItemViewModel? value)
    {
        if (value is not null && value.Stack.Count > 0) CurrentPage = value.Current;
    }

    public void FinishOnboarding()
    {
        Settings.OnboardingCompleted = true;
        _app.Save();
        IsOnboarding = false;
        BuildShell();
        SelectTab(TabKind.Home);
        _app.TriggerStartupAutoUpdatesInBackground();
    }

    private void BuildShell()
    {
        var remembered = SelectedTab?.Kind ?? TabKind.Home;
        SelectedTab = null;
        Tabs.Clear();

        var home = new TabItemViewModel(TabKind.Home, "Home", Glyphs.Home);
        home.Stack.Add(new HomeViewModel(this, State));
        var second = new TabItemViewModel(TabKind.Filter, "", "");
        second.Stack.Add(CreateSecondRoot());
        ApplySecondTabLabels(second);
        var firewall = new TabItemViewModel(TabKind.Firewall, "Firewall", Glyphs.Firewall);
        firewall.Stack.Add(new FirewallViewModel(this, State));
        var rules = new TabItemViewModel(TabKind.DomainRules, "Domain Rules", Glyphs.Rules);
        rules.Stack.Add(new DomainRulesViewModel(this, State));
        var settings = new TabItemViewModel(TabKind.Settings, "Settings", Glyphs.Settings);
        settings.Stack.Add(new SettingsViewModel(this, State));

        Tabs.Add(home);
        Tabs.Add(second);
        Tabs.Add(firewall);
        Tabs.Add(rules);
        Tabs.Add(settings);
        SelectTab(remembered);
    }

    private PageViewModel CreateSecondRoot()
    {
        var mode = Settings.SecondaryTab;
        if (mode == SecondaryTabMode.Proxy)
            return new VpnViewModel(this, State);
        return new FilterViewModel(this, State);
    }

    private string SecondTabTitle => Settings.SecondaryTab == SecondaryTabMode.Proxy ? "Proxy" : "Filter";
    private static string SecondTabIcon(SecondaryTabMode mode) => mode == SecondaryTabMode.Proxy ? Glyphs.Globe : Glyphs.Filter;

    private void ApplySecondTabLabels(TabItemViewModel tab)
    {
        tab.Title = SecondTabTitle;
        tab.Icon = SecondTabIcon(Settings.SecondaryTab);
    }

    private void UpdateSecondTab()
    {
        if (Tabs.Count < 2) return;
        var tab = Tabs[1];
        var wantProxy = Settings.SecondaryTab == SecondaryTabMode.Proxy;
        var isProxy = tab.Stack[0] is VpnViewModel;
        ApplySecondTabLabels(tab);
        if (wantProxy == isProxy) return;
        tab.Stack.Clear();
        tab.Stack.Add(CreateSecondRoot());
        if (SelectedTab == tab) CurrentPage = tab.Current;
    }

    // ---- IShell ----
    public void Navigate(PageViewModel page)
    {
        if (SelectedTab is null) return;
        SelectedTab.Stack.Add(page);
        CurrentPage = page;
    }

    public void SelectTab(TabKind tab)
    {
        var item = Tabs.FirstOrDefault(t => t.Kind == tab);
        if (item is null) return;
        if (!ReferenceEquals(SelectedTab, item)) SelectedTab = item;
        if (!ReferenceEquals(CurrentPage, item.Current)) CurrentPage = item.Current;
    }

    public void OpenSettingsPage(PageViewModel page)
    {
        SelectTab(TabKind.Settings);
        var settingsTab = Tabs.FirstOrDefault(t => t.Kind == TabKind.Settings);
        if (settingsTab?.Stack.FirstOrDefault() is SettingsViewModel settings)
        {
            settings.OpenDetail(page);
            if (SelectedTab == settingsTab) CurrentPage = settingsTab.Current;
        }
    }

    public void ShowOverlay(OverlayViewModel overlay, Action? onClosed = null)
    {
        if (Overlay is not null) DetachOverlay();
        _overlayClosedCallback = onClosed;
        Overlay = overlay;
        overlay.CloseRequested += HandleOverlayCloseRequested;
    }

    public void CloseOverlay()
    {
        if (Overlay is not null) HandleOverlayCloseRequested(Overlay);
    }

    public async void ShowSnackbar(string message)
    {
        _snackbarCts?.Cancel();
        _snackbarCts = new CancellationTokenSource();
        var token = _snackbarCts.Token;
        SnackbarText = message;
        HasSnackbar = true;
        try
        {
            await Task.Delay(3500, token);
            if (!token.IsCancellationRequested) HasSnackbar = false;
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void HandleOverlayCloseRequested(OverlayViewModel overlay)
    {
        if (!ReferenceEquals(Overlay, overlay)) return;
        DetachOverlay();
        var callback = _overlayClosedCallback;
        _overlayClosedCallback = null;
        callback?.Invoke();
    }

    private void DetachOverlay()
    {
        if (Overlay is not null) Overlay.CloseRequested -= HandleOverlayCloseRequested;
        Overlay = null;
    }

    // ---- Window and navigation state ----
    public void UpdateViewport(double windowWidthDip) => State.IsWide = windowWidthDip >= 600;

    [RelayCommand]
    public void GoBack()
    {
        if (Overlay is not null)
        {
            CloseOverlay();
            return;
        }
        if (SelectedTab is null) return;
        if (SelectedTab.Stack[0] is SettingsViewModel settings && settings.Detail is not null && SelectedTab.Stack.Count == 1)
        {
            settings.CloseDetail();
            return;
        }
        if (SelectedTab.Stack.Count > 1)
        {
            SelectedTab.Stack.RemoveAt(SelectedTab.Stack.Count - 1);
            CurrentPage = SelectedTab.Current;
            return;
        }
        if (SelectedTab.Kind != TabKind.Home) SelectTab(TabKind.Home);
    }

    private void OnVpnStatusChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) RaiseSystemProxyNotice();
        else dispatcher.BeginInvoke(RaiseSystemProxyNotice);
    }

    private void RaiseSystemProxyNotice()
    {
        OnPropertyChanged(nameof(IsSystemProxyActive));
        OnPropertyChanged(nameof(SystemProxySummary));
    }

    private void OnSettingsChanged()
    {
        OnPropertyChanged(nameof(ShowNavLabels));
        OnPropertyChanged(nameof(IsCapsule));
        UpdateNavigationLayout();
        UpdateSecondTab();
    }

    private void UpdateNavigationLayout()
    {
        var bottom = !State.IsWide || Settings.NavigationPosition == NavigationPosition.Bottom;
        UseBottomNav = bottom;
        RailDock = Settings.NavigationPosition == NavigationPosition.Right ? Dock.Right : Dock.Left;
        OnPropertyChanged(nameof(IsRailVisible));
    }
}
