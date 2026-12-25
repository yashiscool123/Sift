using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record PublicVpnListFetchResult(IReadOnlyList<VpnServer> Servers, string? Error);

/// <summary>Parses the publicvpnlist.com catalog JSON into VPN server records.</summary>
public static partial class PublicVpnListParser
{
    public const string HomeUrl = "https://publicvpnlist.com/";
    public const string FallbackDataUrl = "https://publicvpnlist.com/local/api/vpn-data.php";

    private static readonly Dictionary<string, string> CountryCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["australia"] = "AU",
        ["bangladesh"] = "BD",
        ["belarus"] = "BY",
        ["belgium"] = "BE",
        ["brazil"] = "BR",
        ["bulgaria"] = "BG",
        ["canada"] = "CA",
        ["costa-rica"] = "CR",
        ["croatia-local-name-hrvatska"] = "HR",
        ["czech-republic"] = "CZ",
        ["ecuador"] = "EC",
        ["egypt"] = "EG",
        ["finland"] = "FI",
        ["france"] = "FR",
        ["georgia"] = "GE",
        ["grenada"] = "GD",
        ["hong-kong"] = "HK",
        ["hungary"] = "HU",
        ["india"] = "IN",
        ["indonesia"] = "ID",
        ["ireland"] = "IE",
        ["italy"] = "IT",
        ["japan"] = "JP",
        ["latvia"] = "LV",
        ["lithuania"] = "LT",
        ["moldova-republic-of"] = "MD",
        ["myanmar"] = "MM",
        ["netherlands"] = "NL",
        ["new-zealand"] = "NZ",
        ["peru"] = "PE",
        ["philippines"] = "PH",
        ["poland"] = "PL",
        ["portugal"] = "PT",
        ["romania"] = "RO",
        ["russia"] = "RU",
        ["singapore"] = "SG",
        ["south-africa"] = "ZA",
        ["south-korea"] = "KR",
        ["spain"] = "ES",
        ["taiwan"] = "TW",
        ["thailand"] = "TH",
        ["uk"] = "GB",
        ["ukraine"] = "UA",
        ["usa"] = "US",
        ["vietnam"] = "VN",
    };

    [GeneratedRegex(@"<script\b[^>]*\bid\s*=\s*[""']vpn-data[""'][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptTagPattern();

    [GeneratedRegex(@"\bdata-src\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex DataSrcPattern();

    public static string? ExtractDataUrl(string html)
    {
        var tag = ScriptTagPattern().Match(html);
        if (!tag.Success) return null;
        var src = DataSrcPattern().Match(tag.Value).Groups[1].Value.Trim();
        if (src.Length == 0) return null;
        if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            src.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return src;
        return new Uri(new Uri(HomeUrl), src).ToString();
    }

    public static string ResolveDataUrl(string html) => ExtractDataUrl(html) ?? FallbackDataUrl;

    public static IReadOnlyList<VpnServer> Parse(string json)
    {
        var servers = new List<VpnServer>();
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return servers;
        foreach (var row in document.RootElement.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object) continue;
            var id = LongValue(row, "id");
            if (id is null or <= 0) continue;
            var host = Text(row, "host");
            if (host.Length == 0) host = Text(row, "ip");
            if (host.Length == 0) continue;
            var port = (int)(LongValue(row, "port") ?? 0);
            if (port < 1 || port > 65535) continue;
            var countrySlug = Text(row, "country");
            var countryName = Text(row, "countryName");
            if (countryName.Length == 0) countryName = countrySlug;
            var source = Text(row, "source");
            if (source.Length == 0) source = "PublicVPNList";
            var speed = DoubleValue(row, "speed")
                        ?? DoubleValue(row, "checkerMeasuredThroughputMbps")
                        ?? 0;
            var latency = DoubleValue(row, "latency")
                          ?? DoubleValue(row, "checkerMeasuredTunnelRttMs")
                          ?? 0;
            var success = DoubleValue(row, "successRate") ?? 0;
            var checkedAt = Text(row, "checkedAt");
            if (checkedAt.Length == 0) checkedAt = Text(row, "measuredAt");
            var detail = Text(row, "detailUrl");
            var detailUrl = detail.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            detail.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? detail
                : detail.Length > 0
                    ? new Uri(new Uri(HomeUrl), detail).ToString()
                    : $"{HomeUrl}server/{id.Value.ToString(CultureInfo.InvariantCulture)}/";
            servers.Add(new VpnServer
            {
                Id = "publicvpnlist:" + id.Value.ToString(CultureInfo.InvariantCulture),
                Source = VpnServer.PublicVpnListSource,
                ProfileName = $"{countryName} #{id.Value.ToString(CultureInfo.InvariantCulture)}",
                HostName = host,
                IP = host,
                CountryLong = countryName,
                CountryShort = CountryCodes.GetValueOrDefault(countrySlug, ""),
                Operator = source,
                ApiPingMs = (int)Math.Round(latency),
                SpeedMbps = speed,
                OpenVpnRemote = host,
                OpenVpnPort = port,
                SupportsOpenVpn = true,
                HasOpenVpnConfig = false,
                LogPolicy = "Not verified",
                Message = Text(row, "verificationLabel"),
                Transport = Text(row, "proto").ToUpperInvariant(),
                VerificationLabel = Text(row, "verificationLabel"),
                Freshness = Text(row, "freshness"),
                SiteCheckedAt = checkedAt,
                SuccessRate = Math.Round(Math.Clamp(success * 100, 0, 100), 1),
                Checks7d = (int)(LongValue(row, "checks7d") ?? 0),
                DetailUrl = detailUrl,
            });
        }
        return servers;
    }

    private static string Text(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static long? LongValue(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out var number)
            ? number
            : null;

    private static double? DoubleValue(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number)
            ? number
            : null;
}

/// <summary>Fetches and parses the live publicvpnlist.com OpenVPN and all-servers catalogs.</summary>
public sealed class PublicVpnListService
{
    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.3"));
        return client;
    }

    public async Task<PublicVpnListFetchResult> FetchAsync(CancellationToken ct = default)
    {
        var jsonTask = FetchOpenVpnAsync(ct);
        var allTask = FetchAllServersAsync(ct);
        await Task.WhenAll(jsonTask, allTask).ConfigureAwait(false);
        var json = jsonTask.Result;
        var all = allTask.Result;
        var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        if (json.Error is not null) errors.Add(json.Error);
        if (all.Error is not null) errors.Add(all.Error);
        foreach (var server in json.Servers) servers[server.Id] = server;
        foreach (var server in all.Servers) servers.TryAdd(server.Id, server);
        if (servers.Count == 0)
        {
            return new PublicVpnListFetchResult([], errors.Count == 0
                ? "PublicVPNList returned no servers."
                : string.Join("; ", errors.Distinct()));
        }
        return new PublicVpnListFetchResult(servers.Values.ToList(), errors.Count == 0 ? null : string.Join("; ", errors.Distinct()));
    }

    private static async Task<PublicVpnListFetchResult> FetchOpenVpnAsync(CancellationToken ct)
    {
        try
        {
            var dataUrl = PublicVpnListParser.FallbackDataUrl;
            try
            {
                var html = await Client.GetStringAsync(PublicVpnListParser.HomeUrl, ct).ConfigureAwait(false);
                dataUrl = PublicVpnListParser.ResolveDataUrl(html);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                // Use the catalog endpoint directly when the homepage cannot be read.
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, dataUrl);
            request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
            request.Headers.Referrer = new Uri(PublicVpnListParser.HomeUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var servers = PublicVpnListParser.Parse(json);
            return servers.Count == 0
                ? new PublicVpnListFetchResult([], "PublicVPNList OpenVPN list returned no servers.")
                : new PublicVpnListFetchResult(servers, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or OperationCanceledException or JsonException)
        {
            return new PublicVpnListFetchResult([], "Could not download the PublicVPNList OpenVPN list: " + ex.Message);
        }
    }

    private static async Task<PublicVpnListFetchResult> FetchAllServersAsync(CancellationToken ct)
    {
        try
        {
            var firstHtml = await GetHtmlAsync(PublicVpnListAllServersParser.AllServersUrl, ct).ConfigureAwait(false);
            var totalPages = PublicVpnListAllServersParser.ExtractTotalPages(firstHtml);
            var pages = new string?[totalPages];
            pages[0] = firstHtml;
            var failures = new List<string>();
            using var gate = new SemaphoreSlim(4);
            await Task.WhenAll(Enumerable.Range(2, Math.Max(0, totalPages - 1)).Select(async page =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    pages[page - 1] = await GetHtmlAsync($"{PublicVpnListAllServersParser.AllServersUrl}?page={page}", ct)
                        .ConfigureAwait(false);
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
                return new PublicVpnListFetchResult([], "Could not download PublicVPNList all-servers pages: " + string.Join("; ", failures));
            var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
            foreach (var html in pages)
            {
                if (html is null) continue;
                foreach (var server in PublicVpnListAllServersParser.Parse(html))
                {
                    if (server.CatalogProtocol.Equals("OpenVPN", StringComparison.OrdinalIgnoreCase)) continue;
                    servers[server.Id] = server;
                }
            }
            return servers.Count == 0
                ? new PublicVpnListFetchResult([], "PublicVPNList all-servers returned no proxy servers.")
                : new PublicVpnListFetchResult(servers.Values.ToList(), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or OperationCanceledException or UriFormatException)
        {
            return new PublicVpnListFetchResult([], "Could not download PublicVPNList all-servers: " + ex.Message);
        }
    }

    private static async Task<string> GetHtmlAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Referrer = new Uri(PublicVpnListParser.HomeUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }
}
