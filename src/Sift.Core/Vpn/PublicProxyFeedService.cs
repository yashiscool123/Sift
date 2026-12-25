using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record PublicProxyFeedResult(IReadOnlyList<VpnServer> Servers, string? Error);

/// <summary>Parses plain or base64 proxy subscription feeds into VpnServer proxy entries.</summary>
public static class PublicProxyFeedParser
{
    public const int MaxEntriesPerFeed = 120;

    public static readonly (string Name, string Url)[] Feeds =
    [
        ("morpheusadam v2ray-config mini", "https://raw.githubusercontent.com/morpheusadam/v2ray-config/main/subs/bundles/mini.txt"),
        ("morpheusadam v2ray-config lite", "https://raw.githubusercontent.com/morpheusadam/v2ray-config/main/subs/bundles/lite.txt"),
        ("lagzian SS-Collector reality", "https://raw.githubusercontent.com/lagzian/SS-Collector/main/configs/psg/reality.txt"),
        ("AriyanMLZM github-v2ray-configs", "https://raw.githubusercontent.com/AriyanMLZM/github-v2ray-configs/main/All/All_Configs_Sub.txt"),
    ];

    private static readonly Regex UriRegex = new(
        "(?:vless|vmess|trojan|ss|hysteria2|hy2|tuic)://[^\\s\"'<>]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CountryRegex = new(
        @"(?:^|[^A-Za-z])([A-Z]{2})(?:[^A-Za-z]|$)",
        RegexOptions.Compiled);

    public static IReadOnlyList<VpnServer> Parse(string body, string feedName, string feedUrl)
    {
        if (string.IsNullOrWhiteSpace(body)) return [];
        var text = WebUtility.HtmlDecode(body);
        if (!text.Contains("://", StringComparison.Ordinal))
            text = TryDecodeBase64(text) ?? text;

        var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            foreach (Match match in UriRegex.Matches(line))
            {
                var uri = match.Value.TrimEnd(',', ';', ')', ']');
                var parsed = VpnProxyConfigParser.Parse(uri);
                if (!parsed.Success) continue;
                var protocol = VpnProxyConfigParser.ProtocolKey(parsed.Protocol);
                if (!VpnProxyConfigParser.IsSupportedProtocol(protocol)) continue;
                var id = "publicfeed:" + ShortHash(uri);
                if (servers.ContainsKey(id)) continue;
                var display = DisplayName(protocol);
                var tag = ExtractTag(uri);
                var countryCode = CountryFromTag(tag);
                servers[id] = new VpnServer
                {
                    Id = id,
                    Source = VpnServer.PublicProxyFeedSource,
                    ProfileName = !string.IsNullOrWhiteSpace(tag) ? tag : $"{display} {parsed.Server}:{parsed.Port}",
                    HostName = parsed.Server,
                    IP = parsed.Server,
                    CountryLong = countryCode.Length > 0 ? countryCode : "",
                    CountryShort = countryCode,
                    Operator = feedName,
                    CatalogProtocol = display,
                    CatalogDetails = "Public proxy feed",
                    Transport = "",
                    VerificationLabel = "",
                    Freshness = "",
                    SiteCheckedAt = DateTimeOffset.UtcNow.ToString("O"),
                    OpenVpnRemote = parsed.Server,
                    OpenVpnPort = parsed.Port,
                    SupportsOpenVpn = false,
                    SupportsWireGuard = false,
                    HasOpenVpnConfig = false,
                    LogPolicy = "Not verified",
                    Message = "Public proxy feed: " + feedName,
                    DetailUrl = feedUrl,
                    ProxyConfig = uri,
                    IsOnline = null,
                    LastCheckedUtc = null,
                };
                if (servers.Count >= MaxEntriesPerFeed) return servers.Values.ToList();
            }
        }
        return servers.Values.ToList();
    }

    public static string DisplayName(string protocol) => protocol switch
    {
        "shadowsocks" => "Shadowsocks",
        "hysteria2" => "Hysteria2",
        "vmess" => "VMess",
        "vless" => "VLESS",
        "trojan" => "Trojan",
        "tuic" => "TUIC",
        _ => protocol,
    };

    private static string ExtractTag(string uri)
    {
        var hash = uri.IndexOf('#');
        if (hash < 0 || hash + 1 >= uri.Length) return "";
        try
        {
            var tag = Uri.UnescapeDataString(uri[(hash + 1)..]).Trim();
            return tag.Length > 80 ? tag[..80] : tag;
        }
        catch (UriFormatException)
        {
            return "";
        }
    }

    private static string CountryFromTag(string tag)
    {
        if (tag.Length == 0) return "";
        var match = CountryRegex.Match(tag);
        if (!match.Success) return "";
        var code = match.Groups[1].Value;
        return code is "VPN" or "TLS" or "SS" or "WS" ? "" : code;
    }

    private static string? TryDecodeBase64(string input)
    {
        var clean = Regex.Replace(input, @"\s+", "").Replace('-', '+').Replace('_', '/');
        var padding = clean.Length % 4;
        if (padding is 2 or 3) clean += new string('=', 4 - padding);
        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(clean));
            return decoded.Contains("://", StringComparison.Ordinal) ? decoded : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string ShortHash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes.AsSpan(0, 8)).ToLowerInvariant();
    }
}

/// <summary>Downloads several public proxy subscription feeds in parallel.</summary>
public sealed class PublicProxyFeedService
{
    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.6"));
        return client;
    }

    public async Task<PublicProxyFeedResult> FetchAsync(CancellationToken ct = default)
    {
        var tasks = PublicProxyFeedParser.Feeds.Select(async feed =>
        {
            try
            {
                using var response = await Client.GetAsync(feed.Url, HttpCompletionOption.ResponseHeadersRead, ct)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var servers = PublicProxyFeedParser.Parse(body, feed.Name, feed.Url);
                return (Servers: servers, Error: servers.Count == 0 ? $"{feed.Name}: no usable proxy URIs." : (string?)null);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                or OperationCanceledException or InvalidOperationException)
            {
                return (Servers: (IReadOnlyList<VpnServer>)[], Error: $"{feed.Name}: {ex.Message}");
            }
        }).ToArray();
        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        foreach (var result in results)
        {
            if (result.Error is not null) errors.Add(result.Error);
            foreach (var server in result.Servers) servers.TryAdd(server.Id, server);
        }
        if (servers.Count == 0)
            return new PublicProxyFeedResult([], errors.Count == 0
                ? "Public proxy feeds returned no servers."
                : string.Join("; ", errors.Distinct()));
        return new PublicProxyFeedResult(servers.Values.ToList(),
            errors.Count == 0 ? null : string.Join("; ", errors.Distinct()));
    }
}
