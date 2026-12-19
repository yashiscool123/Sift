using System.Net;
using System.Net.Sockets;
using Sift.Core.Dns;
using Sift.Core.Engine;
using Sift.Core.Models;

namespace Sift.Core.Tests;

public class DnsPingerTests
{
    [Fact]
    public async Task MeasureAsync_LoopbackResponder_ReturnsLatency()
    {
        using var responder = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)responder.Client.LocalEndPoint!).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var server = Task.Run(async () =>
        {
            try
            {
                var req = await responder.ReceiveAsync(cts.Token);
                var reply = req.Buffer.ToArray();
                reply[2] = 0x81;
                reply[3] = 0x83;
                await responder.SendAsync(reply, req.RemoteEndPoint, cts.Token);
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        });

        var latency = await DnsPinger.MeasureAsync("127.0.0.1", timeoutMs: 2000, port: port);
        Assert.NotNull(latency);
        Assert.InRange(latency!.Value, 0, 2000);
        cts.Cancel();
        await Task.WhenAny(server, Task.Delay(500));
    }

    [Fact]
    public async Task MeasureAsync_NoReply_ReturnsNull()
    {
        var unusedPort = FreeUdpPort();
        var latency = await DnsPinger.MeasureAsync("127.0.0.1", timeoutMs: 300, port: unusedPort);
        Assert.Null(latency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-ip")]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    public async Task MeasureAsync_InvalidOrAnyAddress_ReturnsNull(string address) =>
        Assert.Null(await DnsPinger.MeasureAsync(address, timeoutMs: 200));

    [Fact]
    public async Task PingAllAsync_SkipsSystemDefault_AndFastestPicksLowest()
    {
        var providers = new[]
        {
            new DnsProvider("system", "System Default", "Standard", "0.0.0.0", ""),
            new DnsProvider("bad", "Bad", "Standard", "127.0.0.1", ""),
        };
        var results = await DnsPinger.PingAllAsync(providers, timeoutMs: 200);
        Assert.Single(results);
        Assert.Equal("bad", results[0].Provider.Id);
        Assert.Null(results[0].LatencyMs);
        Assert.Contains("no reply", results[0].Line);

        var mixed = new[]
        {
            new DnsPingResult(new DnsProvider("a", "A", "", "1.1.1.1", ""), null),
            new DnsPingResult(new DnsProvider("b", "B", "", "8.8.8.8", ""), 42),
            new DnsPingResult(new DnsProvider("c", "C", "", "9.9.9.9", ""), 18),
        };
        Assert.Equal("c", DnsPinger.Fastest(mixed)!.Provider.Id);
        Assert.Null(DnsPinger.Fastest(mixed.Where(r => r.LatencyMs is null)));
        Assert.Equal("B: 42 ms", mixed[1].Line);
    }

    private static int FreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}

public class EngineReloadTests
{
    [Fact]
    public async Task RestartAsync_LoadsNewRuleFile()
    {
        var exe = EngineProcessHost.FindEngine();
        if (exe is null) return;

        var dir = Path.Combine(Path.GetTempPath(), "SiftReload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using var upstream = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var upstreamPort = ((IPEndPoint)upstream.Client.LocalEndPoint!).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var server = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    var req = await upstream.ReceiveAsync(cts.Token);
                    var reply = req.Buffer.ToArray();
                    reply[2] = 0x81;
                    reply[3] = 0x83;
                    await upstream.SendAsync(reply, req.RemoteEndPoint, cts.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        });

        try
        {
            var rules = Path.Combine(dir, "rules.txt");
            EngineRuleFile.Write(rules, [new DomainRule { Type = "HOST-SUFFIX", Param = "old.test", Policy = "REJECT" }]);
            var port = FreeUdpPort();
            var options = new EngineOptions("127.0.0.1", port, $"127.0.0.1:{upstreamPort}", "", "CUSTOM_IP", rules, true);
            using var host = new EngineProcessHost();
            Assert.True(await host.StartAsync(options, exe), host.LastError);
            Assert.Equal(1, host.LastRules?.Loaded);

            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var first = await Query(client, port, "old.test");
            Assert.Equal(IPAddress.Any.GetAddressBytes(), first[^4..]);

            EngineRuleFile.Write(rules, [new DomainRule { Type = "HOST-SUFFIX", Param = "new.test", Policy = "REJECT" }]);
            Assert.True(await host.RestartAsync(options, exe), host.LastError);
            Assert.Equal(EngineState.Running, host.State);
            Assert.Equal(1, host.LastRules?.Loaded);

            var blocked = await Query(client, port, "new.test");
            Assert.Equal(IPAddress.Any.GetAddressBytes(), blocked[^4..]);
            var allowed = await Query(client, port, "old.test");
            Assert.Equal(3, allowed[3] & 0x0F);

            await host.StopAsync();
            Assert.Equal(EngineState.Stopped, host.State);
        }
        finally
        {
            cts.Cancel();
            upstream.Dispose();
            await Task.WhenAny(server, Task.Delay(500));
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static int FreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private static async Task<byte[]> Query(UdpClient client, int port, string domain)
    {
        var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
        var bytes = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            bytes.Add((byte)label.Length);
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        bytes.Add(0);
        bytes.AddRange([0, 1, 0, 1]);
        await client.SendAsync(bytes.ToArray(), new IPEndPoint(IPAddress.Loopback, port));
        var receive = client.ReceiveAsync();
        if (await Task.WhenAny(receive, Task.Delay(4000)) != receive) throw new TimeoutException("No DNS reply.");
        return receive.Result.Buffer;
    }
}
