using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Sift.Core.Vpn;

/// <summary>Scans VPN Gate servers with a real TCP 443 connect and an ICMP ping.</summary>
public static class VpnServerScanner
{
    public const int DefaultTimeoutMs = 2000;

    public static async Task<IReadOnlyList<VpnServer>> ScanAsync(
        IEnumerable<VpnServer> servers,
        IProgress<int>? progress = null,
        int concurrency = 16,
        int timeoutMs = DefaultTimeoutMs,
        int probePort = 443,
        CancellationToken ct = default)
    {
        var source = servers.ToList();
        var results = new VpnServer[source.Count];
        using var gate = new SemaphoreSlim(Math.Max(1, concurrency));
        var done = 0;
        var tasks = source.Select(async (server, index) =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                results[index] = await ScanOneAsync(server, timeoutMs, probePort, ct).ConfigureAwait(false);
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

    public static async Task<VpnServer> ScanOneAsync(VpnServer server, int timeoutMs = DefaultTimeoutMs, int probePort = 443, CancellationToken ct = default)
    {
        var updated = Clone(server);
        if (server.IsImportedProfile)
        {
            updated.CatalogNote = "";
            if (server.IsCustomProfile) updated.ScanNote = "Imported profile";
            return updated;
        }
        updated.LastCheckedUtc = DateTimeOffset.UtcNow;
        updated.CatalogNote = "";
        if (!IPAddress.TryParse(server.IP, out var ip))
        {
            updated.IsOnline = false;
            updated.LatencyMs = null;
            updated.ScanNote = "Invalid IP address";
            return updated;
        }

        var tcp = await TcpProbeAsync(ip, probePort, timeoutMs, ct).ConfigureAwait(false);
        var ping = await IcmpProbeAsync(ip, timeoutMs, ct).ConfigureAwait(false);
        updated.IsOnline = tcp is not null || ping is not null;
        updated.LatencyMs = tcp ?? ping;
        updated.ScanNote = updated.IsOnline switch
        {
            true when tcp is not null && ping is not null => $"TCP {probePort} {tcp} ms · ICMP {ping} ms",
            true when tcp is not null => $"TCP {probePort} open ({tcp} ms)",
            true => $"ICMP reply ({ping} ms)",
            _ => $"No reply on TCP {probePort} or ICMP",
        };
        return updated;
    }

    private static async Task<int?> TcpProbeAsync(IPAddress ip, int port, int timeoutMs, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient(ip.AddressFamily);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(timeoutMs);
            await client.ConnectAsync(ip, port, timeout.Token).ConfigureAwait(false);
            return (int)sw.ElapsedMilliseconds;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or ObjectDisposedException)
        {
            return null;
        }
    }

    private static async Task<int?> IcmpProbeAsync(IPAddress ip, int timeoutMs, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(ip, timeoutMs).WaitAsync(ct).ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? (int)reply.RoundtripTime : null;
        }
        catch (Exception ex) when (ex is PingException or OperationCanceledException or InvalidOperationException or NotSupportedException or ObjectDisposedException)
        {
            return null;
        }
    }

    private static VpnServer Clone(VpnServer s) => new()
    {
        Id = s.Id,
        HostName = s.HostName,
        IP = s.IP,
        Score = s.Score,
        ApiPingMs = s.ApiPingMs,
        SpeedMbps = s.SpeedMbps,
        CountryLong = s.CountryLong,
        CountryShort = s.CountryShort,
        Sessions = s.Sessions,
        UptimeDays = s.UptimeDays,
        TotalUsers = s.TotalUsers,
        TotalTrafficGb = s.TotalTrafficGb,
        LogPolicy = s.LogPolicy,
        Operator = s.Operator,
        Message = s.Message,
        OpenVpnRemote = s.OpenVpnRemote,
        OpenVpnPort = s.OpenVpnPort,
        OpenVpnConfig = s.OpenVpnConfig,
        HasOpenVpnConfig = s.HasOpenVpnConfig,
        SupportsL2tp = s.SupportsL2tp,
        SupportsOpenVpn = s.SupportsOpenVpn,
        SupportsSstp = s.SupportsSstp,
        SupportsSoftEther = s.SupportsSoftEther,
        SupportsWireGuard = s.SupportsWireGuard,
        WireGuardConfig = s.WireGuardConfig,
        IsCustomProfile = s.IsCustomProfile,
        IsPublicConfig = s.IsPublicConfig,
        ProfileName = s.ProfileName,
        IsOnline = s.IsOnline,
        LatencyMs = s.LatencyMs,
        ScanNote = s.ScanNote,
        LastCheckedUtc = s.LastCheckedUtc,
        CatalogNote = s.CatalogNote,
    };
}
