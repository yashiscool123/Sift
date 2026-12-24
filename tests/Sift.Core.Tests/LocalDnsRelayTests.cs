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

    [Fact]
    public async Task Relay_ForwardsRealDnsQueryAndValidAnswer()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var upstream = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var upstreamPort = ((IPEndPoint)upstream.Client.LocalEndPoint!).Port;
        const ushort queryId = 0x4A2B;
        const string domain = "example.test";
        var answerIp = IPAddress.Parse("203.0.113.42");
        var query = BuildDnsQuery(domain, queryId);
        var upstreamTask = Task.Run(async () =>
        {
            var received = await upstream.ReceiveAsync(timeout.Token);
            Assert.Equal(query, received.Buffer);
            var reply = BuildDnsReply(received.Buffer, answerIp);
            await upstream.SendAsync(reply, received.RemoteEndPoint, timeout.Token);
        }, timeout.Token);

        var listenPort = FreePort();
        await using var relay = new DnsRelay(IPAddress.Loopback, listenPort, upstreamPort);
        await relay.StartAsync(timeout.Token);
        try
        {
            using var client = new UdpClient(AddressFamily.InterNetwork);
            var response = await SendDnsQueryAsync(client, new IPEndPoint(IPAddress.Loopback, listenPort), query, timeout.Token);
            await upstreamTask;

            var packet = response.Buffer;
            Assert.Equal(query.Length + 16, packet.Length);
            Assert.Equal(queryId, ReadU16(packet, 0));
            Assert.Equal(0x81, packet[2]);
            Assert.Equal(0x80, packet[3]);
            Assert.Equal(1, ReadU16(packet, 4));
            Assert.Equal(1, ReadU16(packet, 6));
            Assert.Equal(0, ReadU16(packet, 8));
            Assert.Equal(0, ReadU16(packet, 10));
            Assert.Equal(query[12..], packet[12..query.Length]);

            var answer = query.Length;
            Assert.Equal([0xC0, 0x0C], packet[answer..(answer + 2)]);
            Assert.Equal(1, ReadU16(packet, answer + 2));
            Assert.Equal(1, ReadU16(packet, answer + 4));
            Assert.Equal(60u, ReadU32(packet, answer + 6));
            Assert.Equal(4, ReadU16(packet, answer + 10));
            Assert.Equal(answerIp.GetAddressBytes(), packet[(answer + 12)..]);
        }
        finally
        {
            await relay.StopAsync();
            upstream.Close();
        }
    }

    private static async Task<UdpReceiveResult> SendDnsQueryAsync(UdpClient client, IPEndPoint server, byte[] query, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await client.SendAsync(query, server, ct);
            using var attemptTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            attemptTimeout.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                return await client.ReceiveAsync(attemptTimeout.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // UDP can drop a datagram; resend the same query.
            }
        }
        throw new TimeoutException("No DNS reply through the relay.");
    }

    private static byte[] BuildDnsQuery(string domain, ushort id)
    {
        var bytes = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            var encoded = Encoding.ASCII.GetBytes(label);
            bytes.Add((byte)encoded.Length);
            bytes.AddRange(encoded);
        }
        bytes.Add(0);
        bytes.AddRange([0, 1, 0, 1]);
        return bytes.ToArray();
    }

    private static byte[] BuildDnsReply(byte[] query, IPAddress ip)
    {
        var address = ip.GetAddressBytes();
        var reply = new byte[query.Length + 12 + address.Length];
        Array.Copy(query, reply, query.Length);
        reply[2] = 0x81;
        reply[3] = 0x80;
        reply[7] = 1;
        var pos = query.Length;
        reply[pos++] = 0xC0;
        reply[pos++] = 0x0C;
        reply[pos++] = 0;
        reply[pos++] = 1;
        reply[pos++] = 0;
        reply[pos++] = 1;
        reply[pos++] = 0;
        reply[pos++] = 0;
        reply[pos++] = 0;
        reply[pos++] = 60;
        reply[pos++] = 0;
        reply[pos++] = (byte)address.Length;
        Array.Copy(address, 0, reply, pos, address.Length);
        return reply;
    }

    private static ushort ReadU16(byte[] packet, int offset) =>
        (ushort)((packet[offset] << 8) | packet[offset + 1]);

    private static uint ReadU32(byte[] packet, int offset) =>
        ((uint)ReadU16(packet, offset) << 16) | ReadU16(packet, offset + 2);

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
