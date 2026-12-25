using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record PublicVpnListAllServersPage(IReadOnlyList<VpnServer> Servers, int TotalPages);

/// <summary>Parses the paginated publicvpnlist.com/all-servers/ HTML tables.</summary>
public static class PublicVpnListAllServersParser
{
    public const string AllServersUrl = "https://publicvpnlist.com/all-servers/";
    public const int MaxPages = 60;

    private static readonly Regex RowRegex = new(@"<tr\b[^>]*>(.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex ProtocolRegex = new("pvl-protocol-label\">([^<]+)<", RegexOptions.Compiled);
    private static readonly Regex EndpointRegex = new("<code>([^<]+)</code>", RegexOptions.Compiled);
    private static readonly Regex DetailRegex = new("href=\"([^\"]*?/server/[^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex TokenRegex = new("/server/([^/?#]+)", RegexOptions.Compiled);
    private static readonly Regex CountryRegex = new("vless-exit-country\">([^<]*)<", RegexOptions.Compiled);
    private static readonly Regex ExitIpRegex = new("vless-exit-ip\">([^<]*)<", RegexOptions.Compiled);
    private static readonly Regex ConnectionTdRegex = new(@"<td\s+data-label=""Connection""[^>]*>(.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex StrongRegex = new("<strong>(.*?)</strong>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex SpanRegex = new("<span>(.*?)</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex PerformanceRegex = new(@"<small>(.*?)</small>\s*<strong>(.*?)</strong>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex TimeRegex = new("<time[^>]*datetime=\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ChecksRegex = new("data-checks=\"([^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SuccessRegex = new("data-success=\"([^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SourceTdRegex = new(@"<td\s+data-label=""Source""[^>]*>(.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex StatusRegex = new("vless-status-badge\">([^<]+)<", RegexOptions.Compiled);
    private static readonly Regex PageRegex = new(@"Page\s+\d+\s+of\s+(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TagRegex = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex NumberRegex = new(@"\d+(?:\.\d+)?", RegexOptions.Compiled);

    private static readonly Dictionary<string, string> CountryCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["albania"] = "AL", ["australia"] = "AU", ["austria"] = "AT", ["bangladesh"] = "BD",
        ["belarus"] = "BY", ["belgium"] = "BE", ["brazil"] = "BR", ["bulgaria"] = "BG",
        ["canada"] = "CA", ["costa rica"] = "CR", ["croatia"] = "HR", ["czech republic"] = "CZ",
        ["czechia"] = "CZ", ["ecuador"] = "EC", ["egypt"] = "EG", ["finland"] = "FI",
        ["france"] = "FR", ["georgia"] = "GE", ["germany"] = "DE", ["grenada"] = "GD",
        ["hong kong"] = "HK", ["hong kong sar china"] = "HK", ["hungary"] = "HU", ["india"] = "IN",
        ["indonesia"] = "ID", ["ireland"] = "IE", ["italy"] = "IT", ["japan"] = "JP",
        ["latvia"] = "LV", ["lithuania"] = "LT", ["moldova"] = "MD", ["moldova, republic of"] = "MD",
        ["myanmar"] = "MM", ["netherlands"] = "NL", ["new zealand"] = "NZ", ["peru"] = "PE",
        ["philippines"] = "PH", ["poland"] = "PL", ["portugal"] = "PT", ["romania"] = "RO",
        ["russia"] = "RU", ["russian federation"] = "RU", ["singapore"] = "SG", ["south africa"] = "ZA",
        ["south korea"] = "KR", ["korea"] = "KR", ["spain"] = "ES", ["sri lanka"] = "LK",
        ["taiwan"] = "TW", ["thailand"] = "TH", ["uk"] = "GB", ["ukraine"] = "UA",
        ["united kingdom"] = "GB", ["united states"] = "US", ["united states of america"] = "US",
        ["usa"] = "US", ["vietnam"] = "VN",
    };

    public static int ExtractTotalPages(string html)
    {
        var match = PageRegex.Match(html);
        if (!match.Success) return 1;
        return int.TryParse(match.Groups[1].Value, out var total) ? Math.Clamp(total, 1, MaxPages) : 1;
    }

    public static IReadOnlyList<VpnServer> Parse(string html)
    {
        var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in RowRegex.Matches(html))
        {
            var row = match.Groups[1].Value;
            var protocolMatch = ProtocolRegex.Match(row);
            if (!protocolMatch.Success) continue;
            var protocol = protocolMatch.Groups[1].Value.Trim().ToUpperInvariant();
            if (protocol.Length == 0) continue;
            var endpoint = CleanText(EndpointRegex.Match(row).Groups[1].Value);
            if (!TrySplitHostPort(endpoint, out var host, out var port)) continue;
            var detailHref = DetailRegex.Match(row).Groups[1].Value.Trim();
            var token = TokenRegex.Match(detailHref).Groups[1].Value.Trim();
            if (token.Length == 0) continue;
            var sourceName = CleanText(SourceTdRegex.Match(row).Groups[1].Value);
            if (sourceName.Length == 0) sourceName = "PublicVPNList";
            var country = CleanText(CountryRegex.Match(row).Groups[1].Value).Replace("Server:", "", StringComparison.OrdinalIgnoreCase).Trim();
            var exitIp = CleanText(ExitIpRegex.Match(row).Groups[1].Value);
            if (exitIp is "—" or "-") exitIp = "";
            var connection = ConnectionTdRegex.Match(row).Groups[1].Value;
            var transport = CleanText(StrongRegex.Match(connection).Groups[1].Value).ToUpperInvariant();
            var security = CleanText(SpanRegex.Match(connection).Groups[1].Value).ToUpperInvariant();
            double? speedMbps = null;
            long? latencyMs = null;
            long? handshakeMs = null;
            foreach (Match metric in PerformanceRegex.Matches(row))
            {
                var label = CleanText(metric.Groups[1].Value).ToLowerInvariant();
                var number = ParseNumber(CleanText(metric.Groups[2].Value));
                if (label == "speed") speedMbps = number;
                else if (label is "tunnel rtt" or "https") latencyMs ??= number is null ? null : (long)number.Value;
                else if (label == "handshake") handshakeMs ??= number is null ? null : (long)number.Value;
            }
            latencyMs ??= handshakeMs;
            var checkedAt = TimeRegex.Match(row).Groups[1].Value.Trim();
            var checks = int.TryParse(ChecksRegex.Match(row).Groups[1].Value, out var checkCount) ? checkCount : 0;
            var success = double.TryParse(SuccessRegex.Match(row).Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var successValue)
                ? (int)Math.Round(Math.Clamp(successValue, 0, 100))
                : (int?)null;
            var status = CleanText(StatusRegex.Match(row).Groups[1].Value);
            var detailUrl = ResolveUrl(detailHref);
            var protocolLower = protocol.ToLowerInvariant();
            var protocolDisplay = DisplayName(protocolLower);
            var details = new List<string>();
            if (transport.Length > 0)
            {
                details.Add(security.Length > 0 && security != "UNKNOWN" ? $"{transport}/{security}" : transport);
            }
            if (exitIp.Length > 0) details.Add($"Exit {exitIp}");
            var server = new VpnServer
            {
                Id = "publicvpnlist:" + token,
                Source = VpnServer.PublicVpnListAllSource,
                ProfileName = $"{country}{(country.Length > 0 ? " " : "")}#{token}",
                HostName = host,
                IP = host,
                CountryLong = country,
                CountryShort = CountryCodes.GetValueOrDefault(country, ""),
                Operator = sourceName,
                CatalogProtocol = protocolDisplay,
                CatalogDetails = string.Join(" · ", details),
                Transport = transport,
                VerificationLabel = status,
                Freshness = "",
                SiteCheckedAt = checkedAt,
                SuccessRate = success ?? 0,
                Checks7d = checks,
                ApiPingMs = latencyMs is null ? 0 : (int)latencyMs.Value,
                SpeedMbps = speedMbps ?? 0,
                OpenVpnRemote = host,
                OpenVpnPort = port,
                SupportsOpenVpn = false,
                SupportsWireGuard = protocolLower == "wireguard",
                HasOpenVpnConfig = false,
                LogPolicy = "Not verified",
                Message = status,
                DetailUrl = detailUrl,
                IsOnline = null,
                LastCheckedUtc = null,
            };
            servers[server.Id] = server;
        }
        return servers.Values.ToList();
    }

    public static string DisplayName(string protocol) => protocol switch
    {
        "openvpn" => "OpenVPN",
        "shadowsocks" => "Shadowsocks",
        "vmess" => "VMess",
        "vless" => "VLESS",
        "trojan" => "Trojan",
        "hysteria2" => "Hysteria2",
        "wireguard" => "WireGuard",
        "tuic" => "TUIC",
        "ikev2" => "IKEv2",
        _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(protocol),
    };

    private static bool TrySplitHostPort(string value, out string host, out int port)
    {
        host = "";
        port = 0;
        var trimmed = value.Trim();
        if (trimmed.StartsWith('['))
        {
            var close = trimmed.IndexOf(']');
            if (close <= 1 || close + 1 >= trimmed.Length || trimmed[close + 1] != ':') return false;
            host = trimmed[1..close].Trim();
            if (!int.TryParse(trimmed[(close + 2)..], out port) || port < 1 || port > 65535) return false;
            return host.Length > 0;
        }
        var colon = trimmed.LastIndexOf(':');
        if (colon <= 0) return false;
        host = trimmed[..colon].Trim();
        return host.Length > 0 && int.TryParse(trimmed[(colon + 1)..].Trim(), out port) && port is >= 1 and <= 65535;
    }

    private static string CleanText(string value) =>
        WhitespaceRegex.Replace(TagRegex.Replace(WebUtility.HtmlDecode(value), " "), " ").Trim();

    private static double? ParseNumber(string value)
    {
        var match = NumberRegex.Match(value);
        return match.Success && double.TryParse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static string ResolveUrl(string href)
    {
        var trimmed = href.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return trimmed;
        return new Uri(new Uri(PublicVpnListParser.HomeUrl), trimmed).ToString();
    }
}
