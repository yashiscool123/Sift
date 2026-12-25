using System.Net;

namespace Sift.Core.Vpn;

public sealed record VpnProbeResult(bool Success, string Ip, string? Error);

/// <summary>Checks real internet access and returns the public egress IP seen by external services.</summary>
public static class VpnInternetProbe
{
    private static readonly string[] Endpoints =
    [
        "https://api.ipify.org",
        "https://ipv4.icanhazip.com",
        "https://ifconfig.me/ip",
    ];

    /// <summary>Uses a fresh connection each time so the result is not cached from before a tunnel change.</summary>
    public static async Task<VpnProbeResult> ProbeAsync(int timeoutMs = 10000, CancellationToken ct = default, int? localProxyPort = null)
    {
        string? lastError = null;
        using var handler = new SocketsHttpHandler
        {
            UseProxy = localProxyPort is not null,
            Proxy = localProxyPort is { } port
                ? new WebProxy($"http://127.0.0.1:{port}") { BypassProxyOnLocal = false }
                : null,
            PooledConnectionLifetime = TimeSpan.Zero,
            ConnectTimeout = TimeSpan.FromMilliseconds(timeoutMs),
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(timeoutMs) };
        foreach (var url in Endpoints)
        {
            try
            {
                var body = await client.GetStringAsync(url, ct).ConfigureAwait(false);
                var ip = NormalizeIp(body);
                if (ip is not null) return new VpnProbeResult(true, ip, null);
                lastError = "Unexpected reply from " + new Uri(url).Host;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                lastError = ex.Message;
            }
        }
        return new VpnProbeResult(false, "", lastError ?? "No internet reply");
    }

    /// <summary>Accepts only a plain IPv4 or IPv6 address in the reply body.</summary>
    public static string? NormalizeIp(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        var text = body.Trim();
        return IPAddress.TryParse(text, out var ip) ? ip.ToString() : null;
    }
}
