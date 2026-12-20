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
    public string FallbackDnsAddress { get; set; } = "9.9.9.9";
    public DnsResponseType DnsResponseType { get; set; } = DnsResponseType.Nxdomain;
    public string CustomBlockIp { get; set; } = "0.0.0.0";

    // Protection toggles
    public bool SafeSearch { get; set; }
    public bool YouTubeRestricted { get; set; }
    public bool AutoReconnect { get; set; } = true;
    public bool LightweightMode { get; set; }
    public bool ExcludeLanTraffic { get; set; } = true;
    public bool FilterAutoUpdate { get; set; } = true;
    public string FilterUpdateFrequency { get; set; } = "24 hours";
    public int LogRetentionDays { get; set; } = 7;

    // Trusted networks and updates
    public List<string> TrustedSsids { get; set; } = [];
    public bool PauseOnTrustedNetwork { get; set; }
    public string UpdateChannel { get; set; } = "Stable";

    // ML Domain Classifier
    public bool MlEnabled { get; set; }
    public DateTimeOffset? MlPausedUntilUtc { get; set; }
    public List<string> MlExceptions { get; set; } = [];
    public List<MlDynamicRule> MlDynamicRules { get; set; } = [];

    // Identity protection (default on)
    public bool StripTrackingParams { get; set; } = true;
    public bool MaskBrowserIdentity { get; set; } = true;
    public bool BrowserFingerprintNoise { get; set; } = true;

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
}
