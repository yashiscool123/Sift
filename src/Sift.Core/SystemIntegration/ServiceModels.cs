using Sift.Core.Engine;

namespace Sift.Core.SystemIntegration;

/// <summary>Configuration the Windows service reads at start and after reboot.</summary>
public sealed class ServiceConfig
{
    public bool ProtectionEnabled { get; set; } = true;
    public EngineOptions Engine { get; set; } = new("127.0.0.1", 53, "1.1.1.1", "", "NXDOMAIN", null, true);
    public string EngineExePath { get; set; } = "";
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Status file the service writes so the app can show the real state.</summary>
public sealed class ServiceStatus
{
    public string State { get; set; } = "Stopped";
    public string Message { get; set; } = "";
    public int Port { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record DnsAdapter(
    string InterfaceAlias,
    int InterfaceIndex,
    List<string> ServerAddresses,
    List<string>? Ipv6ServerAddresses = null);

public sealed class DnsBackup
{
    public List<DnsAdapter> Adapters { get; set; } = [];
    public DateTimeOffset CapturedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record SystemActionResult(bool Success, string Message);
