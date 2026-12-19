using Sift.Core.Vpn;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Display row for one VPN Gate server with its catalog attributes and scan result.</summary>
public sealed class VpnServerRow
{
    public VpnServerRow(VpnServer server) => Server = server;

    public VpnServer Server { get; }
    public string Title => $"{Server.CountryLong} · {Server.IP}";
    public string HostLine => $"Host: {Server.HostName} · {Server.CountryShort}";
    public string SpeedLine => $"Score {Server.Score:N0} · Speed {Server.SpeedMbps:0.0} Mbps · API ping {Server.ApiPingMs} ms";
    public string UsageLine => $"{Server.Sessions:N0} sessions · Up {Server.UptimeDays:0.0} days · {Server.TotalUsers:N0} users · {Server.TotalTrafficGb:N0} GB";
    public string ProtocolLine => $"Protocols: {Server.ProtocolList} · Logging: {Server.LogPolicy}";
    public string OperatorLine => string.IsNullOrWhiteSpace(Server.Operator) ? "" : $"Operator: {Server.Operator}";
    public string ScanLine => Server.IsOnline switch
    {
        true => $"Scan: online{(Server.LatencyMs is { } ms ? $" · {ms} ms" : "")} · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
        false => $"Scan: offline · {Server.LastCheckedUtc?.ToLocalTime():HH:mm}",
        _ => "Scan: not checked yet",
    };
    public bool CanConnect => Server.SupportsL2tp;
    public string ConnectLabel => Server.SupportsL2tp ? "Connect" : "No L2TP";
}
