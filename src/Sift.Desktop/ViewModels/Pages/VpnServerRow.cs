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
    public bool IsProxyServer => VpnProtocolPlanner.IsProxyOnlyCatalogEntry(Server);
    public bool IsCustomProfile => Server.IsCustomProfile;
    public bool IsPublicConfig => Server.IsPublicConfig;
    private bool IsImported => Server.IsImportedProfile;
    private bool IsCatalogMetadata => !IsImported && Server.Source != VpnServer.VpnGateSource;
    public string Title => Server.IsCustomProfile ? $"Custom · {Server.ProfileName}" : Server.IsPublicConfig ? $"Public · {Server.ProfileName}" : $"{Server.CountryLong} · {Server.IP}";
    public string HostLine => IsImported
        ? (string.IsNullOrWhiteSpace(Server.HostName) ? "Profile saved on this PC" : $"Endpoint: {Server.HostName}")
        : IsCatalogMetadata ? BuildHostLine() : $"Host: {Server.HostName} · {Server.CountryShort}";
    private string BuildHostLine()
    {
        var endpoint = Server.OpenVpnPort > 0 ? $"{Server.HostName}:{Server.OpenVpnPort}" : Server.HostName;
        var parts = new List<string> { $"Host: {endpoint}" };
        if (!string.IsNullOrWhiteSpace(Server.CountryShort)) parts.Add(Server.CountryShort);
        if (!string.IsNullOrWhiteSpace(Server.Transport)) parts.Add(Server.Transport);
        return string.Join(" · ", parts);
    }
    public string SpeedLine => IsImported ? "" : IsCatalogMetadata ? BuildSpeedLine() : $"Score {Server.Score:N0} · Speed {Server.SpeedMbps:0.0} Mbps · API ping {Server.ApiPingMs} ms";
    private string BuildSpeedLine()
    {
        var parts = new List<string>();
        if (Server.SpeedMbps > 0) parts.Add($"Speed {Server.SpeedMbps:0.0} Mbps");
        if (Server.ApiPingMs > 0) parts.Add($"Latency {Server.ApiPingMs} ms");
        if (Server.SuccessRate > 0) parts.Add($"Success {Server.SuccessRate:0.#}%");
        if (!string.IsNullOrWhiteSpace(Server.Freshness)) parts.Add(Server.Freshness);
        return string.Join(" · ", parts);
    }
    public string UsageLine => IsImported ? "" : IsCatalogMetadata ? BuildUsageLine() : $"{Server.Sessions:N0} sessions · Up {Server.UptimeDays:0.0} days · {Server.TotalUsers:N0} users · {Server.TotalTrafficGb:N0} GB";
    private string BuildUsageLine()
    {
        var parts = new List<string>();
        if (Server.Checks7d > 0) parts.Add($"Checks (7d): {Server.Checks7d}");
        if (!string.IsNullOrWhiteSpace(Server.VerificationLabel)) parts.Add($"Status: {Server.VerificationLabel}");
        if (!string.IsNullOrWhiteSpace(Server.CatalogDetails)) parts.Add(Server.CatalogDetails);
        return string.Join(" · ", parts);
    }
    public string ProtocolLine => IsImported
        ? $"Profile type: {(Server.SupportsWireGuard ? "WireGuard" : "OpenVPN")} · source: {(string.IsNullOrWhiteSpace(Server.Operator) ? "local file" : Server.Operator)}"
        : IsCatalogMetadata
            ? $"Protocols: {Server.ProtocolList} · Provider: {Server.Operator}"
            : $"Protocols: {Server.ProtocolList} · Logging: {Server.LogPolicy}";
    public string ConnectProtocolLine => SelectedProtocol is { } protocol
        ? $"Connect with: {VpnProtocolPlanner.DisplayName(protocol)}"
        : IsProxyServer
            ? $"Connect with: {Server.CatalogProtocol} proxy (Windows system proxy)"
            : $"Not connectable: {UnavailableLabel}";
    public string OperatorLine => Server.IsCustomProfile ? "Stored only on this PC" : Server.IsPublicConfig ? "Public config from the internet · read the disclaimer before connect" : IsCatalogMetadata ? (Server.DetailUrl.Length > 0 ? $"Details: {Server.DetailUrl}" : "Public catalog server") : string.IsNullOrWhiteSpace(Server.Operator) ? "" : $"Operator: {Server.Operator}";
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
    public bool CanConnect => SelectedProtocol is not null || CanAutoInstall || IsProxyServer;
    public string UnavailableLabel => IsCatalogMetadata
        ? IsProxyServer
            ? $"Connect downloads the {Server.CatalogProtocol} config and uses Windows system proxy"
            : "Profile not downloaded"
        : _preferred is { } preferred
            ? VpnClientTools.PreferredUnavailableLabel(Server, preferred)
            : VpnClientTools.NoProtocolLabel(Server);
    public string ConnectLabel => SelectedProtocol is not null
        ? "Connect"
        : IsProxyServer
            ? "Connect"
            : IsCatalogMetadata
                ? "Profile needed"
                : CanAutoInstall ? "Resolve & connect" : UnavailableLabel;
}
