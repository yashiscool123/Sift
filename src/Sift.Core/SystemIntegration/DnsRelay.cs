using System.Net;
using System.Net.Sockets;

namespace Sift.Core.SystemIntegration;

/// <summary>Forwards local DNS over UDP and TCP on one address/port to the loopback filter engine.</summary>
public sealed class DnsRelay : IAsyncDisposable
{
    private readonly IPAddress _listenAddress;
    private readonly int _listenPort;
    private readonly int _upstreamPort;
    private readonly object _gate = new();
    private UdpClient? _udp;
    private TcpListener? _tcp;
    private CancellationTokenSource? _cts;
    private Task? _udpLoop;
    private Task? _tcpLoop;

    public DnsRelay(IPAddress listenAddress, int listenPort, int upstreamPort)
    {
        _listenAddress = listenAddress;
        _listenPort = listenPort;
        _upstreamPort = upstreamPort;
    }

    public bool IsRunning
    {
        get { lock (_gate) return _cts is not null && !_cts.IsCancellationRequested; }
    }

    public int ListenPort => _listenPort;

    public Task StartAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_cts is not null) return Task.CompletedTask;
        }

        UdpClient udp;
        TcpListener tcp;
        try
        {
            udp = new UdpClient(new IPEndPoint(_listenAddress, _listenPort));
            tcp = new TcpListener(_listenAddress, _listenPort);
            tcp.Start();
        }
        catch (SocketException ex)
        {
            throw new InvalidOperationException($"Could not listen on {_listenAddress}:{_listenPort}: {ex.Message}", ex);
        }

        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_gate)
        {
            _udp = udp;
            _tcp = tcp;
            _cts = cts;
            _udpLoop = Task.Run(() => UdpLoopAsync(udp, cts.Token));
            _tcpLoop = Task.Run(() => TcpLoopAsync(tcp, cts.Token));
        }
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? cts;
        UdpClient? udp;
        TcpListener? tcp;
        Task? udpLoop;
        Task? tcpLoop;
        lock (_gate)
        {
            cts = _cts;
            udp = _udp;
            tcp = _tcp;
            udpLoop = _udpLoop;
            tcpLoop = _tcpLoop;
            _cts = null;
            _udp = null;
            _tcp = null;
            _udpLoop = null;
            _tcpLoop = null;
        }
        if (cts is null) return;

        cts.Cancel();
        try { udp?.Close(); } catch (Exception) { }
        try { tcp?.Stop(); } catch (Exception) { }
        udp?.Dispose();
        if (udpLoop is not null || tcpLoop is not null)
        {
            try
            {
                await Task.WhenAll(udpLoop ?? Task.CompletedTask, tcpLoop ?? Task.CompletedTask)
                    .WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) { }
        }
        cts.Dispose();
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private async Task UdpLoopAsync(UdpClient listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult received;
            try
            {
                received = await listener.ReceiveAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                break;
            }
            _ = Task.Run(() => ForwardUdpAsync(listener, received, ct), CancellationToken.None);
        }
    }

    private async Task ForwardUdpAsync(UdpClient listener, UdpReceiveResult received, CancellationToken ct)
    {
        using var upstream = new UdpClient(AddressFamily.InterNetwork);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await upstream.SendAsync(received.Buffer.AsMemory(),
                new IPEndPoint(IPAddress.Loopback, _upstreamPort), timeout.Token).ConfigureAwait(false);
            var reply = await upstream.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            await listener.SendAsync(reply.Buffer.AsMemory(), received.RemoteEndPoint, timeout.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The client retries or falls back to another resolver; one dropped datagram must not stop the relay.
        }
    }

    private async Task TcpLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                break;
            }
            _ = Task.Run(() => ForwardTcpAsync(client, ct), CancellationToken.None);
        }
    }

    private async Task ForwardTcpAsync(TcpClient client, CancellationToken ct)
    {
        using var local = client;
        using var upstream = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await upstream.ConnectAsync(IPAddress.Loopback, _upstreamPort, timeout.Token).ConfigureAwait(false);
            using var localStream = local.GetStream();
            using var upstreamStream = upstream.GetStream();
            var up = localStream.CopyToAsync(upstreamStream, timeout.Token);
            var down = upstreamStream.CopyToAsync(localStream, timeout.Token);
            await Task.WhenAny(up, down).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        {
            // Connection closed or timed out; the relay keeps serving other clients.
        }
    }
}
