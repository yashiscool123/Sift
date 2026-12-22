using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

/// <summary>Finds official Windows installer links for optional VPN clients.</summary>
public static partial class VpnInstallerCatalog
{
    public const string OpenVpnDownloadsPage = "https://community.openvpn.net/Downloads";
    public const string WireGuardDownloadsPage = "https://download.wireguard.com/windows-client/";
    public const string OpenVpnFallbackVersion = "2.7.10-I001";
    public const string WireGuardFallbackVersion = "1.1.1";
    public const string OpenVpnPublisher = "OpenVPN Inc.";
    public const string OpenVpnLegacyPublisher = "OpenVPN Technologies, Inc.";
    public const string WireGuardPublisher = "WireGuard LLC";

    public static IReadOnlyList<string> OpenVpnPublishers { get; } =
        [OpenVpnPublisher, OpenVpnLegacyPublisher];

    public static IReadOnlyList<string> WireGuardPublishers { get; } =
        [WireGuardPublisher];

    [GeneratedRegex(@"https://swupdate\.openvpn\.org/community/releases/OpenVPN-(\d+(?:\.\d+)*)-I(\d+)-(amd64|arm64|x86)\.msi", RegexOptions.IgnoreCase)]
    private static partial Regex OpenVpnPattern();

    [GeneratedRegex(@"wireguard-(amd64|arm64|x86)-(\d+(?:\.\d+)*)\.msi", RegexOptions.IgnoreCase)]
    private static partial Regex WireGuardPattern();

    public static string NormalizeArchitecture(string architecture)
    {
        var value = architecture.Trim().ToLowerInvariant();
        return value is "arm64" or "x86" ? value : "amd64";
    }

    public static string OpenVpnFallbackUrl(string architecture) =>
        $"https://swupdate.openvpn.org/community/releases/OpenVPN-{OpenVpnFallbackVersion}-{NormalizeArchitecture(architecture)}.msi";

    public static string WireGuardFallbackUrl(string architecture) =>
        $"https://download.wireguard.com/windows-client/wireguard-{NormalizeArchitecture(architecture)}-{WireGuardFallbackVersion}.msi";

    public static string? ParseOpenVpnInstallerUrl(string html, string architecture)
    {
        var arch = NormalizeArchitecture(architecture);
        string? bestUrl = null;
        (Version Version, int Revision) best = (new Version(0, 0), -1);
        foreach (Match match in OpenVpnPattern().Matches(html))
        {
            if (!string.Equals(match.Groups[3].Value, arch, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Version.TryParse(match.Groups[1].Value, out var version)) continue;
            if (!int.TryParse(match.Groups[2].Value, out var revision)) continue;
            if (version < best.Version || (version == best.Version && revision <= best.Revision)) continue;
            best = (version, revision);
            bestUrl = match.Value;
        }
        return bestUrl;
    }

    public static string? ParseWireGuardInstallerUrl(string html, string architecture)
    {
        var arch = NormalizeArchitecture(architecture);
        string? bestFile = null;
        Version? best = null;
        foreach (Match match in WireGuardPattern().Matches(html))
        {
            if (!string.Equals(match.Groups[1].Value, arch, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Version.TryParse(match.Groups[2].Value, out var version)) continue;
            if (best is not null && version <= best) continue;
            best = version;
            bestFile = match.Value;
        }
        return bestFile is null ? null : WireGuardDownloadsPage + bestFile;
    }
}
