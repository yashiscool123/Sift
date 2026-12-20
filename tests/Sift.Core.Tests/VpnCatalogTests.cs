using System.Net;
using System.Net.Sockets;
using System.Text;
using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class VpnCatalogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SiftVpnTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static string SampleCsv(string ip, string country = "Japan", string base64Config = "")
    {
        return "*vpn_servers\n" +
               "#HostName,IP,Score,Ping,Speed,CountryLong,CountryShort,NumVpnSessions,Uptime,TotalUsers,TotalTraffic,LogType,Operator,Message,OpenVPN_ConfigData_Base64\n" +
               $"public-vpn-1,{ip},2948057,10,123450000,{country},JP,219,4876884410,34598869,1723281060700470,2weeks,Daiyuu Nobori,Hello,{base64Config}\n" +
               "*\n";
    }

    private static string SampleHtml(string ip, bool l2tp)
    {
        var l2tpCell = l2tp ? "<a href='howto_l2tp.aspx'><img src='../images/yes_33.png' /></a>" : "";
        return "<table><tr><td class='vg_table_row_1'><img src='../images/flags/JP.png' width='32' height='32' /> Japan</td>" +
               $"<td class='vg_table_row_1'><b>public-vpn-1.opengw.net</b><br>{ip}</td>" +
               "<td class='vg_table_row_1'><a href='howto_softether.aspx'>SSL</a></td>" +
               $"<td class='vg_table_row_1'>{l2tpCell}</td>" +
               "<td class='vg_table_row_1'><a href='do_openvpn.aspx?ip=x'>OpenVPN</a></td>" +
               "<td class='vg_table_row_1'><a href='howto_sstp.aspx'>SSTP</a></td></tr></table>";
    }

    [Fact]
    public void Parser_ParsesApiFieldsAndOpenVpnConfig()
    {
        var config = "client\nremote 203.0.113.5 1194\nproto udp\n";
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(config));
        var servers = VpnGateParser.Parse(SampleCsv("203.0.113.5", base64Config: base64), SampleHtml("203.0.113.5", true));

        var server = Assert.Single(servers);
        Assert.Equal("203.0.113.5", server.IP);
        Assert.Equal("public-vpn-1", server.HostName);
        Assert.Equal(2948057, server.Score);
        Assert.Equal(10, server.ApiPingMs);
        Assert.Equal(123.45, server.SpeedMbps, 3);
        Assert.Equal("Japan", server.CountryLong);
        Assert.Equal("JP", server.CountryShort);
        Assert.Equal(219, server.Sessions);
        Assert.Equal(56.44, server.UptimeDays, 1);
        Assert.Equal(34598869, server.TotalUsers);
        Assert.Equal(1723281.06, server.TotalTrafficGb, 1);
        Assert.Equal("2weeks", server.LogPolicy);
        Assert.Equal("Daiyuu Nobori", server.Operator);
        Assert.True(server.HasOpenVpnConfig);
        Assert.Contains("remote 203.0.113.5 1194", server.OpenVpnConfig);
        Assert.Equal("203.0.113.5", server.OpenVpnRemote);
        Assert.Equal(1194, server.OpenVpnPort);
        Assert.True(server.SupportsL2tp);
        Assert.True(server.SupportsOpenVpn);
        Assert.True(server.SupportsSstp);
        Assert.True(server.SupportsSoftEther);
    }

    [Fact]
    public void Parser_WithoutHtml_LeavesL2tpFalse()
    {
        var servers = VpnGateParser.Parse(SampleCsv("198.51.100.7"));
        var server = Assert.Single(servers);
        Assert.False(server.SupportsL2tp);
        Assert.False(server.HasOpenVpnConfig);
        Assert.Equal("Unknown", server.ProtocolList);
    }

    [Fact]
    public void Parser_SkipsMalformedRowsAndQuotedCommas()
    {
        var csv = "*vpn_servers\n" +
                  "#header\n" +
                  "bad,row\n" +
                  "host,192.0.2.44,100,5,50000000,United States,US,4,86400000,10,1000000000,1week,\"Doe, Jane\",\"Hi, there\",\n";
        var servers = VpnGateParser.Parse(csv);
        var server = Assert.Single(servers);
        Assert.Equal("Doe, Jane", server.Operator);
        Assert.Equal("Hi, there", server.Message);
        Assert.Equal(1.0, server.UptimeDays, 3);
        Assert.Equal(50.0, server.SpeedMbps, 3);
        Assert.False(server.SupportsL2tp);
    }

    [Fact]
    public void ProtocolPlanner_PrefersSstpThenL2tpAndUsesHostName()
    {
        var server = new VpnServer
        {
            HostName = "public-vpn-1",
            IP = "203.0.113.5",
            SupportsSstp = true,
            SupportsL2tp = true,
            SupportsOpenVpn = true,
            HasOpenVpnConfig = true,
            OpenVpnConfig = "client\nremote 203.0.113.5 1194\n",
            SupportsSoftEther = true,
        };

        Assert.Equal("public-vpn-1.opengw.net", VpnProtocolPlanner.SstpHost(server));
        var withTools = VpnProtocolPlanner.Select(server, hasOpenVpnTool: true, hasSoftEtherTool: true);
        Assert.Equal(new[] { VpnProtocol.Sstp, VpnProtocol.L2tp, VpnProtocol.OpenVpn, VpnProtocol.SoftEther }, withTools);
        var builtInOnly = VpnProtocolPlanner.Select(server, hasOpenVpnTool: false, hasSoftEtherTool: false);
        Assert.Equal(new[] { VpnProtocol.Sstp, VpnProtocol.L2tp }, builtInOnly);
    }

    [Fact]
    public void ProtocolPlanner_SkipsOpenVpnWithoutConfigAndSoftEtherWithoutTool()
    {
        var server = new VpnServer
        {
            HostName = "public-vpn-2.opengw.net",
            IP = "198.51.100.20",
            SupportsOpenVpn = true,
            SupportsSoftEther = true,
        };

        Assert.Empty(VpnProtocolPlanner.Select(server, hasOpenVpnTool: true, hasSoftEtherTool: false));
        server.OpenVpnConfig = "client\nremote 198.51.100.20 443\n";
        server.SupportsSstp = false;
        Assert.Equal(new[] { VpnProtocol.OpenVpn }, VpnProtocolPlanner.Select(server, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.Equal(new[] { VpnProtocol.OpenVpn, VpnProtocol.SoftEther }, VpnProtocolPlanner.Select(server, hasOpenVpnTool: true, hasSoftEtherTool: true));
    }

    [Fact]
    public void Store_SaveAndLoad_RoundTrips()
    {
        var path = Path.Combine(_dir, "vpn-servers.json");
        var store = new VpnServerStore(path);
        var server = new VpnServer { Id = "192.0.2.1", IP = "192.0.2.1", CountryLong = "Test", SupportsL2tp = true, IsOnline = true, LatencyMs = 42 };
        store.Save([server]);

        var loaded = Assert.Single(new VpnServerStore(path).Load());
        Assert.Equal("192.0.2.1", loaded.IP);
        Assert.True(loaded.SupportsL2tp);
        Assert.True(loaded.IsOnline);
        Assert.Equal(42, loaded.LatencyMs);
    }

    [Fact]
    public void Store_PurgeNonWorking_RemovesAllOrSelectedAndPersists()
    {
        var path = Path.Combine(_dir, "vpn-servers.json");
        var store = new VpnServerStore(path);
        var online = new VpnServer { Id = "192.0.2.1", IP = "192.0.2.1", IsOnline = true };
        var offlineA = new VpnServer { Id = "192.0.2.2", IP = "192.0.2.2", IsOnline = false };
        var offlineB = new VpnServer { Id = "192.0.2.3", IP = "192.0.2.3", IsOnline = false };
        var uncheckedServer = new VpnServer { Id = "192.0.2.4", IP = "192.0.2.4" };
        store.Save([online, offlineA, offlineB, uncheckedServer]);

        var missing = new VpnServer { Id = "192.0.2.5", IP = "192.0.2.5", IsOnline = true, CatalogNote = "Not in latest VPN Gate list" };
        store.Save([online, offlineA, offlineB, uncheckedServer, missing]);

        Assert.Equal(1, store.PurgeNonWorking([offlineA.Id]));
        var afterSelected = new VpnServerStore(path).Load();
        Assert.Contains(afterSelected, s => s.Id == online.Id);
        Assert.DoesNotContain(afterSelected, s => s.Id == offlineA.Id);
        Assert.Contains(afterSelected, s => s.Id == offlineB.Id);
        Assert.Contains(afterSelected, s => s.Id == uncheckedServer.Id);

        Assert.Equal(2, store.PurgeNonWorking());
        var afterAll = new VpnServerStore(path).Load();
        Assert.Contains(afterAll, s => s.Id == online.Id);
        Assert.DoesNotContain(afterAll, s => s.Id == offlineB.Id);
        Assert.DoesNotContain(afterAll, s => s.Id == missing.Id);
        Assert.Contains(afterAll, s => s.Id == uncheckedServer.Id);
    }

    [Fact]
    public void Store_Merge_KeepsScanResultAndMarksMissingServersNotListed()
    {
        var scannedAt = new DateTimeOffset(2026, 12, 19, 11, 0, 0, TimeSpan.Zero);
        var existing = new List<VpnServer>
        {
            new() { Id = "192.0.2.1", IP = "192.0.2.1", IsOnline = true, LatencyMs = 42, ScanNote = "TCP 443 open", LastCheckedUtc = scannedAt },
            new() { Id = "192.0.2.2", IP = "192.0.2.2", IsOnline = true, LatencyMs = 55, ScanNote = "TCP 443 open", LastCheckedUtc = scannedAt },
            new() { Id = "192.0.2.4", IP = "192.0.2.4" },
        };
        var fetched = new List<VpnServer>
        {
            new() { Id = "192.0.2.1", IP = "192.0.2.1", CountryLong = "Japan" },
            new() { Id = "192.0.2.3", IP = "192.0.2.3", CountryLong = "Germany" },
        };

        var merged = VpnServerStore.Merge(existing, fetched);

        Assert.Equal(4, merged.Count);
        var kept = merged.Single(s => s.Id == "192.0.2.1");
        Assert.Equal("Japan", kept.CountryLong);
        Assert.True(kept.IsOnline);
        Assert.Equal(42, kept.LatencyMs);
        var missing = merged.Single(s => s.Id == "192.0.2.2");
        Assert.True(missing.IsMissingFromCatalog);
        Assert.True(missing.IsNonWorking);
        Assert.Equal("Not in latest VPN Gate list", missing.CatalogNote);
        Assert.True(missing.IsOnline);
        Assert.Equal(55, missing.LatencyMs);
        Assert.Equal("TCP 443 open", missing.ScanNote);
        Assert.Equal(scannedAt, missing.LastCheckedUtc);
        var unscannedMissing = merged.Single(s => s.Id == "192.0.2.4");
        Assert.True(unscannedMissing.IsMissingFromCatalog);
        Assert.Null(unscannedMissing.IsOnline);
        Assert.Null(unscannedMissing.LastCheckedUtc);
        Assert.Contains(merged, s => s.Id == "192.0.2.3");
    }

    [Fact]
    public void Parser_DuplicateRows_ReturnsOneServerWithLastFields()
    {
        var csv = "*vpn_servers\n" +
                  "#header\n" +
                  "host-a,192.0.2.44,100,5,50000000,Japan,JP,4,86400000,10,1000000000,1week,A,First,\n" +
                  "host-b,192.0.2.44,200,8,60000000,Korea,KR,5,86400000,11,1000000000,1week,B,Second,\n";

        var server = Assert.Single(VpnGateParser.Parse(csv));
        Assert.Equal("host-b", server.HostName);
        Assert.Equal("Korea", server.CountryLong);
    }

    [Fact]
    public void Store_PurgeNonWorking_MatchesEmptyIdByIp()
    {
        var path = Path.Combine(_dir, "vpn-servers.json");
        var store = new VpnServerStore(path);
        store.Save([new VpnServer { Id = "", IP = "192.0.2.8", IsOnline = false }]);

        Assert.Equal(1, store.PurgeNonWorking(["192.0.2.8"]));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void Store_Merge_ResetsScanStateWhenIpChangesAndClearsMissingNote()
    {
        var scannedAt = new DateTimeOffset(2026, 12, 19, 11, 0, 0, TimeSpan.Zero);
        var existing = new List<VpnServer>
        {
            new() { Id = "192.0.2.1", IP = "192.0.2.1", IsOnline = true, LatencyMs = 42, LastCheckedUtc = scannedAt,
                CatalogNote = "Not in latest VPN Gate list" },
            new() { Id = "", IP = "192.0.2.9", IsOnline = false, LatencyMs = 30, LastCheckedUtc = scannedAt },
        };
        var fetched = new List<VpnServer>
        {
            new() { Id = "192.0.2.1", IP = "192.0.2.10", CountryLong = "Japan" },
            new() { Id = "192.0.2.9", IP = "192.0.2.9", CountryLong = "Germany" },
        };

        var merged = VpnServerStore.Merge(existing, fetched);

        Assert.Equal(2, merged.Count);
        var changedIp = merged.Single(s => s.Id == "192.0.2.1");
        Assert.Null(changedIp.IsOnline);
        Assert.Null(changedIp.LatencyMs);
        Assert.Equal("", changedIp.CatalogNote);
        var matchedByIp = merged.Single(s => s.Id == "192.0.2.9");
        Assert.False(matchedByIp.IsOnline);
        Assert.Equal(30, matchedByIp.LatencyMs);
        Assert.Equal("Germany", matchedByIp.CountryLong);
    }

    [Fact]
    public async Task Scanner_ClearsCatalogNote()
    {
        var server = new VpnServer
        {
            Id = "192.0.2.1", IP = "192.0.2.1", IsOnline = true, LatencyMs = 42,
            CatalogNote = "Not in latest VPN Gate list",
        };
        var scanned = await VpnServerScanner.ScanOneAsync(server, timeoutMs: 200);
        Assert.False(scanned.IsMissingFromCatalog);
        Assert.Equal("", scanned.CatalogNote);
    }

    [Fact]
    public async Task Scanner_OnlineServer_ReportsTcpLatency()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var acceptCts = new CancellationTokenSource();
        var acceptTask = Task.Run(async () =>
        {
            try { using var client = await listener.AcceptTcpClientAsync(acceptCts.Token); await Task.Delay(200, acceptCts.Token); }
            catch (Exception) { /* test ends */ }
        });

        var server = new VpnServer { Id = "127.0.0.1", IP = "127.0.0.1", CountryLong = "Loopback" };
        var results = await VpnServerScanner.ScanAsync([server], timeoutMs: 1500, probePort: port);
        acceptCts.Cancel();

        var scanned = Assert.Single(results);
        Assert.True(scanned.IsOnline);
        Assert.NotNull(scanned.LatencyMs);
        Assert.NotNull(scanned.LastCheckedUtc);
        Assert.Contains($"TCP {port}", scanned.ScanNote);
    }

    [Fact]
    public async Task Scanner_OfflineServer_ReportsOffline()
    {
        var server = new VpnServer { Id = "192.0.2.1", IP = "192.0.2.1", CountryLong = "Test" };
        var scanned = await VpnServerScanner.ScanOneAsync(server, timeoutMs: 300);
        Assert.False(scanned.IsOnline);
        Assert.Null(scanned.LatencyMs);
        Assert.Contains("No reply", scanned.ScanNote);
    }

    [Fact]
    public void InternetProbe_NormalizeIp_AcceptsOnlyAddresses()
    {
        Assert.Equal("203.0.113.9", VpnInternetProbe.NormalizeIp(" 203.0.113.9\r\n"));
        Assert.Null(VpnInternetProbe.NormalizeIp("<html>error</html>"));
        Assert.Null(VpnInternetProbe.NormalizeIp(""));
    }
}
