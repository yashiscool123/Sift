using Sift.Core.Vpn;
using Sift.Desktop.Services;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Display row for one VPN Gate server with its catalog attributes and scan result.</summary>
public sealed class VpnServerRow
{
    private readonly VpnProtocol? _preferred;

    public VpnServerRow(VpnServer server, VpnProtocol? preferred = null)
    {
        Server = server;
        _preferred = preferred;
        SelectedProtocol = VpnClientTools.SelectProtocol(server, preferred);
        MissingClient = SelectedProtocol is null ? VpnClientTools.MissingClient(server, preferred) : null;
    }

    public VpnServer Server { get; }
    public VpnProtocol? SelectedProtocol { get; }
    public VpnProtocol? MissingClient { get; }
    public bool CanAutoInstall => MissingClient is { } protocol && VpnClientTools.CanAutoInstall(protocol);
    public bool IsCustomProfile => Server.IsCustomProfile;
    public bool IsPublicConfig => Server.IsPublicConfig;
    private bool IsImported => Server.IsImportedProfile;
    public string Title => Server.IsCustomProfile ? $"Custom · {Server.ProfileName}" : Server.IsPublicConfig ? $"Public · {Server.ProfileName}" : $"{Server.CountryLong} · {Server.IP}";
    public string HostLine => IsImported
        ? (string.IsNullOrWhiteSpace(Server.HostName) ? "Profile saved on this PC" : $"Endpoint: {Server.HostName}")
        : $"Host: {Server.HostName} · {Server.CountryShort}";
    public string SpeedLine => IsImported ? "" : $"Score {Server.Score:N0} · Speed {Server.SpeedMbps:0.0} Mbps · API ping {Server.ApiPingMs} ms";
    public string UsageLine => IsImported ? "" : $"{Server.Sessions:N0} sessions · Up {Server.UptimeDays:0.0} days · {Server.TotalUsers:N0} users · {Server.TotalTrafficGb:N0} GB";
    public string ProtocolLine => IsImported
        ? $"Profile type: {(Server.SupportsWireGuard ? "WireGuard" : "OpenVPN")} · source: {(string.IsNullOrWhiteSpace(Server.Operator) ? "local file" : Server.Operator)}"
        : $"Protocols: {Server.ProtocolList} · Logging: {Server.LogPolicy}";
    public string ConnectProtocolLine => SelectedProtocol is { } protocol
        ? $"Connect with: {VpnProtocolPlanner.DisplayName(protocol)}"
        : $"Not connectable: {UnavailableLabel}";
    public string OperatorLine => Server.IsCustomProfile ? "Stored only on this PC" : Server.IsPublicConfig ? "Public config from the internet · read the disclaimer before connect" : string.IsNullOrWhiteSpace(Server.Operator) ? "" : $"Operator: {Server.Operator}";
    public string ScanLine => Server.IsCustomProfile
        ? "Custom profile · not removed by VPN Gate refresh or purge"
        : Server.IsPublicConfig
        ? "Public config · third-party source, not scanned"
        : Server.IsMissingFromCatalog
        ? Server.LastCheckedUtc is null
            ? $"{Server.CatalogNote} · not scanned yet"
            : $"{Server.CatalogNote} · last scan {ScanResult}"
        : Server.IsOnline switch
        {
            true => $"Scan: online{(Server.LatencyMs is { } ms ? $" · {ms} ms" : "")} · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
            false => $"Scan: offline · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
            _ => "Scan: not checked yet",
        };
    public string ScanResult => Server.IsOnline switch
    {
        true => $"online{(Server.LatencyMs is { } ms ? $" · {ms} ms" : "")} · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
        false => $"offline · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
        _ => "not checked yet",
    };
    public bool CanConnect => SelectedProtocol is not null || CanAutoInstall;
    public string UnavailableLabel => _preferred is { } preferred
        ? VpnClientTools.PreferredUnavailableLabel(Server, preferred)
        : VpnClientTools.NoProtocolLabel(Server);
    public string ConnectLabel => SelectedProtocol is not null ? "Connect" : CanAutoInstall ? "Resolve & connect" : UnavailableLabel;
}
