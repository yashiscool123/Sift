using System.Collections.ObjectModel;
using Sift.Core.Dns;
using Sift.Core.Models;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using Sift.Desktop.ViewModels.Pages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private SettingsNavItem? _dnsRow;
    private SettingsActionItem? _dnsResponseRow;
    private SettingsNavItem? _mlRow;
    private SettingsActionItem? _frequencyRow;
    private SettingsActionItem? _vpnFrequencyRow;
    private SettingsActionItem? _retentionRow;
    private SettingsActionItem? _updateChannelRow;
    private SettingsNavItem? _automationRow;

    [ObservableProperty]
    private PageViewModel? _detail;

    public SettingsViewModel(IShell host, ShellState state) : base(host, state)
    {
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellState.IsWide)) RaiseVisibility();
        };
        Host.State.App.SettingsChanged += UpdateDynamicRows;
        BuildItems();
    }

    public ObservableCollection<SettingsItem> Items { get; } = [];
    public string Footer => $"Sift v{AppVersion.Display}";
    public bool IsListVisible => State.IsWide || Detail is null;
    public bool IsDetailVisible => Detail is not null;
    public bool ShowCompactBack => Detail is not null && !State.IsWide;

    partial void OnDetailChanged(PageViewModel? value) => RaiseVisibility();

    private void RaiseVisibility()
    {
        OnPropertyChanged(nameof(IsListVisible));
        OnPropertyChanged(nameof(IsDetailVisible));
        OnPropertyChanged(nameof(ShowCompactBack));
    }

    public void OpenDetail(PageViewModel page) => Detail = page;

    [RelayCommand]
    public void CloseDetail() => Detail = null;

    private void UpdateDynamicRows()
    {
        if (_dnsRow is not null) _dnsRow.Subtitle = DnsSubtitle();
        if (_dnsResponseRow is not null) _dnsResponseRow.TrailingText = DnsResponseLabel();
        if (_mlRow is not null) _mlRow.Subtitle = MlSubtitle();
        if (_frequencyRow is not null) _frequencyRow.TrailingText = Settings.FilterUpdateFrequency;
        if (_vpnFrequencyRow is not null) _vpnFrequencyRow.TrailingText = Settings.VpnUpdateFrequency;
        if (_retentionRow is not null)
        {
            _retentionRow.TrailingText = RetentionLabel();
            _retentionRow.Subtitle = $"Keep logs for {RetentionLabel()}";
        }
        if (_updateChannelRow is not null) _updateChannelRow.TrailingText = Settings.UpdateChannel;
        if (_automationRow is not null) _automationRow.TrailingText = Settings.AutomationEnabled ? "On" : "Off";
    }

    private void RefreshEngineIfRunning()
    {
        if (State.App.Engine.State == Sift.Core.Engine.EngineState.Running)
            State.App.RefreshEngineInBackground();
    }

    private string DnsSubtitle() => DnsProviderCatalog.Get(Settings.DnsProviderId).Name;

    private string DnsResponseLabel() => Settings.DnsResponseType switch
    {
        DnsResponseType.Nxdomain => "NXDOMAIN",
        DnsResponseType.Refused => "REFUSED",
        _ => $"Custom IP ({Settings.CustomBlockIp})",
    };

    private string MlSubtitle()
    {
        if (!Settings.MlEnabled) return "Off";
        return Settings.MlPausedUntilUtc is { } until && until > DateTimeOffset.UtcNow ? "Paused" : "On";
    }

    private void BuildItems()
    {
        Items.Clear();

        Items.Add(new SettingsHeaderItem("Protection"));
        Items.Add(Nav(Glyphs.Lock, Palette.Green, "System protection", "Windows service, system DNS, boot recovery",
            () => new SystemProtectionViewModel(Host, State)));
        _dnsRow = Nav(Glyphs.Globe, Palette.Blue, "DNS Server", DnsSubtitle(), () => new DnsServerViewModel(Host, State));
        Items.Add(_dnsRow);
        _dnsResponseRow = new SettingsActionItem(Glyphs.Info, Palette.Orange, "DNS response type",
            "Answer for blocked domains", new CommunityToolkit.Mvvm.Input.RelayCommand(OpenDnsResponse), DnsResponseLabel());
        Items.Add(_dnsResponseRow);
        Items.Add(Toggle(Glyphs.Power, Palette.Blue, "Lightweight Mode", "Force ML classification on and learn rules from enabled filters.",
            () => Settings.LightweightMode, v =>
            {
                Settings.LightweightMode = v;
                if (v) Settings.MlEnabled = true;
                UpdateDynamicRows();
                if (State.App.Engine.State == Sift.Core.Engine.EngineState.Running)
                    State.App.RefreshEngineInBackground();
            }));
        _mlRow = Nav(Glyphs.Ml, Palette.Teal, "ML Domain Classifier", MlSubtitle(), () => new MlClassifierViewModel(Host, State));
        Items.Add(_mlRow);
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Auto-reconnect", "Restart local filtering after leaving a trusted network.",
            () => Settings.AutoReconnect, v => Settings.AutoReconnect = v));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "SafeSearch",
            "Force safe search on Google, Bing, DuckDuckGo and YouTube through DNS.",
            () => Settings.SafeSearch, v =>
            {
                Settings.SafeSearch = v;
                RefreshEngineIfRunning();
            }));
        Items.Add(Toggle(Glyphs.Lock, Palette.Red, "YouTube Restricted Mode",
            "Force restricted mode on YouTube through DNS.",
            () => Settings.YouTubeRestricted, v =>
            {
                Settings.YouTubeRestricted = v;
                RefreshEngineIfRunning();
            }));

        Items.Add(new SettingsHeaderItem("Advanced & Proxy"));
        Items.Add(Nav(Glyphs.Lock, Palette.Purple, "HTTPS Filtering (BETA)", "Local proxy, root certificate, URL blocking", () => new HttpsFilteringViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Globe, Palette.Blue, "Proxy & VPN", "Free public VPN Gate servers",
            () => new VpnViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Globe, Palette.Teal, "Tailscale", "Status, connect, exit nodes via tailscale.exe", () => new TailscaleViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Power, Palette.Orange, "Root Proxy Mode", "Mapped to System protection on Windows",
            () => new SystemProtectionViewModel(Host, State)));
        _automationRow = Nav(Glyphs.Info, Palette.Purple, "Automation Intent Control", "Local named pipe with bearer token",
            () => new AutomationViewModel(Host, State));
        _automationRow.TrailingText = Settings.AutomationEnabled ? "On" : "Off";
        Items.Add(_automationRow);

        Items.Add(new SettingsHeaderItem("Applications"));
        Items.Add(Nav(Glyphs.Rules, Palette.Blue, "App Management", "Installed apps; no per-app usage data on Windows",
            () => new AppManagementViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Lock, Palette.Teal, "Trusted networks", "Pause local filtering on trusted Wi-Fi",
            () => new TrustedNetworksViewModel(Host, State)));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "Exclude LAN Traffic",
            "Send .local, .lan and single-label names to LAN DNS, not to upstream resolvers.",
            () => Settings.ExcludeLanTraffic, v =>
            {
                Settings.ExcludeLanTraffic = v;
                RefreshEngineIfRunning();
            }));

        Items.Add(new SettingsHeaderItem("Filters"));
        Items.Add(Nav(Glyphs.Filter, Palette.Blue, "Filter Setup", "Manage filter lists",
            null, () => Host.SelectTab(TabKind.Filter)));
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Enable auto-update", "Update all enabled filter lists at app start and on a schedule.",
            () => Settings.FilterAutoUpdate, v => Settings.FilterAutoUpdate = v,
            v => { if (v) State.App.TriggerFilterAutoUpdateInBackground(force: true); }));
        _frequencyRow = new SettingsActionItem(Glyphs.Info, Palette.Orange, "Update frequency",
            "How often saved filter lists update", new CommunityToolkit.Mvvm.Input.RelayCommand(OpenFrequency), Settings.FilterUpdateFrequency);
        Items.Add(_frequencyRow);
        Items.Add(Toggle(Glyphs.Globe, Palette.Teal, "Auto-update only on Wi-Fi",
            "Skip scheduled updates when this PC uses a mobile broadband link.",
            () => Settings.AutoUpdateWifiOnly, v => Settings.AutoUpdateWifiOnly = v));
        Items.Add(Toggle(Glyphs.Info, Palette.Blue, "Filter update notifications",
            "Show a Windows notification when filter lists update in the background.",
            () => Settings.FilterUpdateNotifications, v => Settings.FilterUpdateNotifications = v));
        Items.Add(Nav(Glyphs.Globe, Palette.Purple, "GeoIP Database", "Country lookup for Traffic Destinations",
            () => new GeoIpViewModel(Host, State)));

        Items.Add(new SettingsHeaderItem("VPN Servers"));
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Enable VPN auto-update", "Refresh the VPN and proxy catalogs at app start and on a schedule, also while Sift is closed.",
            () => Settings.VpnAutoUpdate, v => Settings.VpnAutoUpdate = v,
            v => { if (v) State.App.TriggerVpnAutoUpdateInBackground(force: true); }));
        _vpnFrequencyRow = new SettingsActionItem(Glyphs.Info, Palette.Orange, "VPN update frequency",
            "How often the VPN server list updates", new CommunityToolkit.Mvvm.Input.RelayCommand(OpenVpnFrequency), Settings.VpnUpdateFrequency);
        Items.Add(_vpnFrequencyRow);
        Items.Add(Toggle(Glyphs.Info, Palette.Blue, "VPN update notifications",
            "Show a Windows notification when the VPN server list updates or fails.",
            () => Settings.VpnUpdateNotifications, v => Settings.VpnUpdateNotifications = v));

        Items.Add(new SettingsHeaderItem("Interface"));
        Items.Add(Nav(Glyphs.Theme, Palette.Purple, "Theme & Colors", "Theme, accent color", () => new ThemeViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Navigation, Palette.Blue, "Navigation", "Labels, capsule, position",
            () => new NavigationSettingsViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Language, Palette.Green, "Language", "English", () => new LanguageViewModel(Host, State)));

        Items.Add(new SettingsHeaderItem("Notifications"));
        Items.Add(Toggle(Glyphs.Info, Palette.Blue, "Daily summary",
            "Show a Windows notification with today's stats after 20:00 local time.",
            () => Settings.DailySummary, v => Settings.DailySummary = v));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "Milestone notifications",
            "Show a Windows notification when blocked-query milestones are reached.",
            () => Settings.MilestoneNotifications, v => Settings.MilestoneNotifications = v));
        Items.Add(Toggle(Glyphs.Info, Palette.Purple, "Home screen tips", "Show the tip card on Home.",
            () => Settings.HomeTips, v => Settings.HomeTips = v));

        Items.Add(new SettingsHeaderItem("Identity Protection"));
        Items.Add(Toggle(Glyphs.Lock, Palette.Green, "Mask browser identity",
            "Random browser identity per run (User-Agent, language) and trimmed Referer.",
            () => Settings.MaskBrowserIdentity, v => Settings.MaskBrowserIdentity = v));
        Items.Add(Toggle(Glyphs.Info, Palette.Blue, "Strip tracking parameters",
            "Remove utm_*, fbclid and other tracking tags from browser links.",
            () => Settings.StripTrackingParams, v => Settings.StripTrackingParams = v));
        Items.Add(Toggle(Glyphs.Firewall, Palette.Teal, "Fingerprint noise",
            "Add small canvas, WebGL and audio noise to the in-app browser.",
            () => Settings.BrowserFingerprintNoise, v => Settings.BrowserFingerprintNoise = v));

        Items.Add(new SettingsHeaderItem("Privacy & Diagnostics"));
        Items.Add(Toggle(Glyphs.Info, Palette.Purple, "Anonymous Crash Reporting",
            "Save crash reports locally and send them to GitHub Issues when a token is configured. No personal data is included.",
            () => Settings.AnonymousCrashReporting, v => Settings.AnonymousCrashReporting = v));
        Items.Add(Toggle(Glyphs.Logs, Palette.Orange, "Local Debug Logging",
            "Write engine, ML and HTTPS debug lines to sift-debug.log.",
            () => Settings.LocalDebugLogging, v => Settings.LocalDebugLogging = v));
        Items.Add(new SettingsActionItem(Glyphs.Logs, Palette.Orange, "View debug log",
            "Show recent lines from sift-debug.log", new CommunityToolkit.Mvvm.Input.RelayCommand(ViewDebugLog)));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Blue, "Export Local Logs",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ExportLogs)));

        Items.Add(new SettingsHeaderItem("Data"));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Green, "Export",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ExportBackup)));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Blue, "Import",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ImportBackup)));
        _retentionRow = new SettingsActionItem(Glyphs.History, Palette.Orange, "Auto-delete old logs",
            $"Keep logs for {RetentionLabel()}", new CommunityToolkit.Mvvm.Input.RelayCommand(OpenRetention), RetentionLabel());
        Items.Add(_retentionRow);
        Items.Add(new SettingsActionItem(Glyphs.Delete, Palette.Red, "Clear logs", "Delete all query logs",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ClearLogs)));
        Items.Add(new SettingsActionItem(Glyphs.Refresh, Palette.Red, "Reset settings", "Restore all settings to their defaults",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ConfirmReset)));

        Items.Add(new SettingsHeaderItem("About"));
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Auto-update Sift",
            "Check, download and install updates in the background. Sift restarts after an update.",
            () => Settings.AutoAppUpdate, v => Settings.AutoAppUpdate = v,
            v => { if (v) State.App.AppUpdates.TriggerBackground(); }));
        Items.Add(new SettingsActionItem(Glyphs.Refresh, Palette.Green, "Check for updates",
            "Check now, then download and install if a new version is found",
            new CommunityToolkit.Mvvm.Input.RelayCommand(CheckForUpdates)));
        _updateChannelRow = new SettingsActionItem(Glyphs.Info, Palette.Blue, "Update channel",
            "Release channel for automatic updates", new CommunityToolkit.Mvvm.Input.RelayCommand(OpenUpdateChannel), Settings.UpdateChannel);
        Items.Add(_updateChannelRow);
        Items.Add(Nav(Glyphs.Info, Palette.Purple, "About", $"Version {AppVersion.Display}", () => new AboutViewModel(Host, State)));
        Items.Add(new SettingsActionItem(Glyphs.Info, Palette.Pink, "Support Us", "Buy me a coffee",
            new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSupport)));
    }

    private void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            Info("Open link", $"Could not open {url} in your browser.");
        }
    }

    private const string SupportUrl = "https://buymeacoffee.com/yashiscool123";

    private void OpenSupport()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SupportUrl) { UseShellExecute = true });
        }
        catch (Exception)
        {
            Info("Support Us", $"Could not open {SupportUrl} in your browser.");
        }
    }

    private SettingsNavItem Nav(string glyph, Palette palette, string title, string subtitle,
        Func<PageViewModel>? factory, Action? action = null)
    {
        var command = factory is not null
            ? new CommunityToolkit.Mvvm.Input.RelayCommand(() => OpenDetail(factory()))
            : new CommunityToolkit.Mvvm.Input.RelayCommand(() => action?.Invoke());
        return new SettingsNavItem(glyph, palette, title, subtitle, command);
    }

    private SettingsNavItem AndroidOnly(string glyph, Palette palette, string title, string subtitle, string message) =>
        new(glyph, palette, title, subtitle,
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info(title, message)), "Android only");

    private SettingsToggleItem Toggle(string glyph, Palette palette, string title, string subtitle,
        Func<bool> get, Action<bool> set, Action<bool>? afterSave = null) =>
        new(glyph, palette, title, subtitle, get, value =>
        {
            set(value);
            State.Save();
            afterSave?.Invoke(value);
        });

    private void Info(string title, string message) => Host.ShowOverlay(new InfoSheetViewModel(title, message));

    private void OpenDnsResponse() =>
        Host.ShowOverlay(new DnsResponseSheetViewModel(Host, State), UpdateDynamicRows);

    private void ConfirmReset() =>
        Host.ShowOverlay(new ConfirmDialogViewModel("Reset settings",
            "Restore all settings to their defaults? Your saved domain rules are not deleted.", "Reset", () =>
            {
                State.App.ResetSettings();
                BuildItems();
                Detail = null;
                Host.ShowSnackbar("Settings reset to defaults.");
            }));
}
