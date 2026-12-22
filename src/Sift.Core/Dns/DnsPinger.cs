using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;

namespace Sift.Core.Dns;

public sealed record DnsPingResult(DnsProvider Provider, int? LatencyMs)
{
    public string Line => LatencyMs is { } ms ? $"{Provider.Name}: {ms} ms" : $"{Provider.Name}: no reply";
}

/// <summary>Measures real DNS reply time over plain UDP, DoH or DoT depending on the provider.</summary>
public static class DnsPinger
{
    private const int DnsPort = 53;
    private const int DotPort = 853;

    public static async Task<int?> MeasureAsync(string address, int timeoutMs = 1500, int port = DnsPort, CancellationToken ct = default)
    {
        if (!IPAddress.TryParse(address, out var ip)) return null;
        if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return null;
        if (port is < 1 or > 65535) return null;

        using var udp = new UdpClient(ip.AddressFamily);
        var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
        byte[] query;
        try
        {
            query = BuildQuery("example.com", id);
        }
        catch (ArgumentException)
        {
            return null;
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await udp.SendAsync(query.AsMemory(), new IPEndPoint(ip, port), ct).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(timeoutMs);
            var reply = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            if (!IsValidDnsReply(reply.Buffer, id)) return null;
            return (int)stopwatch.ElapsedMilliseconds;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    public static async Task<int?> MeasureProviderAsync(DnsProvider provider, int timeoutMs = 1500, CancellationToken ct = default)
    {
        if (provider.Id == "system" || provider.Id == "custom") return null;
        var protocol = provider.ProtocolArg;
        return protocol switch
        {
            "DOH" or "DOH3" or "ODOH" when provider.SupportsDoh => await MeasureDohAsync(provider.DohUrl, timeoutMs, ct).ConfigureAwait(false),
            "DOT" => await MeasureDotAsync(provider, timeoutMs, ct).ConfigureAwait(false),
            "DOQ" when provider.DohUrl.Length > 0 => await MeasureDotAsync(provider, timeoutMs, ct).ConfigureAwait(false),
            _ => await MeasureAsync(provider.Address, timeoutMs, DnsPort, ct).ConfigureAwait(false),
        };
    }

    private static async Task<int?> MeasureDohAsync(string url, int timeoutMs, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
        byte[] query;
        try { query = BuildQuery("example.com", id); }
        catch (ArgumentException) { return null; }
        using var handler = new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromMilliseconds(timeoutMs) };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(timeoutMs) };
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var content = new ByteArrayContent(query);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/dns-message");
            using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = content };
            request.Headers.Accept.ParseAdd("application/dns-message");
            using var response = await http.SendAsync(request, cts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            var body = await response.Content.ReadAsByteArrayAsync(cts.Token).ConfigureAwait(false);
            return IsValidDnsReply(body, id) ? (int)stopwatch.ElapsedMilliseconds : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    private static async Task<int?> MeasureDotAsync(DnsProvider provider, int timeoutMs, CancellationToken ct)
    {
        var server = provider.Address;
        var target = server;
        var rawUrl = provider.DohUrl;
        if (rawUrl.Length > 0)
        {
            var cleaned = rawUrl.Replace("quic://", "", StringComparison.OrdinalIgnoreCase)
                .Replace("tls://", "", StringComparison.OrdinalIgnoreCase)
                .Replace("https://", "", StringComparison.OrdinalIgnoreCase)
                .Replace("h3://", "", StringComparison.OrdinalIgnoreCase);
            var slash = cleaned.IndexOf('/');
            if (slash >= 0) cleaned = cleaned[..slash];
            if (cleaned.Length > 0) target = cleaned;
        }
        var colon = target.LastIndexOf(':');
        if (colon > 0 && !target.EndsWith("]", StringComparison.Ordinal)) target = target[..colon];
        var host = target.Trim('[', ']');
        if (host.Length == 0) host = server;
        var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
        byte[] query;
        try { query = BuildQuery("example.com", id); }
        catch (ArgumentException) { return null; }
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, DotPort, cts.Token).ConfigureAwait(false);
            using var ssl = new SslStream(tcp.GetStream(), false);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            }, cts.Token).ConfigureAwait(false);
            var framed = new byte[query.Length + 2];
            framed[0] = (byte)(query.Length >> 8);
            framed[1] = (byte)(query.Length & 0xFF);
            Buffer.BlockCopy(query, 0, framed, 2, query.Length);
            await ssl.WriteAsync(framed, cts.Token).ConfigureAwait(false);
            await ssl.FlushAsync(cts.Token).ConfigureAwait(false);
            var lengthBytes = new byte[2];
            await ssl.ReadExactlyAsync(lengthBytes, cts.Token).ConfigureAwait(false);
            var length = (lengthBytes[0] << 8) | lengthBytes[1];
            if (length is < 12 or > 65535) return null;
            var reply = new byte[length];
            await ssl.ReadExactlyAsync(reply, cts.Token).ConfigureAwait(false);
            return IsValidDnsReply(reply, id) ? (int)stopwatch.ElapsedMilliseconds : null;
        }
        catch (Exception ex) when (ex is IOException or SocketException or AuthenticationException or OperationCanceledException or ObjectDisposedException or ArgumentException)
        {
            return null;
        }
    }

    public static async Task<IReadOnlyList<DnsPingResult>> PingAllAsync(
        IEnumerable<DnsProvider> providers, int timeoutMs = 1500, CancellationToken ct = default,
        IProgress<int>? progress = null, Action<DnsPingResult>? onResult = null)
    {
        var targets = providers.Where(p => p.Id != "system" && p.Id != "custom" && p.Address.Length > 0).ToList();
        var results = new DnsPingResult[targets.Count];
        var done = 0;
        using var gate = new SemaphoreSlim(8);
        var tasks = targets.Select(async (p, index) =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var result = new DnsPingResult(p, await MeasureProviderAsync(p, timeoutMs, ct).ConfigureAwait(false));
                results[index] = result;
                onResult?.Invoke(result);
            }
            finally
            {
                gate.Release();
                progress?.Report(Interlocked.Increment(ref done));
            }
        });
        await Task.WhenAll(tasks).ConfigureAwait(false);
        return results;
    }

    public static DnsPingResult? Fastest(IEnumerable<DnsPingResult> results) =>
        results.Where(r => r.LatencyMs is not null).OrderBy(r => r.LatencyMs).FirstOrDefault();

    internal static bool IsValidDnsReply(byte[] buffer, ushort id)
    {
        if (buffer.Length < 12) return false;
        var replyId = (ushort)((buffer[0] << 8) | buffer[1]);
        return replyId == id && (buffer[2] & 0x80) != 0;
    }

    internal static byte[] BuildQuery(string domain, ushort id)
    {
        var bytes = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            var bytesLabel = Encoding.ASCII.GetBytes(label);
            if (bytesLabel.Length is 0 or > 63) throw new ArgumentException("Invalid DNS name.", nameof(domain));
            bytes.Add((byte)bytesLabel.Length);
            bytes.AddRange(bytesLabel);
        }
        bytes.Add(0);
        bytes.AddRange([0, 1, 0, 1]);
        return bytes.ToArray();
    }
}
