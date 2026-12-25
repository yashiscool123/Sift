namespace Sift.Core.Models;

public enum ThemeMode
{
    System,
    Light,
    Dark,
    Oled,
}

public enum AccentPreset
{
    Green,
    Blue,
    Purple,
    Orange,
    Pink,
    Teal,
    Grey,
    Dynamic,
    Custom,
}

public enum NavigationPosition
{
    Left,
    Right,
    Bottom,
}

public enum SecondaryTabMode
{
    Auto,
    Filter,
    Proxy,
}

public enum DnsResponseType
{
    Nxdomain,
    Refused,
    CustomIp,
}

/// <summary>All user settings stored in %LOCALAPPDATA%\Sift\settings.json.</summary>
public sealed class AppSettings
{
    public const string AppName = "Sift";

    public bool OnboardingCompleted { get; set; }
    public int OnboardingCrashReportsChoice { get; set; } = -1;

    // Appearance
    public ThemeMode ThemeMode { get; set; } = ThemeMode.System;
    public AccentPreset AccentPreset { get; set; } = AccentPreset.Green;
    public string CustomAccentHex { get; set; } = "#238636";
    public bool ReduceMotion { get; set; }

    // Navigation
    public bool ShowNavLabels { get; set; } = true;
    public bool CapsuleNavigation { get; set; }
    public NavigationPosition NavigationPosition { get; set; } = NavigationPosition.Left;
    public SecondaryTabMode SecondaryTab { get; set; } = SecondaryTabMode.Auto;

    // DNS
    public string DnsProviderId { get; set; } = "system";
    public string DnsProtocol { get; set; } = "PLAIN";
    public string FallbackDnsAddress { get; set; } = "9.9.9.9";
    public string CustomDnsAddress { get; set; } = "";
    public string DohUrl { get; set; } = "";
    public string OdoHRelayUrl { get; set; } = "";
    public string PreferredIpType { get; set; } = "auto";
    public DnsResponseType DnsResponseType { get; set; } = DnsResponseType.Nxdomain;
    public string CustomBlockIp { get; set; } = "0.0.0.0";

    // Protection toggles
    public bool SafeSearch { get; set; }
    public bool YouTubeRestricted { get; set; }
    public bool AutoReconnect { get; set; } = true;
    public bool ProxyVpnMode { get; set; }
    public bool LightweightMode { get; set; }
    public bool ExcludeLanTraffic { get; set; } = true;
    public bool FilterAutoUpdate { get; set; } = true;
    public bool FilterUpdateNotifications { get; set; } = true;
    public bool AutoUpdateWifiOnly { get; set; }
    public string FilterUpdateFrequency { get; set; } = "24 hours";
    public DateTimeOffset? LastFilterAutoUpdateAttemptUtc { get; set; }
    public bool VpnAutoUpdate { get; set; } = true;
    public bool VpnUpdateNotifications { get; set; } = true;
    public string VpnUpdateFrequency { get; set; } = "24 hours";
    public DateTimeOffset? LastVpnAutoUpdateAttemptUtc { get; set; }
    public int LogRetentionDays { get; set; } = 7;
    public bool RecordDnsLogs { get; set; } = true;
    public bool FirewallEnabled { get; set; }

    // Trusted networks and updates
    public List<string> TrustedSsids { get; set; } = [];
    public bool PauseOnTrustedNetwork { get; set; }
    public string UpdateChannel { get; set; } = "Stable";
    public bool AutoAppUpdate { get; set; } = true;
    public DateTimeOffset? LastAppUpdateCheckUtc { get; set; }

    // Automation (Windows equivalent of Android automation intents)
    public bool AutomationEnabled { get; set; }
    public string AutomationToken { get; set; } = "";
    public long LastMilestoneNotified { get; set; }
    public long LastDailySummaryUnix { get; set; }
    public long LifetimeQueries { get; set; }
    public long LifetimeBlocked { get; set; }

    // ML Domain Classifier
    public bool MlEnabled { get; set; } = true;
    public DateTimeOffset? MlPausedUntilUtc { get; set; }
    public List<string> MlExceptions { get; set; } = [];
    public List<string> MlDismissedDomains { get; set; } = [];
    public List<MlDynamicRule> MlDynamicRules { get; set; } = [];

    // Identity protection (default on)
    public bool StripTrackingParams { get; set; } = true;
    public bool MaskBrowserIdentity { get; set; } = true;
    public bool BrowserFingerprintNoise { get; set; } = true;
    public bool BrowserAdBlock { get; set; } = true;
    public bool BrowserPopupBlock { get; set; } = true;
    public bool BrowserDesktopMode { get; set; }

    // Notifications and privacy
    public bool DailySummary { get; set; }
    public bool MilestoneNotifications { get; set; } = true;
    public bool HomeTips { get; set; } = true;
    public bool AnonymousCrashReporting { get; set; }
    public bool LocalDebugLogging { get; set; }

    // Home dashboard
    public List<string> DashboardWidgets { get; set; } =
        ["overview", "traffic", "top-blocked"];

    // Window placement (DIP)
    public double WindowWidth { get; set; } = 1180;
    public double WindowHeight { get; set; } = 820;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

public sealed class MlDynamicRule
{
    public string Domain { get; set; } = "";
    public string Category { get; set; } = "";
    public double Score { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
    public string Source { get; set; } = "classifier";
    public string CategoryKey => Sift.Core.Ml.MlDomainScorer.CodeFromCategory(Category);
    public string CategoryLabel => Sift.Core.Ml.MlDomainScorer.CategoryLabel(Category);
}
