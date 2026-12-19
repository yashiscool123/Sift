using System.Net;
using System.Net.Sockets;
using Sift.Core.Engine;

namespace Sift.Core.Tests;

public class QuerySessionTests
{
    private static QueryRecord Record(string domain, bool blocked, long ms = 10, string blockedBy = "custom_block", string ip = "") =>
        new(DateTimeOffset.Now, domain, blocked, 1, ms, ip, blockedBy);

    [Fact]
    public void Add_UpdatesCountersAndRaisesChanged()
    {
        var session = new QuerySession();
        var raised = 0;
        session.Changed += (_, _) => raised++;

        session.Add(new EngineQueryEvent("ads.test", true, 1, 12, "", "0.0.0.0", "custom_block"));
        session.Add(new EngineQueryEvent("ok.test", false, 1, 30, "", "93.184.216.34", ""));

        Assert.Equal(2, session.Count);
        Assert.Equal(1, session.BlockedCount);
        Assert.Equal("50%", QuerySession.FormatBlockRate(session.BlockedCount, session.Count));
        Assert.Equal(2, raised);
    }

    [Fact]
    public void Snapshot_IsNewestFirst_AndFilters()
    {
        var session = new QuerySession();
        session.Add(Record("first.test", true));
        session.Add(Record("second.test", false));
        session.Add(Record("third.test", true));

        Assert.Equal(["third.test", "second.test", "first.test"], session.Snapshot().Select(r => r.Domain));
        Assert.Equal(["third.test", "first.test"], session.Snapshot(QueryFilter.Blocked).Select(r => r.Domain));
        Assert.Equal(["second.test"], session.Snapshot(QueryFilter.Allowed).Select(r => r.Domain));
        Assert.Equal(["third.test"], session.Snapshot(QueryFilter.All, 1).Select(r => r.Domain));
    }

    [Fact]
    public void Capacity_DropsOldest()
    {
        var session = new QuerySession(capacity: 3);
        for (var i = 0; i < 5; i++) session.Add(Record($"q{i}.test", false));
        Assert.Equal(3, session.Count);
        Assert.Equal(["q4.test", "q3.test", "q2.test"], session.Snapshot().Select(r => r.Domain));
    }

    [Fact]
    public void TopBlockedAndReasons_GroupAndSort()
    {
        var session = new QuerySession();
        session.Add(Record("ads.test", true));
        session.Add(Record("ads.test", true));
        session.Add(Record("track.test", true));
        session.Add(Record("ok.test", false));

        Assert.Equal(["ads.test — 2", "track.test — 1"], session.TopBlocked());
        Assert.Equal(["Custom rule — 3"], session.BlockReasons());
    }

    [Fact]
    public void Clear_EmptiesAndRaisesChangedOnce()
    {
        var session = new QuerySession();
        var raised = 0;
        session.Add(Record("ads.test", true));
        session.Changed += (_, _) => raised++;

        session.Clear();
        Assert.Equal(0, session.Count);
        Assert.Equal(1, raised);

        session.Clear();
        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData(0, 0, "0%")]
    [InlineData(1, 1, "100%")]
    [InlineData(1, 3, "33%")]
    [InlineData(2, 3, "67%")]
    public void FormatBlockRate_RoundsToPercent(int blocked, int total, string expected) =>
        Assert.Equal(expected, QuerySession.FormatBlockRate(blocked, total));
}

public class EngineDnsIntegrationTests
{
    [Fact]
    public async Task RealQueries_BlockAndAllow_ProduceEventsAndSessionCounts()
    {
        var exe = EngineProcessHost.FindEngine();
        if (exe is null) return;

        var dir = Path.Combine(Path.GetTempPath(), "SiftDns-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using var upstream = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var upstreamPort = ((IPEndPoint)upstream.Client.LocalEndPoint!).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var upstreamTask = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    var req = await upstream.ReceiveAsync(cts.Token);
                    var reply = BuildErrorReply(req.Buffer, rcode: 3);
                    await upstream.SendAsync(reply, req.RemoteEndPoint, cts.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        });

        try
        {
            var rules = Path.Combine(dir, "rules.txt");
            EngineRuleFile.Write(rules, [new Sift.Core.Models.DomainRule { Type = "HOST-SUFFIX", Param = "ads.blocked.test", Policy = "REJECT" }]);
            var port = FreeUdpPort();
            var options = new EngineOptions("127.0.0.1", port, $"127.0.0.1:{upstreamPort}", "", "CUSTOM_IP", rules, true);
            using var host = new EngineProcessHost();
            var queries = new List<EngineQueryEvent>();
            host.EventReceived += e =>
            {
                if (e is EngineQueryEvent q) lock (queries) queries.Add(q);
            };
            Assert.True(await host.StartAsync(options, exe), host.LastError);

            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            client.Client.ReceiveTimeout = 3000;
            var blockedReply = await SendQuery(client, port, "ads.blocked.test", 0x1234);
            Assert.Equal(0x1234, (blockedReply[0] << 8) | blockedReply[1]);
            Assert.Equal(0, blockedReply[3] & 0x0F);
            Assert.Equal(IPAddress.Any.GetAddressBytes(), blockedReply[^4..]);

            var allowedReply = await SendQuery(client, port, "allowed.test", 0x1235);
            Assert.Equal(3, allowedReply[3] & 0x0F);

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                lock (queries) if (queries.Count >= 2) break;
                await Task.Delay(50);
            }

            List<EngineQueryEvent> captured;
            lock (queries) captured = queries.ToList();
            Assert.Contains(captured, q => q is { Domain: "ads.blocked.test", Blocked: true, BlockedBy: "custom_block" });
            Assert.Contains(captured, q => q is { Domain: "allowed.test", Blocked: false });

            var session = new QuerySession();
            foreach (var q in captured) session.Add(q);
            Assert.Equal(2, session.Count);
            Assert.Equal(1, session.BlockedCount);
            Assert.Equal("50%", QuerySession.FormatBlockRate(session.BlockedCount, session.Count));

            await host.StopAsync();
            Assert.Equal(EngineState.Stopped, host.State);
        }
        finally
        {
            cts.Cancel();
            upstream.Dispose();
            await Task.WhenAny(upstreamTask, Task.Delay(1000));
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static int FreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private static async Task<byte[]> SendQuery(UdpClient client, int port, string domain, ushort id)
    {
        var query = BuildQuery(domain, id);
        await client.SendAsync(query, new IPEndPoint(IPAddress.Loopback, port));
        var receiveTask = client.ReceiveAsync();
        var finished = await Task.WhenAny(receiveTask, Task.Delay(4000));
        if (finished != receiveTask) throw new TimeoutException($"No DNS reply for {domain}.");
        return receiveTask.Result.Buffer;
    }

    private static byte[] BuildQuery(string domain, ushort id)
    {
        var bytes = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            bytes.Add((byte)label.Length);
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        bytes.Add(0);
        bytes.AddRange([0, 1, 0, 1]);
        return bytes.ToArray();
    }

    private static byte[] BuildErrorReply(byte[] request, int rcode)
    {
        var reply = new byte[request.Length];
        Array.Copy(request, reply, request.Length);
        reply[2] = 0x81;
        reply[3] = (byte)(0x83 | (rcode & 0x0F));
        return reply;
    }
}
