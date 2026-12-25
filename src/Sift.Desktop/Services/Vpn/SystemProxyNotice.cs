using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Text and state for the indicator shown while a proxy connection uses the Windows system proxy.</summary>
public static class SystemProxyNotice
{
    public const string Title = "Windows system proxy is on · only apps that use it are tunneled";

    public const string TunneledApps =
        "Tunneled: browsers and other apps that follow the Windows proxy settings (most web browsers, Windows Store apps, and apps that use WinINet or WinHTTP).";

    public const string NotTunneledApps =
        "Not tunneled: apps that ignore the Windows proxy settings, such as many games, some command-line tools, some messaging and torrent apps, and apps with their own network stack. Local and LAN addresses bypass the proxy. Sift HTTPS filtering is off. Disconnect on the Proxy & VPN page turns the system proxy off.";

    public static bool IsActive(VpnConnectionStatus status) =>
        status.State == VpnConnectionState.Connected &&
        status.Server is { } server &&
        VpnProtocolPlanner.IsProxyOnlyCatalogEntry(server);

    public static string Summary(VpnConnectionStatus status)
    {
        if (status.Server is not { } server) return "";
        var exit = string.IsNullOrWhiteSpace(status.ExitIp)
            ? (status.TunnelVerified ? "not reported" : "not verified")
            : status.ExitIp;
        return $"{server.CatalogProtocol} proxy · exit IP {exit} · Windows proxy 127.0.0.1";
    }
}
