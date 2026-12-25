using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record VpnConfigResolveResult(string? Config, string? Error);

/// <summary>Downloads OpenVPN configs on demand for PublicVPNList and ProxyFreeOnly catalog entries.</summary>
public sealed class VpnCatalogConfigResolver
{
    public const string PublicVpnListBase = "https://publicvpnlist.com";
    public const string PublicVpnListTokenUrl = "https://publicvpnlist.com/get_token.php";
    public const int ProxyFreeOnlyOpenVpnPort = 443;

    private static readonly string[] VpnGateUrls = [VpnCatalogService.ApiUrl, "https://vpngate.net/api/iphone/"];
    private static readonly Regex RemoteLinePattern = new(@"(?im)^\s*remote\s+\S+(?:\s+\d+)?\s*$", RegexOptions.Compiled);
    private static readonly Regex ProtoLinePattern = new(@"(?im)^\s*proto\s+\S+\s*$", RegexOptions.Compiled);
    private static readonly Regex SafeHostPattern = new(@"^[A-Za-z0-9.:\-\[\]%]+$", RegexOptions.Compiled);
    private static readonly Regex NumericIdPattern = new(@"/(?:server|download)/(\d+)", RegexOptions.Compiled);
    private static readonly HttpClient SharedClient = CreateClient();

    private readonly HttpClient _client;
    private readonly SemaphoreSlim _templateGate = new(1, 1);
    private string? _template;

    public VpnCatalogConfigResolver(HttpClient? client = null) => _client = client ?? SharedClient;

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.5"));
        return client;
    }

    public async Task<VpnConfigResolveResult> ResolveOpenVpnConfigAsync(VpnServer server, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(server.OpenVpnConfig))
            return new VpnConfigResolveResult(server.OpenVpnConfig, null);
        try
        {
            if (server.Source.Equals(VpnServer.ProxyFreeOnlySource, StringComparison.OrdinalIgnoreCase))
                return await FetchProxyFreeOnlyConfigAsync(server, ct).ConfigureAwait(false);
            if (server.Source.Equals(VpnServer.PublicVpnListSource, StringComparison.OrdinalIgnoreCase) ||
                server.Source.Equals(VpnServer.PublicVpnListAllSource, StringComparison.OrdinalIgnoreCase))
                return await FetchPublicVpnListConfigAsync(server, ct).ConfigureAwait(false);
            return new VpnConfigResolveResult(null, "This server list entry has no OpenVPN profile. Refresh the server list.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or OperationCanceledException or JsonException or InvalidOperationException
            or UriFormatException or ArgumentException)
        {
            return new VpnConfigResolveResult(null, "Could not download the OpenVPN config: " + ex.Message);
        }
    }

    public async Task<VpnConfigResolveResult> ResolveProxyConfigAsync(VpnServer server, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(server.ProxyConfig))
            return new VpnConfigResolveResult(server.ProxyConfig, null);
        try
        {
            var detailUrl = string.IsNullOrWhiteSpace(server.DetailUrl)
                ? PublicVpnListBase + "/all-servers/"
                : server.DetailUrl;
            using var detailRequest = new HttpRequestMessage(HttpMethod.Get, detailUrl);
            detailRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
            using var detailResponse = await _client.SendAsync(detailRequest, ct).ConfigureAwait(false);
            detailResponse.EnsureSuccessStatusCode();
            var html = await detailResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var link = VpnProxyConfigParser.ExtractConfigLink(html);
            if (link is null)
                return new VpnConfigResolveResult(null, "PublicVPNList did not show a config download link for this server.");
            using var configRequest = new HttpRequestMessage(HttpMethod.Get, link);
            configRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
            using var configResponse = await _client.SendAsync(configRequest, ct).ConfigureAwait(false);
            configResponse.EnsureSuccessStatusCode();
            var text = await configResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var uri = VpnProxyConfigParser.ExtractProxyUri(text);
            if (uri is null)
                return new VpnConfigResolveResult(null, "PublicVPNList returned no proxy config for this server.");
            return new VpnConfigResolveResult(uri, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or OperationCanceledException or JsonException or InvalidOperationException
            or UriFormatException or ArgumentException)
        {
            return new VpnConfigResolveResult(null, "Could not download the proxy config: " + ex.Message);
        }
    }

    public static string? NumericId(VpnServer server)
    {
        var colon = server.Id.IndexOf(':');
        if (colon >= 0 && colon + 1 < server.Id.Length)
        {
            var suffix = server.Id[(colon + 1)..];
            if (suffix.All(char.IsDigit)) return suffix;
        }
        var match = NumericIdPattern.Match(server.DetailUrl ?? "");
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string BuildProxyFreeOnlyConfig(string template, string host, int port = ProxyFreeOnlyOpenVpnPort)
    {
        var safeHost = host.Trim();
        if (safeHost.Length == 0 || !SafeHostPattern.IsMatch(safeHost))
            throw new ArgumentException("Invalid server host.", nameof(host));
        var body = template.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (body.Length == 0) throw new ArgumentException("Empty OpenVPN template.", nameof(template));
        var remoteLine = $"remote {safeHost} {port}";
        var result = RemoteLinePattern.IsMatch(body)
            ? RemoteLinePattern.Replace(body, remoteLine, 1)
            : remoteLine + "\n" + body;
        result = ProtoLinePattern.IsMatch(result)
            ? ProtoLinePattern.Replace(result, "proto tcp", 1)
            : "proto tcp\n" + result;
        return result.TrimEnd() + "\n";
    }

    private async Task<VpnConfigResolveResult> FetchProxyFreeOnlyConfigAsync(VpnServer server, CancellationToken ct)
    {
        var template = await GetVpnGateTemplateAsync(ct).ConfigureAwait(false);
        if (template is null)
            return new VpnConfigResolveResult(null, "Could not download the VPN Gate OpenVPN template.");
        var config = BuildProxyFreeOnlyConfig(template, server.HostName, ProxyFreeOnlyOpenVpnPort);
        return new VpnConfigResolveResult(config, null);
    }

    private async Task<string?> GetVpnGateTemplateAsync(CancellationToken ct)
    {
        if (_template is not null) return _template;
        await _templateGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_template is not null) return _template;
            foreach (var url in VpnGateUrls)
            {
                try
                {
                    var body = await _client.GetStringAsync(url, ct).ConfigureAwait(false);
                    var template = VpnGateParser.Parse(body)
                        .FirstOrDefault(s => s.HasOpenVpnConfig && s.OpenVpnConfig.Length > 0)
                        ?.OpenVpnConfig;
                    if (template is not null)
                    {
                        _template = template;
                        return template;
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
                {
                    if (ex is OperationCanceledException && ct.IsCancellationRequested) throw;
                }
            }
            return null;
        }
        finally
        {
            _templateGate.Release();
        }
    }

    private async Task<VpnConfigResolveResult> FetchPublicVpnListConfigAsync(VpnServer server, CancellationToken ct)
    {
        var id = NumericId(server);
        if (id is null)
            return new VpnConfigResolveResult(null, "PublicVPNList server ID is missing.");
        var referer = string.IsNullOrWhiteSpace(server.DetailUrl)
            ? $"{PublicVpnListBase}/download/{id}/"
            : server.DetailUrl;
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, PublicVpnListTokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = id }),
        };
        tokenRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        tokenRequest.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
        tokenRequest.Headers.Referrer = new Uri(referer);
        using var tokenResponse = await _client.SendAsync(tokenRequest, ct).ConfigureAwait(false);
        tokenResponse.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        var relative = document.RootElement.TryGetProperty("url", out var urlProperty) &&
                       urlProperty.ValueKind == JsonValueKind.String
            ? urlProperty.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(relative))
            return new VpnConfigResolveResult(null, "PublicVPNList did not return a config download link.");
        var downloadUrl = relative.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                          relative.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? relative
            : new Uri(new Uri(PublicVpnListBase + "/"), relative).ToString();
        using var downloadRequest = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
        downloadRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
        downloadRequest.Headers.Referrer = new Uri(referer);
        using var downloadResponse = await _client.SendAsync(downloadRequest, ct).ConfigureAwait(false);
        downloadResponse.EnsureSuccessStatusCode();
        var config = await downloadResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!config.Contains("remote ", StringComparison.OrdinalIgnoreCase))
            return new VpnConfigResolveResult(null, "PublicVPNList returned an invalid OpenVPN config.");
        return new VpnConfigResolveResult(config, null);
    }
}
