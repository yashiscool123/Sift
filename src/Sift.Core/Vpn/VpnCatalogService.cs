using System.Net.Http.Headers;

namespace Sift.Core.Vpn;

public sealed record VpnCatalogFetchResult(IReadOnlyList<VpnServer> Servers, string? Error);

/// <summary>Fetches the live VPN Gate server catalog (API CSV + protocol support HTML) in parallel.</summary>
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
        var apiTasks = ApiUrls.Select(url => TryGetApiAsync(url, ct)).ToArray();
        await Task.WhenAll(apiTasks).ConfigureAwait(false);
        var html = await htmlTask.ConfigureAwait(false);

        string? csv = null;
        var errors = new List<string>();
        foreach (var task in apiTasks)
        {
            var attempt = task.Result;
            if (attempt.Csv is not null && csv is null)
            {
                csv = attempt.Csv;
                continue;
            }
            if (attempt.Error is not null) errors.Add(attempt.Error);
        }

        var servers = csv is null ? [] : VpnGateParser.Parse(csv, html).ToList();
        if (servers.Count == 0)
            return new VpnCatalogFetchResult([], errors.Count == 0
                ? "VPN Gate returned no servers."
                : "Could not download the VPN Gate list: " + string.Join("; ", errors.Distinct()));
        return new VpnCatalogFetchResult(servers, null);
    }

    private static async Task<(string? Csv, string? Error)> TryGetApiAsync(string url, CancellationToken ct)
    {
        try
        {
            var text = await Client.GetStringAsync(url, ct).ConfigureAwait(false);
            return VpnGateParser.Parse(text).Count == 0
                ? (null, $"{url}: VPN Gate returned no servers.")
                : (text, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return (null, $"{url}: {ex.Message}");
        }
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
