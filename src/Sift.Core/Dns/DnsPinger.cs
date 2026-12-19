using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Sift.Core.Dns;

public sealed record DnsPingResult(DnsProvider Provider, int? LatencyMs)
{
    public string Line => LatencyMs is { } ms ? $"{Provider.Name}: {ms} ms" : $"{Provider.Name}: no reply";
}

/// <summary>Sends a real UDP DNS query and measures the reply time. No reply returns null.</summary>
public static class DnsPinger
{
    private const int DnsPort = 53;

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
            if (reply.Buffer.Length < 12) return null;
            var replyId = (ushort)((reply.Buffer[0] << 8) | reply.Buffer[1]);
            if (replyId != id || (reply.Buffer[2] & 0x80) == 0) return null;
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

    public static async Task<IReadOnlyList<DnsPingResult>> PingAllAsync(
        IEnumerable<DnsProvider> providers, int timeoutMs = 1500, CancellationToken ct = default)
    {
        var targets = providers
            .Where(p => IPAddress.TryParse(p.Address, out var ip) && !ip.Equals(IPAddress.Any) && !ip.Equals(IPAddress.IPv6Any))
            .ToList();
        var tasks = targets.Select(async p => new DnsPingResult(p, await MeasureAsync(p.Address, timeoutMs, DnsPort, ct).ConfigureAwait(false)));
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    public static DnsPingResult? Fastest(IEnumerable<DnsPingResult> results) =>
        results.Where(r => r.LatencyMs is not null).OrderBy(r => r.LatencyMs).FirstOrDefault();

    private static byte[] BuildQuery(string domain, ushort id)
    {
        var bytes = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            var bytesLabel = System.Text.Encoding.ASCII.GetBytes(label);
            if (bytesLabel.Length is 0 or > 63) throw new ArgumentException("Invalid DNS name.", nameof(domain));
            bytes.Add((byte)bytesLabel.Length);
            bytes.AddRange(bytesLabel);
        }
        bytes.Add(0);
        bytes.AddRange([0, 1, 0, 1]);
        return bytes.ToArray();
    }
}
