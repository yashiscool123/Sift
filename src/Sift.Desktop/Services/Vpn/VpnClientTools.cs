using System.IO;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Finds optional VPN clients and picks the best protocol for each VPN Gate server.</summary>
internal static class VpnClientTools
{
    public const string OpenVpnEnvVar = "SIFT_OPENVPN_PATH";
    public const string SoftEtherEnvVar = "SIFT_VPNCMD_PATH";
    public const string WireGuardEnvVar = "SIFT_WIREGUARD_PATH";

    private static Lazy<string?> OpenVpnPath = new(() => FindExecutable(
        OpenVpnEnvVar, "openvpn.exe",
        [@"OpenVPN\bin\openvpn.exe", @"Programs\OpenVPN\bin\openvpn.exe", "openvpn.exe"]));

    private static Lazy<string?> SoftEtherPath = new(() => FindExecutable(
        SoftEtherEnvVar, "vpncmd.exe",
        [@"SoftEther VPN Client\vpncmd.exe", "vpncmd.exe"]));

    private static Lazy<string?> WireGuardPath = new(() => FindExecutable(
        WireGuardEnvVar, "wireguard.exe",
        [@"WireGuard\wireguard.exe", "wireguard.exe"]));

    public static string? OpenVpnExecutable => OpenVpnPath.Value;
    public static string? SoftEtherVpnCmd => SoftEtherPath.Value;
    public static string? WireGuardExecutable => WireGuardPath.Value;

    public static void InvalidateCache()
    {
        OpenVpnPath = new(() => FindExecutable(OpenVpnEnvVar, "openvpn.exe",
            [@"OpenVPN\bin\openvpn.exe", @"Programs\OpenVPN\bin\openvpn.exe", "openvpn.exe"]));
        SoftEtherPath = new(() => FindExecutable(SoftEtherEnvVar, "vpncmd.exe",
            [@"SoftEther VPN Client\vpncmd.exe", "vpncmd.exe"]));
        WireGuardPath = new(() => FindExecutable(WireGuardEnvVar, "wireguard.exe",
            [@"WireGuard\wireguard.exe", "wireguard.exe"]));
    }

    public static bool IsAvailable(VpnProtocol protocol) => protocol switch
    {
        VpnProtocol.OpenVpn => OpenVpnPath.Value is not null,
        VpnProtocol.SoftEther => SoftEtherPath.Value is not null,
        VpnProtocol.WireGuard => WireGuardPath.Value is not null,
        _ => true,
    };

    public static VpnProtocol? MissingClient(VpnServer server, VpnProtocol? preferred = null) =>
        VpnProtocolPlanner.MissingTool(server, preferred,
            OpenVpnPath.Value is not null, SoftEtherPath.Value is not null, WireGuardPath.Value is not null);

    public static bool CanAutoInstall(VpnProtocol protocol) => VpnProtocolPlanner.CanAutoInstall(protocol);

    public static IReadOnlyList<VpnProtocol> AvailableProtocols(VpnServer server) =>
        VpnProtocolPlanner.Select(server, OpenVpnPath.Value is not null, SoftEtherPath.Value is not null, WireGuardPath.Value is not null);

    public static VpnProtocol? SelectProtocol(VpnServer server, VpnProtocol? preferred = null)
    {
        var protocols = AvailableProtocols(server);
        if (preferred is { } wanted) return protocols.Contains(wanted) ? wanted : null;
        return protocols.Count > 0 ? protocols[0] : null;
    }

    public static string PreferredUnavailableLabel(VpnServer server, VpnProtocol preferred)
    {
        if (preferred == VpnProtocol.OpenVpn && OpenVpnPath.Value is null) return "Needs OpenVPN";
        if (preferred == VpnProtocol.SoftEther && SoftEtherPath.Value is null) return "Needs SoftEther";
        if (preferred == VpnProtocol.WireGuard && WireGuardPath.Value is null) return "Needs WireGuard";
        return "No " + preferred switch
        {
            VpnProtocol.L2tp => "L2TP",
            VpnProtocol.Sstp => "SSTP",
            VpnProtocol.OpenVpn => "OpenVPN",
            VpnProtocol.WireGuard => "WireGuard",
            _ => "SoftEther",
        };
    }

    public static string NoProtocolLabel(VpnServer server)
    {
        var builtIn = server.SupportsL2tp || (server.SupportsSstp && VpnProtocolPlanner.SstpHost(server).Length > 0);
        var wantsOpenVpn = server.SupportsOpenVpn || server.HasOpenVpnConfig;
        var wantsSoftEther = server.SupportsSoftEther;
        if (!builtIn && wantsOpenVpn && OpenVpnPath.Value is null) return "Needs OpenVPN";
        if (!builtIn && wantsSoftEther && SoftEtherPath.Value is null) return "Needs SoftEther";
        if (!builtIn && server.SupportsWireGuard && WireGuardPath.Value is null) return "Needs WireGuard";
        return "No protocol";
    }

    public static string UnavailableReason(VpnServer server, VpnProtocol? preferred = null)
    {
        var builtIn = server.SupportsL2tp || (server.SupportsSstp && VpnProtocolPlanner.SstpHost(server).Length > 0);
        var wantsOpenVpn = server.SupportsOpenVpn || server.HasOpenVpnConfig;
        var wantsSoftEther = server.SupportsSoftEther;
        if (preferred == VpnProtocol.OpenVpn && OpenVpnPath.Value is null)
            return "OpenVPN is not installed. Install OpenVPN or set SIFT_OPENVPN_PATH.";
        if (preferred == VpnProtocol.SoftEther && SoftEtherPath.Value is null)
            return "SoftEther VPN Client is not installed. Install SoftEther VPN Client or set SIFT_VPNCMD_PATH.";
        if (preferred == VpnProtocol.WireGuard && WireGuardPath.Value is null)
            return "WireGuard is not installed. Install WireGuard for Windows or set SIFT_WIREGUARD_PATH.";
        if (preferred == VpnProtocol.WireGuard && string.IsNullOrWhiteSpace(server.WireGuardConfig))
            return "This profile has no WireGuard configuration.";
        if (preferred == VpnProtocol.OpenVpn && string.IsNullOrWhiteSpace(server.OpenVpnConfig) && !VpnProtocolPlanner.CanResolveOpenVpn(server))
            return "This server list entry has no OpenVPN profile. Refresh the server list.";
        if (preferred is { } wanted)
            return $"This server does not offer {VpnProtocolPlanner.DisplayName(wanted)}.";
        if (!builtIn && wantsOpenVpn && OpenVpnPath.Value is null)
            return "OpenVPN is not installed. Install OpenVPN or set SIFT_OPENVPN_PATH.";
        if (!builtIn && wantsSoftEther && SoftEtherPath.Value is null)
            return "SoftEther VPN Client is not installed. Install SoftEther VPN Client or set SIFT_VPNCMD_PATH.";
        if (server.SupportsWireGuard && WireGuardPath.Value is null)
            return "WireGuard is not installed. Install WireGuard for Windows or set SIFT_WIREGUARD_PATH.";
        if (wantsOpenVpn && OpenVpnPath.Value is not null && string.IsNullOrWhiteSpace(server.OpenVpnConfig) && !VpnProtocolPlanner.CanResolveOpenVpn(server))
            return "This server list entry has no OpenVPN profile. Refresh the server list.";
        if (wantsOpenVpn && OpenVpnPath.Value is null)
            return "OpenVPN is not installed. Install OpenVPN or set SIFT_OPENVPN_PATH.";
        if (wantsSoftEther && SoftEtherPath.Value is null)
            return "SoftEther VPN Client is not installed. Install SoftEther VPN Client or set SIFT_VPNCMD_PATH.";
        return "This server does not offer a protocol that Sift can use.";
    }

    private static string? FindExecutable(string envVar, string fileName, IReadOnlyList<string> relativePaths)
    {
        var env = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return Path.GetFullPath(env);

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim().Trim('"'), fileName);
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }

        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };
        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            foreach (var relative in relativePaths)
            {
                var candidate = Path.Combine(root, relative);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
        }

        foreach (var relative in relativePaths)
        {
            var candidate = Path.Combine(AppContext.BaseDirectory, relative);
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        var beside = Path.Combine(AppContext.BaseDirectory, fileName);
        return File.Exists(beside) ? Path.GetFullPath(beside) : null;
    }
}
