using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record ProxyFreeOnlyFetchResult(IReadOnlyList<VpnServer> Servers, string? Error);
public sealed record ProxyFreeOnlyPage(IReadOnlyList<VpnServer> Servers, int TotalPages);

/// <summary>Parses the __NEXT_DATA__ VPN list embedded in proxyfreeonly.com HTML pages.</summary>
public static class ProxyFreeOnlyParser
{
    public const string HomeUrl = "https://proxyfreeonly.com/free-vpn-list";
    public const int MaxPages = 60;

    private static readonly Regex NextDataRegex = new(
        @"<script[^>]*id=[""']__NEXT_DATA__[""'][^>]*>(.*?)</script>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex NumberRegex = new(@"\d+(?:\.\d+)?", RegexOptions.Compiled);

    public static string? ExtractNextData(string html)
    {
        var match = NextDataRegex.Match(html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value).Trim() : null;
    }

    public static ProxyFreeOnlyPage ParsePage(string html)
    {
        var payload = ExtractNextData(html);
        if (payload is null) return new ProxyFreeOnlyPage([], 1);
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("props", out var props) ||
                !props.TryGetProperty("pageProps", out var pageProps)) return new ProxyFreeOnlyPage([], 1);
            var totalPages = pageProps.TryGetProperty("totalPages", out var total) && total.TryGetInt32(out var value)
                ? Math.Clamp(value, 1, MaxPages)
                : 1;
            if (!pageProps.TryGetProperty("vpnList", out var list) || list.ValueKind != JsonValueKind.Array)
                return new ProxyFreeOnlyPage([], totalPages);
            var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in list.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object) continue;
                var server = ToServer(row);
                if (server is not null) servers[server.Id] = server;
            }
            return new ProxyFreeOnlyPage(servers.Values.ToList(), totalPages);
        }
        catch (JsonException)
        {
            return new ProxyFreeOnlyPage([], 1);
        }
    }

    private static VpnServer? ToServer(JsonElement row)
    {
        var ip = Text(row, "ip");
        var host = Text(row, "host");
        if (host.Length == 0) host = ip;
        if (host.Length == 0) return null;
        var countryName = "";
        var countryCode = "";
        if (row.TryGetProperty("country", out var country) && country.ValueKind == JsonValueKind.Object)
        {
            countryName = Text(country, "name");
            countryCode = Text(country, "countryCode").ToUpperInvariant();
            if (countryCode.Length > 2) countryCode = countryCode[..2];
            if (countryName.Length == 0) countryName = countryCode;
        }
        var latency = ParseMs(Text(row, "latency")) ?? ParseMs(Text(row, "speed"));
        var upTime = IntValue(row, "upTime");
        var updatedAt = Text(row, "updatedAt");
        var username = Text(row, "username");
        var password = Text(row, "password");
        var load = Text(row, "speed");
        var details = new List<string>();
        if (ip.Length > 0 && ip != host) details.Add($"IP {ip}");
        if (username.Length > 0 || password.Length > 0) details.Add($"Login {(username.Length > 0 ? username : "-")} / {(password.Length > 0 ? password : "-")}");
        if (load.Length > 0) details.Add($"Load {load}");
        if (updatedAt.Length > 0) details.Add($"Updated {updatedAt}");
        return new VpnServer
        {
            Id = "proxyfreeonly:" + host.ToLowerInvariant(),
            Source = VpnServer.ProxyFreeOnlySource,
            ProfileName = $"{(countryName.Length > 0 ? countryName : "VPN")} #{(ip.Length > 0 ? ip : host)}",
            HostName = host,
            IP = ip,
            CountryLong = countryName,
            CountryShort = countryCode,
            Operator = "ProxyFreeOnly",
            CatalogProtocol = "OpenVPN",
            CatalogDetails = string.Join(" · ", details),
            Transport = "",
            VerificationLabel = "Online",
            Freshness = updatedAt.Length > 0 ? "Updated " + updatedAt : "",
            SiteCheckedAt = updatedAt,
            SuccessRate = upTime.HasValue ? Math.Clamp(upTime.Value, 0, 100) : 0,
            Checks7d = 0,
            ApiPingMs = latency is null ? 0 : (int)Math.Round(latency.Value),
            SpeedMbps = 0,
            OpenVpnRemote = host,
            OpenVpnPort = VpnCatalogConfigResolver.ProxyFreeOnlyOpenVpnPort,
            SupportsOpenVpn = true,
            HasOpenVpnConfig = false,
            LogPolicy = "Not verified",
            Message = "ProxyFreeOnly public VPN list",
            DetailUrl = HomeUrl,
            IsOnline = null,
            LastCheckedUtc = null,
        };
    }

    private static string Text(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static int? IntValue(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number)
            ? number
            : null;

    private static double? ParseMs(string value)
    {
        var match = NumberRegex.Match(value);
        return match.Success && double.TryParse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }
}

/// <summary>Downloads and parses the paginated proxyfreeonly.com free VPN list.</summary>
public sealed class ProxyFreeOnlyService
{
    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.3"));
        return client;
    }

    public async Task<ProxyFreeOnlyFetchResult> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            var firstHtml = await GetPageAsync(1, ct).ConfigureAwait(false);
            var first = ProxyFreeOnlyParser.ParsePage(firstHtml);
            if (first.Servers.Count == 0) return new ProxyFreeOnlyFetchResult([], "ProxyFreeOnly returned no servers.");
            var total = Math.Clamp(first.TotalPages, 1, ProxyFreeOnlyParser.MaxPages);
            var pages = new string?[total];
            pages[0] = firstHtml;
            var failures = new List<string>();
            using var gate = new SemaphoreSlim(4);
            await Task.WhenAll(Enumerable.Range(2, Math.Max(0, total - 1)).Select(async page =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    pages[page - 1] = await GetPageAsync(page, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
                {
                    lock (failures) failures.Add($"page {page}: {ex.Message}");
                }
                finally
                {
                    gate.Release();
                }
            })).ConfigureAwait(false);
            if (failures.Count > 0)
                return new ProxyFreeOnlyFetchResult([], "Could not download ProxyFreeOnly pages: " + string.Join("; ", failures));
            var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
            foreach (var html in pages)
            {
                if (html is null) continue;
                foreach (var server in ProxyFreeOnlyParser.ParsePage(html).Servers) servers[server.Id] = server;
            }
            return servers.Count == 0
                ? new ProxyFreeOnlyFetchResult([], "ProxyFreeOnly returned no servers.")
                : new ProxyFreeOnlyFetchResult(servers.Values.ToList(), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or OperationCanceledException or JsonException)
        {
            return new ProxyFreeOnlyFetchResult([], "Could not download ProxyFreeOnly list: " + ex.Message);
        }
    }

    private static async Task<string> GetPageAsync(int page, CancellationToken ct)
    {
        var url = page <= 1 ? ProxyFreeOnlyParser.HomeUrl : $"{ProxyFreeOnlyParser.HomeUrl}?page={page}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Referrer = new Uri(ProxyFreeOnlyParser.HomeUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }
}
