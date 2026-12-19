using System.Net.Http.Headers;

namespace Sift.Core.Vpn;

public sealed record VpnCatalogFetchResult(IReadOnlyList<VpnServer> Servers, string? Error);

/// <summary>Fetches the live VPN Gate server catalog (API CSV + protocol support HTML).</summary>
public sealed class VpnCatalogService
{
    public const string ApiUrl = "https://www.vpngate.net/api/iphone/";
    public const string ListUrl = "https://www.vpngate.net/en/";

    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        return client;
    }

    /// <summary>Downloads the live list and keeps scan results from the previous list by server IP.</summary>
    public async Task<VpnCatalogFetchResult> FetchAsync(IReadOnlyList<VpnServer> previous, CancellationToken ct = default)
    {
        try
        {
            var csvTask = Client.GetStringAsync(ApiUrl, ct);
            var htmlTask = TryGetStringAsync(ListUrl, ct);
            var csv = await csvTask.ConfigureAwait(false);
            var html = await htmlTask.ConfigureAwait(false);
            var servers = VpnGateParser.Parse(csv, html);
            if (servers.Count == 0)
                return new VpnCatalogFetchResult([], "VPN Gate returned no servers.");

            var old = previous.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            foreach (var server in servers)
            {
                if (!old.TryGetValue(server.Id, out var cached)) continue;
                if (cached.IP == server.IP && cached.LastCheckedUtc is not null)
                {
                    server.IsOnline = cached.IsOnline;
                    server.LatencyMs = cached.LatencyMs;
                    server.ScanNote = cached.ScanNote;
                    server.LastCheckedUtc = cached.LastCheckedUtc;
                }
            }
            return new VpnCatalogFetchResult(servers, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return new VpnCatalogFetchResult([], "Could not download the VPN Gate list: " + ex.Message);
        }
    }

    private static async Task<string?> TryGetStringAsync(string url, CancellationToken ct)
    {
        try
        {
            return await Client.GetStringAsync(url, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return null;
        }
    }
}
