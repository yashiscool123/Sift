using System.Net;
using System.Net.Sockets;
using System.Text;
using Sift.Core.SystemIntegration;

namespace Sift.Core.Tests;

public class LocalDnsRelayTests
{
    [Fact]
    public async Task Relay_ForwardsUdpAndTcpToLoopbackUpstream()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var upstreamTcp = new TcpListener(IPAddress.Loopback, 0);
        upstreamTcp.Start();
        var upstreamPort = ((IPEndPoint)upstreamTcp.LocalEndpoint).Port;
        using var upstreamUdp = new UdpClient(new IPEndPoint(IPAddress.Loopback, upstreamPort));
        var tcpEcho = Task.Run(async () =>
        {
            using var client = await upstreamTcp.AcceptTcpClientAsync(timeout.Token);
            var buffer = new byte[64];
            var read = await client.GetStream().ReadAsync(buffer, timeout.Token);
            await client.GetStream().WriteAsync(buffer.AsMemory(0, read), timeout.Token);
        }, timeout.Token);
        var udpEcho = Task.Run(async () =>
        {
            var received = await upstreamUdp.ReceiveAsync(timeout.Token);
            await upstreamUdp.SendAsync(received.Buffer, received.Buffer.Length, received.RemoteEndPoint);
        }, timeout.Token);

        var listenPort = FreePort();
        await using var relay = new DnsRelay(IPAddress.Loopback, listenPort, upstreamPort);
        await relay.StartAsync(timeout.Token);
        try
        {
            using var client = new UdpClient(AddressFamily.InterNetwork);
            var probe = Encoding.ASCII.GetBytes("sift-udp");
            await client.SendAsync(probe, probe.Length, new IPEndPoint(IPAddress.Loopback, listenPort));
            var udpReply = await client.ReceiveAsync(timeout.Token);
            Assert.Equal("sift-udp", Encoding.ASCII.GetString(udpReply.Buffer));

            using var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.Loopback, listenPort, timeout.Token);
            var tcpProbe = Encoding.ASCII.GetBytes("sift-tcp");
            await tcp.GetStream().WriteAsync(tcpProbe, timeout.Token);
            var tcpBuffer = new byte[tcpProbe.Length];
            var read = await tcp.GetStream().ReadAsync(tcpBuffer, timeout.Token);
            Assert.Equal("sift-tcp", Encoding.ASCII.GetString(tcpBuffer, 0, read));
            await Task.WhenAll(tcpEcho, udpEcho);
        }
        finally
        {
            await relay.StopAsync();
            upstreamUdp.Close();
            upstreamTcp.Stop();
        }
    }

    [Fact]
    public async Task Relay_ForwardsIPv6LoopbackToIPv4LoopbackUpstream()
    {
        if (!Socket.OSSupportsIPv6) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var upstreamTcp = new TcpListener(IPAddress.Loopback, 0);
        upstreamTcp.Start();
        var upstreamPort = ((IPEndPoint)upstreamTcp.LocalEndpoint).Port;
        using var upstreamUdp = new UdpClient(new IPEndPoint(IPAddress.Loopback, upstreamPort));
        var udpEcho = Task.Run(async () =>
        {
            var received = await upstreamUdp.ReceiveAsync(timeout.Token);
            await upstreamUdp.SendAsync(received.Buffer, received.Buffer.Length, received.RemoteEndPoint);
        }, timeout.Token);

        var listenPort = FreePortV6();
        await using var relay = new DnsRelay(IPAddress.IPv6Loopback, listenPort, upstreamPort);
        await relay.StartAsync(timeout.Token);
        try
        {
            using var client = new UdpClient(AddressFamily.InterNetworkV6);
            var probe = Encoding.ASCII.GetBytes("sift-v6");
            await client.SendAsync(probe, probe.Length, new IPEndPoint(IPAddress.IPv6Loopback, listenPort));
            var udpReply = await client.ReceiveAsync(timeout.Token);
            Assert.Equal("sift-v6", Encoding.ASCII.GetString(udpReply.Buffer));
            await udpEcho;
        }
        finally
        {
            await relay.StopAsync();
            upstreamUdp.Close();
            upstreamTcp.Stop();
        }
    }

    private static int FreePort()
    {
        using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
    }

    private static int FreePortV6()
    {
        using var probe = new UdpClient(new IPEndPoint(IPAddress.IPv6Loopback, 0));
        return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
    }
}
