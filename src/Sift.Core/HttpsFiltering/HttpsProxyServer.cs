using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using Sift.Core.Browser;
using Sift.Core.Rules;

namespace Sift.Core.HttpsFiltering;

/// <summary>Local HTTP/HTTPS filtering proxy. HTTPS connections are re-terminated with a local leaf certificate and filtered by URL.</summary>
public sealed class HttpsProxyServer : IDisposable
{
    private static readonly HttpClient ForwardClient = CreateClient();
    private readonly TcpListener _listener;
    private readonly CertificateAuthority _ca;
    private readonly Func<BrowserRequestFilter> _filterProvider;
    private readonly Action<string>? _log;
    private readonly Func<IReadOnlyList<string>>? _skippedProvider;
    private readonly CancellationTokenSource _cts = new();
    private int _blockedCount;
    private int _requestCount;
    private bool _disposed;

    public HttpsProxyServer(int port, CertificateAuthority ca, Func<BrowserRequestFilter> filterProvider, Action<string>? log = null,
        Func<IReadOnlyList<string>>? skippedProvider = null)
    {
        _ca = ca;
        _filterProvider = filterProvider;
        _log = log;
        _skippedProvider = skippedProvider;
        _listener = new TcpListener(IPAddress.Loopback, port);
    }

    private bool IsSkipped(string host)
    {
        var h = DomainRuleMatcher.NormalizeHost(host);
        if (h.Length == 0 || _skippedProvider is null) return false;
        foreach (var raw in _skippedProvider())
        {
            var skipped = DomainRuleMatcher.NormalizeHost(raw);
            if (skipped.Length == 0) continue;
            if (h.Equals(skipped, StringComparison.OrdinalIgnoreCase) || h.EndsWith("." + skipped, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public int BlockedCount => Volatile.Read(ref _blockedCount);
    public int RequestCount => Volatile.Read(ref _requestCount);
    public bool IsRunning { get; private set; }

    public void Start()
    {
        _listener.Start();
        IsRunning = true;
        _ = Task.Run(AcceptLoopAsync);
    }

    public void Stop()
    {
        if (!IsRunning) return;
        IsRunning = false;
        _cts.Cancel();
        try { _listener.Stop(); } catch (SocketException) { }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                if (_cts.IsCancellationRequested) break;
                continue;
            }
            _ = Task.Run(() => HandleClientAsync(client));
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 30000;
                client.SendTimeout = 30000;
                using var stream = client.GetStream();
                var reader = new ProxyReader(stream);
                var head = await reader.ReadHeadAsync(_cts.Token).ConfigureAwait(false);
                if (head is null) return;
                if (head.Method.Equals("CONNECT", StringComparison.OrdinalIgnoreCase))
                {
                    await HandleConnectAsync(stream, reader, head, _cts.Token).ConfigureAwait(false);
                }
                else
                {
                    await HandleHttpAsync(stream, reader, head, null, _cts.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or AuthenticationException or OperationCanceledException or ObjectDisposedException)
            {
                _log?.Invoke("proxy connection error: " + ex.Message);
            }
        }
    }

    private async Task HandleConnectAsync(NetworkStream client, ProxyReader reader, ProxyHead head, CancellationToken ct)
    {
        var target = head.Target;
        var host = target;
        var port = 443;
        var colon = target.LastIndexOf(':');
        if (colon > 0)
        {
            host = target[..colon];
            if (int.TryParse(target[(colon + 1)..], out var parsed) && parsed is > 0 and <= 65535) port = parsed;
        }
        if (string.IsNullOrWhiteSpace(host)) return;
        if (IsSkipped(host))
        {
            _log?.Invoke("passthrough (skipped) " + host);
            await TunnelAsync(client, host, port, ct).ConfigureAwait(false);
            return;
        }
        var filter = _filterProvider();
        Uri? targetUri = Uri.TryCreate("https://" + host + "/", UriKind.Absolute, out var parsedUri) ? parsedUri : null;
        if (targetUri is not null && filter.IsBlocked(targetUri, out var reason))
        {
            Interlocked.Increment(ref _blockedCount);
            _log?.Invoke("blocked " + targetUri + " (" + reason + ")");
            await WriteSimpleAsync(client, 403, "Blocked by Sift", "This domain is blocked by Sift HTTPS filtering.", ct).ConfigureAwait(false);
            return;
        }
        await client.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\nProxy-Agent: Sift\r\n\r\n"), ct).ConfigureAwait(false);
        var leaf = _ca.GetLeafCertificate(host);
        using var tls = new SslStream(client, leaveInnerStreamOpen: true);
        await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
        {
            ServerCertificate = leaf,
            ClientCertificateRequired = false,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            CertificateRevocationCheckMode = System.Security.Cryptography.X509Certificates.X509RevocationMode.NoCheck,
        }, ct).ConfigureAwait(false);
        var inner = new ProxyReader(tls);
        var innerHead = await inner.ReadHeadAsync(ct).ConfigureAwait(false);
        if (innerHead is null) return;
        await HandleHttpAsync(tls, inner, innerHead, "https://" + host, ct).ConfigureAwait(false);
    }

    private async Task HandleHttpAsync(Stream client, ProxyReader reader, ProxyHead head, string? httpsPrefix, CancellationToken ct)
    {
        Interlocked.Increment(ref _requestCount);
        string url;
        if (httpsPrefix is not null)
        {
            var path = head.Target.StartsWith('/') ? head.Target : "/" + head.Target;
            url = httpsPrefix + path;
        }
        else if (head.Target.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            url = head.Target;
        }
        else
        {
            var hostHeader = head.Header("Host") ?? "localhost";
            url = "http://" + hostHeader + (head.Target.StartsWith('/') ? head.Target : "/" + head.Target);
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            await WriteSimpleAsync(client, 400, "Bad Request", "Sift proxy could not read this request.", ct).ConfigureAwait(false);
            return;
        }
        var skipped = IsSkipped(uri.Host);
        if (!skipped && _filterProvider().IsBlocked(uri, out var reason))
        {
            Interlocked.Increment(ref _blockedCount);
            _log?.Invoke("blocked " + uri + " (" + reason + ")");
            await WriteSimpleAsync(client, 403, "Blocked by Sift", "Blocked by Sift HTTPS filtering.", ct).ConfigureAwait(false);
            return;
        }
        if (skipped) _log?.Invoke("passthrough (skipped) " + uri);
        var body = head.ContentLength > 0 ? await reader.ReadBodyAsync(head.ContentLength, ct).ConfigureAwait(false) : [];
        using var request = new HttpRequestMessage(new HttpMethod(head.Method), uri);
        foreach (var (name, value) in head.Headers)
        {
            if (IsHopByHop(name) || name.Equals("Host", StringComparison.OrdinalIgnoreCase) || name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
            request.Headers.TryAddWithoutValidation(name, value);
        }
        if (body.Length > 0 || head.Method is "POST" or "PUT" or "PATCH") request.Content = new ByteArrayContent(body);
        using var response = await ForwardClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        var responseBody = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append((int)response.StatusCode).Append(' ').Append(response.ReasonPhrase).Append("\r\n");
        foreach (var header in response.Headers.Concat(response.Content.Headers))
        {
            if (header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var value in header.Value) builder.Append(header.Key).Append(": ").Append(value).Append("\r\n");
        }
        builder.Append("Content-Length: ").Append(responseBody.Length).Append("\r\nConnection: close\r\n\r\n");
        await client.WriteAsync(Encoding.ASCII.GetBytes(builder.ToString()), ct).ConfigureAwait(false);
        if (responseBody.Length > 0) await client.WriteAsync(responseBody, ct).ConfigureAwait(false);
        await client.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task TunnelAsync(NetworkStream client, string host, int port, CancellationToken ct)
    {
        using var upstream = new TcpClient();
        try
        {
            await upstream.ConnectAsync(host, port, ct).ConfigureAwait(false);
            await client.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\nProxy-Agent: Sift\r\n\r\n"), ct).ConfigureAwait(false);
            using var upstreamStream = upstream.GetStream();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var up = client.CopyToAsync(upstreamStream, cts.Token);
            var down = upstreamStream.CopyToAsync(client, cts.Token);
            await Task.WhenAny(up, down).ConfigureAwait(false);
            cts.Cancel();
            try { await Task.WhenAll(up, down).ConfigureAwait(false); }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException or ObjectDisposedException) { }
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException or ObjectDisposedException)
        {
            try { await WriteSimpleAsync(client, 502, "Bad Gateway", "Sift proxy could not reach this skipped domain.", ct).ConfigureAwait(false); }
            catch (Exception inner) when (inner is IOException or SocketException or ObjectDisposedException) { }
        }
    }

    private static bool IsHopByHop(string name) =>
        name.Equals("Proxy-Connection", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("TE", StringComparison.OrdinalIgnoreCase);

    private static async Task WriteSimpleAsync(Stream stream, int code, string reason, string message, CancellationToken ct)
    {
        var body = $"<!doctype html><html><head><title>{reason}</title></head><body><h1>{reason}</h1><p>{message}</p><p>Sift local HTTPS filter</p></body></html>";
        var bytes = Encoding.UTF8.GetBytes(body);
        var headers = $"HTTP/1.1 {code} {reason}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), ct).ConfigureAwait(false);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _cts.Dispose();
    }

    private sealed class ProxyHead
    {
        public string Method { get; init; } = "";
        public string Target { get; init; } = "";
        public List<(string Name, string Value)> Headers { get; init; } = [];
        public int ContentLength { get; init; }
        public string? Header(string name) =>
            Headers.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private sealed class ProxyReader
    {
        private readonly Stream _stream;
        private readonly byte[] _buffer = new byte[8192];
        private int _start;
        private int _end;

        public ProxyReader(Stream stream) => _stream = stream;

        public async Task<ProxyHead?> ReadHeadAsync(CancellationToken ct)
        {
            var requestLine = await ReadLineAsync(ct).ConfigureAwait(false);
            if (requestLine is null) return null;
            var parts = requestLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return null;
            var headers = new List<(string, string)>();
            var contentLength = 0;
            while (true)
            {
                var line = await ReadLineAsync(ct).ConfigureAwait(false);
                if (line is null || line.Length == 0) break;
                var idx = line.IndexOf(':');
                if (idx <= 0) continue;
                var name = line[..idx].Trim();
                var value = line[(idx + 1)..].Trim();
                headers.Add((name, value));
                if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) int.TryParse(value, out contentLength);
            }
            return new ProxyHead { Method = parts[0], Target = parts[1], Headers = headers, ContentLength = contentLength };
        }

        public async Task<byte[]> ReadBodyAsync(int length, CancellationToken ct)
        {
            var result = new byte[length];
            var offset = 0;
            var buffered = _end - _start;
            if (buffered > 0)
            {
                var take = Math.Min(buffered, length);
                Array.Copy(_buffer, _start, result, 0, take);
                _start += take;
                offset += take;
            }
            while (offset < length)
            {
                var read = await _stream.ReadAsync(result.AsMemory(offset, length - offset), ct).ConfigureAwait(false);
                if (read <= 0) break;
                offset += read;
            }
            return offset == length ? result : result[..offset];
        }

        private async Task<string?> ReadLineAsync(CancellationToken ct)
        {
            var line = new List<byte>(128);
            while (true)
            {
                if (_start >= _end)
                {
                    _start = 0;
                    _end = await _stream.ReadAsync(_buffer, ct).ConfigureAwait(false);
                    if (_end <= 0) return null;
                }
                while (_start < _end)
                {
                    var b = _buffer[_start++];
                    if (b == (byte)'\n')
                    {
                        if (line.Count > 0 && line[^1] == (byte)'\r') line.RemoveAt(line.Count - 1);
                        return Encoding.ASCII.GetString(line.ToArray());
                    }
                    line.Add(b);
                    if (line.Count > 64 * 1024) return null;
                }
            }
        }
    }
}
