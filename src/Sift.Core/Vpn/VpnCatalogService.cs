using System.Net.Http.Headers;

namespace Sift.Core.Vpn;

public sealed record VpnCatalogFetchResult(IReadOnlyList<VpnServer> Servers, string? Error);

/// <summary>Fetches the live VPN Gate server catalog (API CSV + protocol support HTML).</summary>
public sealed class VpnCatalogService
{
    public const string ApiUrl = "https://www.vpngate.net/api/iphone/";
    public const string ListUrl = "https://www.vpngate.net/en/";
    public static readonly string[] ApiUrls =
    [
        ApiUrl,
        "https://vpngate.net/api/iphone/",
    ];

    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        return client;
    }

    /// <summary>Downloads the live list. Scan state is carried over by <see cref="VpnServerStore.Merge"/>.</summary>
    public async Task<VpnCatalogFetchResult> FetchAsync(CancellationToken ct = default)
    {
        var htmlTask = TryGetStringAsync(ListUrl, TimeSpan.FromSeconds(10), ct);
        string? csv = null;
        Exception? lastError = null;
        foreach (var url in ApiUrls)
        {
            try
            {
                var text = await Client.GetStringAsync(url, ct).ConfigureAwait(false);
                if (VpnGateParser.Parse(text).Count == 0)
                {
                    lastError = new InvalidOperationException("VPN Gate returned no servers.");
                    continue;
                }
                csv = text;
                break;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                lastError = ex;
            }
        }
        var html = await htmlTask.ConfigureAwait(false);
        var servers = csv is null ? [] : VpnGateParser.Parse(csv, html).ToList();
        if (servers.Count == 0)
            return new VpnCatalogFetchResult([],
                lastError is null ? "VPN Gate returned no servers." : "Could not download the VPN Gate list: " + lastError.Message);
        return new VpnCatalogFetchResult(servers, null);
    }

    private static async Task<string?> TryGetStringAsync(string url, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            return await Client.GetStringAsync(url, cts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return null;
        }
    }
}
