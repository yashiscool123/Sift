using System.Collections.ObjectModel;
using Sift.Core.Dns;
using Sift.Core.Models;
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
    public string Footer => "Sift v0.1.0 · Local test build";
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
        Items.Add(Toggle(Glyphs.Power, Palette.Blue, "Lightweight Mode", "Reduce background work on this PC.",
            () => Settings.LightweightMode, v => Settings.LightweightMode = v));
        _mlRow = Nav(Glyphs.Ml, Palette.Teal, "ML Domain Classifier", MlSubtitle(), () => new MlClassifierViewModel(Host, State));
        Items.Add(_mlRow);
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Auto-reconnect", "Start filtering again after a restart.",
            () => Settings.AutoReconnect, v => Settings.AutoReconnect = v));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "SafeSearch", "Force safe search when filtering is active.",
            () => Settings.SafeSearch, v => Settings.SafeSearch = v));
        Items.Add(Toggle(Glyphs.Lock, Palette.Red, "YouTube Restricted Mode", "Force restricted mode when filtering is active.",
            () => Settings.YouTubeRestricted, v => Settings.YouTubeRestricted = v));

        Items.Add(new SettingsHeaderItem("Advanced & Proxy"));
        Items.Add(Nav(Glyphs.Lock, Palette.Purple, "HTTPS Filtering (BETA)", "Local proxy, root certificate, URL blocking", () => new HttpsFilteringViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Globe, Palette.Blue, "Proxy & VPN", "Free public VPN Gate servers",
            () => new VpnViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Globe, Palette.Teal, "Tailscale", "Status, connect, exit nodes via tailscale.exe", () => new TailscaleViewModel(Host, State)));
        Items.Add(Unavailable(Glyphs.Power, Palette.Orange, "Root Proxy Mode",
            "Root proxy mode is Android-only. Windows uses administrator-approved firewall rules in a later stage."));
        Items.Add(Unavailable(Glyphs.Info, Palette.Purple, "Automation Intent Control",
            "Android automation intents have no Windows equivalent. This feature is not included."));

        Items.Add(new SettingsHeaderItem("Applications"));
        Items.Add(Unavailable(Glyphs.Rules, Palette.Blue, "App Management",
            "Per-app usage reports need network attribution on Windows. They arrive with the firewall stage or are listed as a gap."));
        Items.Add(Unavailable(Glyphs.Lock, Palette.Teal, "Trusted networks",
            "Trusted network auto-pause arrives with system protection. Windows can require location permission to read the Wi-Fi name."));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "Exclude LAN Traffic", "Keep local network traffic out of filtering when the engine runs.",
            () => Settings.ExcludeLanTraffic, v => Settings.ExcludeLanTraffic = v));

        Items.Add(new SettingsHeaderItem("Filters"));
        Items.Add(Nav(Glyphs.Filter, Palette.Blue, "Filter Setup", "Manage filter lists",
            null, () => Host.SelectTab(TabKind.Filter)));
        Items.Add(Toggle(Glyphs.Refresh, Palette.Green, "Enable auto-update", "Update filter lists on a schedule when lists exist.",
            () => Settings.FilterAutoUpdate, v => Settings.FilterAutoUpdate = v));
        Items.Add(new SettingsActionItem(Glyphs.Info, Palette.Orange, "Update frequency", Settings.FilterUpdateFrequency,
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Update frequency",
                "Frequency options are not included in this build. No list is downloaded."))));
        Items.Add(Nav(Glyphs.Globe, Palette.Purple, "GeoIP Database", "Country lookup for Traffic Destinations",
            () => new GeoIpViewModel(Host, State)));

        Items.Add(new SettingsHeaderItem("Interface"));
        Items.Add(Nav(Glyphs.Theme, Palette.Purple, "Theme & Colors", "Theme, accent color", () => new ThemeViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Navigation, Palette.Blue, "Navigation", "Labels, capsule, motion, position",
            () => new NavigationSettingsViewModel(Host, State)));
        Items.Add(Nav(Glyphs.Language, Palette.Green, "Language", "English", () => new LanguageViewModel(Host, State)));

        Items.Add(new SettingsHeaderItem("Notifications"));
        Items.Add(Toggle(Glyphs.Info, Palette.Blue, "Daily summary", "Show a daily summary notification when notifications exist.",
            () => Settings.DailySummary, v => Settings.DailySummary = v));
        Items.Add(Toggle(Glyphs.Check, Palette.Green, "Milestone notifications", "Notify about blocking milestones.",
            () => Settings.MilestoneNotifications, v => Settings.MilestoneNotifications = v));
        Items.Add(Toggle(Glyphs.Info, Palette.Purple, "Home screen tips", "Show the tip card on Home.",
            () => Settings.HomeTips, v => Settings.HomeTips = v));

        Items.Add(new SettingsHeaderItem("Privacy & Diagnostics"));
        Items.Add(Toggle(Glyphs.Info, Palette.Purple, "Anonymous Crash Reporting", "No reports are sent in this build.",
            () => Settings.AnonymousCrashReporting, v => Settings.AnonymousCrashReporting = v));
        Items.Add(Toggle(Glyphs.Logs, Palette.Orange, "Local Debug Logging", "Keep a local debug log for diagnostics.",
            () => Settings.LocalDebugLogging, v => Settings.LocalDebugLogging = v));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Blue, "Export Local Logs",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Export local logs",
                "Log export is not included in this build. Session logs are in memory only."))));

        Items.Add(new SettingsHeaderItem("Data"));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Green, "Export",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Export settings",
                "Backup export is not included in this build."))));
        Items.Add(new SettingsActionItem(Glyphs.Download, Palette.Blue, "Import",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Import settings",
                "Backup import is not included in this build."))));
        Items.Add(new SettingsActionItem(Glyphs.History, Palette.Orange, "Auto-delete old logs", $"Keep logs for {Settings.LogRetentionDays} days",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Auto-delete old logs",
                "Log retention is fixed for this build. Session logs are in memory only."))));
        Items.Add(new SettingsActionItem(Glyphs.Delete, Palette.Red, "Clear logs", "Delete all query logs",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Clear logs",
                "Session logs are in memory only. Use Clear logs on the Logs page."))));
        Items.Add(new SettingsActionItem(Glyphs.Refresh, Palette.Red, "Reset settings", "Restore all settings to their defaults",
            new CommunityToolkit.Mvvm.Input.RelayCommand(ConfirmReset)));

        Items.Add(new SettingsHeaderItem("About"));
        Items.Add(new SettingsActionItem(Glyphs.Refresh, Palette.Green, "Check for updates",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Check for updates",
                "Update checks are not included in this build. No update server was contacted."))));
        Items.Add(new SettingsActionItem(Glyphs.Info, Palette.Blue, "Update channel", "Stable",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info("Update channel",
                "Stable is the only channel in this build."))));
        Items.Add(Nav(Glyphs.Info, Palette.Purple, "About", "Version 0.1.0 · Local test build", () => new AboutViewModel(Host, State)));
        Items.Add(new SettingsActionItem(Glyphs.Info, Palette.Pink, "Support Us", "Buy me a coffee",
            new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSupport)));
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

    private SettingsNavItem Unavailable(string glyph, Palette palette, string title, string message) =>
        new(glyph, palette, title, "Not available in this build",
            new CommunityToolkit.Mvvm.Input.RelayCommand(() => Info(title, message)), "Later");

    private SettingsToggleItem Toggle(string glyph, Palette palette, string title, string subtitle,
        Func<bool> get, Action<bool> set) =>
        new(glyph, palette, title, subtitle, get, value =>
        {
            set(value);
            State.Save();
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
