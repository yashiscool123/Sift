using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public enum VpnProtocol
{
    L2tp,
    Sstp,
    OpenVpn,
    SoftEther,
    WireGuard,
}

/// <summary>Picks the VPN Gate protocols this machine can use for a server.</summary>
public static partial class VpnProtocolPlanner
{
    [GeneratedRegex(@"^[A-Za-z0-9.-]+$")]
    private static partial Regex SafeHostPattern();

    public static string DisplayName(VpnProtocol protocol) => protocol switch
    {
        VpnProtocol.L2tp => "L2TP/IPsec",
        VpnProtocol.Sstp => "SSTP",
        VpnProtocol.OpenVpn => "OpenVPN",
        VpnProtocol.SoftEther => "SoftEther SSL-VPN",
        VpnProtocol.WireGuard => "WireGuard",
        _ => protocol.ToString(),
    };

    /// <summary>VPN Gate SSTP needs the DDNS host name, not the raw IP address.</summary>
    public static string SstpHost(VpnServer server)
    {
        var host = server.HostName.Trim();
        if (host.Length == 0) return "";
        if (!host.Contains('.', StringComparison.Ordinal)) host += ".opengw.net";
        return SafeHostPattern().IsMatch(host) ? host : "";
    }

    /// <summary>Ordered by preference: built-in SSTP, built-in L2TP, OpenVPN, SoftEther, WireGuard.</summary>
    public static IReadOnlyList<VpnProtocol> Select(VpnServer server, bool hasOpenVpnTool, bool hasSoftEtherTool, bool hasWireGuardTool = false)
    {
        var protocols = new List<VpnProtocol>();
        if (server.SupportsSstp && SstpHost(server).Length > 0) protocols.Add(VpnProtocol.Sstp);
        if (server.SupportsL2tp) protocols.Add(VpnProtocol.L2tp);
        var hasOpenVpnConfig = !string.IsNullOrWhiteSpace(server.OpenVpnConfig);
        if ((server.SupportsOpenVpn || server.HasOpenVpnConfig) && hasOpenVpnConfig && hasOpenVpnTool)
            protocols.Add(VpnProtocol.OpenVpn);
        if (server.SupportsSoftEther && hasSoftEtherTool) protocols.Add(VpnProtocol.SoftEther);
        if (server.SupportsWireGuard && !string.IsNullOrWhiteSpace(server.WireGuardConfig) && hasWireGuardTool)
            protocols.Add(VpnProtocol.WireGuard);
        return protocols;
    }

    /// <summary>Returns the first missing VPN client that blocks this server, if any.</summary>
    public static VpnProtocol? MissingTool(
        VpnServer server, VpnProtocol? preferred,
        bool hasOpenVpnTool, bool hasSoftEtherTool, bool hasWireGuardTool = false)
    {
        var hasOpenVpnConfig = !string.IsNullOrWhiteSpace(server.OpenVpnConfig);
        var hasWireGuardConfig = !string.IsNullOrWhiteSpace(server.WireGuardConfig);
        if (preferred is { } wanted)
        {
            return wanted switch
            {
                VpnProtocol.OpenVpn when (server.SupportsOpenVpn || server.HasOpenVpnConfig) && hasOpenVpnConfig && !hasOpenVpnTool => VpnProtocol.OpenVpn,
                VpnProtocol.SoftEther when server.SupportsSoftEther && !hasSoftEtherTool => VpnProtocol.SoftEther,
                VpnProtocol.WireGuard when server.SupportsWireGuard && hasWireGuardConfig && !hasWireGuardTool => VpnProtocol.WireGuard,
                _ => null,
            };
        }
        var builtIn = server.SupportsL2tp || (server.SupportsSstp && SstpHost(server).Length > 0);
        if (builtIn) return null;
        if ((server.SupportsOpenVpn || server.HasOpenVpnConfig) && hasOpenVpnConfig && !hasOpenVpnTool)
            return VpnProtocol.OpenVpn;
        if (server.SupportsSoftEther && !hasSoftEtherTool) return VpnProtocol.SoftEther;
        if (server.SupportsWireGuard && hasWireGuardConfig && !hasWireGuardTool) return VpnProtocol.WireGuard;
        return null;
    }

    public static bool CanAutoInstall(VpnProtocol protocol) =>
        protocol is VpnProtocol.OpenVpn or VpnProtocol.WireGuard;

}
