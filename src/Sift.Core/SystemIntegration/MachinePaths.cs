namespace Sift.Core.SystemIntegration;

/// <summary>Machine-wide paths for the Windows service, DNS backup and applied firewall state.</summary>
public static class MachinePaths
{
    public static string MachineDirectory
    {
        get
        {
            var overrideDir = Environment.GetEnvironmentVariable("SIFT_MACHINE_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir)) return overrideDir;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Sift");
        }
    }

    public static string ServiceConfigFile => Path.Combine(MachineDirectory, "service.json");
    public static string ServiceStatusFile => Path.Combine(MachineDirectory, "service-status.json");
    public static string ServiceLogFile => Path.Combine(MachineDirectory, "service.log");
    public static string DnsBackupFile => Path.Combine(MachineDirectory, "dns-backup.json");
    public static string FirewallAppliedFile => Path.Combine(MachineDirectory, "firewall-applied.json");
    public const string ServiceName = "SiftProtection";
    public const string ServiceDisplayName = "Sift Protection Service";
    public const string RulePrefix = "Sift - ";
    public const string LoopbackDns = "127.0.0.1";
}
