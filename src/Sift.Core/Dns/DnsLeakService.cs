using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Sift.Core.Models;

namespace Sift.Core.Dns;

public sealed class DnsLeakInitResponse
{
    public string Status { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string WsUrl { get; set; } = "";
    public string? WatchWebUrl { get; set; }
    public List<string> ProbeDomains { get; set; } = [];
    public DnsLeakClientInfo? Client { get; set; }
}

public sealed class DnsLeakClientInfo
{
    public string? Ip { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? Region { get; set; }
    public long? Asn { get; set; }
    public string? AsOrg { get; set; }
    public string? Colo { get; set; }
}

public sealed class DnsLeakWsEvent
{
    public string? Proto { get; set; }
    public string? RemoteIp { get; set; }
    public string? Qname { get; set; }
    public string? ClientSubnet { get; set; }
}

public sealed class DnsLeakAnalyzeRequest
{
    public long? ClientAsn { get; set; }
    public List<DnsLeakResolverItem> Resolvers { get; set; } = [];
}

public sealed class DnsLeakResolverItem
{
    public string Ip { get; set; } = "";
    public string? ClientSubnet { get; set; }
}

public sealed class DnsLeakAnalyzeResponse
{
    public string Status { get; set; } = "";
    public string Verdict { get; set; } = "secure";
    public bool IsLeak { get; set; }
    public bool HasEcsLeak { get; set; }
    public string Message { get; set; } = "";
    public DnsLeakClientInfo? Client { get; set; }
    public List<DnsLeakDetectedResolver> Resolvers { get; set; } = [];
    public int DetectedResolverCount { get; set; }
    public string? TestedAt { get; set; }
}

public sealed class DnsLeakDetectedResolver
{
    public string Ip { get; set; } = "";
    public string? Org { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? Ptr { get; set; }
    public string? ClientSubnet { get; set; }
}

public sealed record DnsLeakResult(DnsLeakAnalyzeResponse? Response, string? Error);

/// <summary>Port of Android DnsLeakRepository: starts an edge-dns session, probes through the configured resolver and analyzes the result.</summary>
public static class DnsLeakService
{
    private const string BaseUrl = "https://edge-dns.pwhs.app";
    private static readonly JsonSerializerOptions Lenient = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions Camel = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task<DnsLeakResult> RunAsync(AppSettings settings, Action<string>? onProgress = null, CancellationToken ct = default)
    {
        using var handler = new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(10) };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        try
        {
            onProgress?.Invoke("init");
            var initJson = await http.GetStringAsync(BaseUrl + "/api/dns-leak/init", ct).ConfigureAwait(false);
            var init = JsonSerializer.Deserialize<DnsLeakInitResponse>(initJson, Lenient);
            if (init is null || string.IsNullOrWhiteSpace(init.WsUrl))
                return new DnsLeakResult(null, "The DNS leak service returned an invalid session.");

            onProgress?.Invoke("probing");
            var captured = new ConcurrentDictionary<string, DnsLeakResolverItem>(StringComparer.OrdinalIgnoreCase);
            using var wsCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            wsCts.CancelAfter(TimeSpan.FromSeconds(6));
            try
            {
                using var ws = new ClientWebSocket();
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
                await ws.ConnectAsync(new Uri(init.WsUrl), wsCts.Token).ConfigureAwait(false);
                var receiveTask = ReceiveLoopAsync(ws, captured, wsCts.Token);
                var probeTasks = init.ProbeDomains.Select(domain => ProbeAsync(settings, domain, ct)).ToArray();
                try { await Task.WhenAll(probeTasks).ConfigureAwait(false); }
                catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException or OperationCanceledException or AuthenticationException) { }
                var delay = Task.Delay(TimeSpan.FromSeconds(4), wsCts.Token);
                await Task.WhenAny(receiveTask, delay).ConfigureAwait(false);
                try { wsCts.Cancel(); } catch (ObjectDisposedException) { }
                try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None).ConfigureAwait(false); }
                catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { }
            }
            catch (Exception ex) when (ex is WebSocketException or HttpRequestException or OperationCanceledException or InvalidOperationException or UriFormatException)
            {
                // Android also continues to analyze when the WebSocket cannot connect.
            }

            onProgress?.Invoke("analyzing");
            var request = new DnsLeakAnalyzeRequest
            {
                ClientAsn = init.Client?.Asn,
                Resolvers = captured.Values.ToList(),
            };
            using var content = JsonContent.Create(request, options: Camel);
            using var response = await http.PostAsync(BaseUrl + "/api/dns-leak/analyze", content, ct).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new DnsLeakResult(null, $"The DNS leak service returned HTTP {(int)response.StatusCode}.");
            var analysis = JsonSerializer.Deserialize<DnsLeakAnalyzeResponse>(body, Lenient);
            return analysis is null
                ? new DnsLeakResult(null, "The DNS leak service returned an empty result.")
                : new DnsLeakResult(analysis, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or IOException)
        {
            return new DnsLeakResult(null, "DNS leak test failed: " + ex.Message);
        }
    }

    private static async Task ReceiveLoopAsync(ClientWebSocket ws, ConcurrentDictionary<string, DnsLeakResolverItem> captured, CancellationToken ct)
    {
        var buffer = new byte[8192];
        try
        {
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await ws.ReceiveAsync(buffer, ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);
                if (result.MessageType != WebSocketMessageType.Text) continue;
                var text = Encoding.UTF8.GetString(ms.ToArray());
                var evt = JsonSerializer.Deserialize<DnsLeakWsEvent>(text, Lenient);
                if (!string.IsNullOrWhiteSpace(evt?.RemoteIp))
                {
                    captured[evt.RemoteIp!] = new DnsLeakResolverItem { Ip = evt.RemoteIp!, ClientSubnet = evt.ClientSubnet };
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or JsonException)
        {
            // The capture window closes when the timeout token cancels the socket.
        }
    }

    private static async Task ProbeAsync(AppSettings settings, string domain, CancellationToken ct)
    {
        var provider = DnsProviderCatalog.Get(settings.DnsProviderId);
        var isCustom = provider.Id == "custom";
        var protocol = Engine.EngineOptions.NormalizeProtocol(
            isCustom || provider.ProtocolArg == "PLAIN" ? settings.DnsProtocol : provider.ProtocolArg,
            isCustom ? settings.DohUrl : provider.DohUrl);
        var upstream = isCustom ? settings.CustomDnsAddress : provider.Address;
        if (string.IsNullOrWhiteSpace(upstream) || upstream == "0.0.0.0" ||
            string.Equals(provider.Id, "system", StringComparison.OrdinalIgnoreCase))
        {
            upstream = SystemIntegration.SystemDnsResolver.Resolve().Primary;
        }
        var dohUrl = isCustom ? settings.DohUrl : provider.DohUrl;
        try
        {
            if (protocol is "DOH" or "ODOH" or "DOH3")
            {
                var url = dohUrl;
                if (url.StartsWith("h3://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[5..];
                if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    await QueryDohAsync(url, domain, ct).ConfigureAwait(false);
                    return;
                }
            }
            if (protocol is "DOT" or "DOQ")
            {
                await QueryDotAsync(upstream, domain, 853, ct).ConfigureAwait(false);
                return;
            }
            await QueryUdpAsync(upstream, domain, 53, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException or AuthenticationException or OperationCanceledException or ArgumentException)
        {
            // Probe failures do not stop the leak test; the service reports what it captured.
        }
    }

    private static async Task QueryUdpAsync(string server, string domain, int defaultPort, CancellationToken ct)
    {
        var (host, port) = ParseHostAndPort(server, defaultPort);
        var packet = DnsPinger.BuildQuery(domain, (ushort)Random.Shared.Next(1, ushort.MaxValue));
        using var udp = new UdpClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(3));
        await udp.SendAsync(packet, new IPEndPoint(IPAddress.Parse(await ResolveIpAsync(host, cts.Token).ConfigureAwait(false)), port), cts.Token).ConfigureAwait(false);
        await udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
    }

    private static async Task QueryDohAsync(string url, string domain, CancellationToken ct)
    {
        using var handler = new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(4) };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(4) };
        var packet = DnsPinger.BuildQuery(domain, (ushort)Random.Shared.Next(1, ushort.MaxValue));
        using var content = new ByteArrayContent(packet);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/dns-message");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Accept.ParseAdd("application/dns-message");
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        _ = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    private static async Task QueryDotAsync(string server, string domain, int defaultPort, CancellationToken ct)
    {
        var cleaned = server.Replace("tls://", "", StringComparison.OrdinalIgnoreCase)
            .Replace("quic://", "", StringComparison.OrdinalIgnoreCase);
        var (host, port) = ParseHostAndPort(cleaned, defaultPort);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(4));
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
        using var ssl = new SslStream(tcp.GetStream(), false);
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = host,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        }, cts.Token).ConfigureAwait(false);
        var packet = DnsPinger.BuildQuery(domain, (ushort)Random.Shared.Next(1, ushort.MaxValue));
        var framed = new byte[packet.Length + 2];
        framed[0] = (byte)(packet.Length >> 8);
        framed[1] = (byte)(packet.Length & 0xFF);
        Buffer.BlockCopy(packet, 0, framed, 2, packet.Length);
        await ssl.WriteAsync(framed, cts.Token).ConfigureAwait(false);
        await ssl.FlushAsync(cts.Token).ConfigureAwait(false);
        var lengthBytes = new byte[2];
        await ssl.ReadExactlyAsync(lengthBytes, cts.Token).ConfigureAwait(false);
        var length = (lengthBytes[0] << 8) | lengthBytes[1];
        if (length is > 0 and <= 65535)
        {
            var reply = new byte[length];
            await ssl.ReadExactlyAsync(reply, cts.Token).ConfigureAwait(false);
        }
    }

    private static async Task<string> ResolveIpAsync(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out var ip)) return ip.ToString();
        var addresses = await System.Net.Dns.GetHostAddressesAsync(host, ct).ConfigureAwait(false);
        return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString()
            ?? addresses.First().ToString();
    }

    private static (string Host, int Port) ParseHostAndPort(string raw, int defaultPort)
    {
        var cleaned = raw.Trim();
        var slash = cleaned.IndexOf('/');
        if (slash >= 0) cleaned = cleaned[..slash];
        if (cleaned.StartsWith('['))
        {
            var end = cleaned.IndexOf(']');
            if (end > 0)
            {
                var host = cleaned[1..end];
                var rest = cleaned[(end + 1)..];
                if (rest.StartsWith(':') && int.TryParse(rest[1..], out var p)) return (host, p);
                return (host, defaultPort);
            }
        }
        if (cleaned.Count(c => c == ':') == 1)
        {
            var idx = cleaned.IndexOf(':');
            var host = cleaned[..idx];
            if (int.TryParse(cleaned[(idx + 1)..], out var p)) return (host, p);
            return (host, defaultPort);
        }
        return (cleaned, defaultPort);
    }
}
