using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class PublicVpnListTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SiftPublicVpnTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Parser_ExtractsDataEndpointFromHomepage()
    {
        const string html = "<script id=\"vpn-data\" type=\"application/json\" data-src=\"/local/api/vpn-data.php?v=123\"></script>";
        Assert.Equal("https://publicvpnlist.com/local/api/vpn-data.php?v=123", PublicVpnListParser.ExtractDataUrl(html));
    }

    [Fact]
    public void Parser_UsesFallbackEndpointWhenScriptMissing()
    {
        Assert.Equal(PublicVpnListParser.FallbackDataUrl, PublicVpnListParser.ResolveDataUrl("<html></html>"));
    }

    [Fact]
    public void Parser_MapsDetailsAndSkipsInvalidRows()
    {
        const string json = """
            [
              {
                "id": 69064,
                "country": "japan",
                "countryName": "Japan",
                "host": "211.14.226.154",
                "ip": "211.14.226.154",
                "port": 1676,
                "proto": "tcp",
                "source": "IPSpeed",
                "speed": 0.73,
                "latency": 267,
                "checkerMeasuredThroughputMbps": 0.5,
                "checkerMeasuredTunnelRttMs": 300,
                "successRate": 0.9333,
                "freshness": "Fresh",
                "verificationLabel": "Working by successful check",
                "isWorking": true,
                "isVerified": true,
                "checkedAt": "2026-12-24T19:24:15Z",
                "detailUrl": "/server/69064/",
                "checks7d": 8
              },
              {
                "id": 2,
                "country": "vietnam",
                "countryName": "Vietnam",
                "host": "115.75.13.5",
                "ip": "115.75.13.5",
                "port": 1296,
                "proto": "udp",
                "source": "AutoOVPN",
                "speed": null,
                "latency": null,
                "checkerMeasuredThroughputMbps": 1.66,
                "successRate": 0.4,
                "verificationLabel": "Active - not yet verified",
                "isWorking": false,
                "isVerified": false
              },
              {"id": 3, "host": "", "ip": "", "port": 443},
              {"id": 4, "host": "203.0.113.9", "port": 0},
              {"id": 5, "host": "203.0.113.10", "port": 1194, "proto": "tcp", "extra": {"ignored": true}}
            ]
            """;
        var servers = PublicVpnListParser.Parse(json);

        Assert.Equal(3, servers.Count);
        var first = servers[0];
        Assert.Equal("publicvpnlist:69064", first.Id);
        Assert.Equal(VpnServer.PublicVpnListSource, first.Source);
        Assert.Equal("Japan #69064", first.ProfileName);
        Assert.Equal("211.14.226.154", first.HostName);
        Assert.Equal("211.14.226.154", first.IP);
        Assert.Equal("Japan", first.CountryLong);
        Assert.Equal("JP", first.CountryShort);
        Assert.Equal("IPSpeed", first.Operator);
        Assert.Equal(0.73, first.SpeedMbps, 3);
        Assert.Equal(267, first.ApiPingMs);
        Assert.Equal(1676, first.OpenVpnPort);
        Assert.True(first.SupportsOpenVpn);
        Assert.False(first.HasOpenVpnConfig);
        Assert.Equal("OpenVPN", first.ProtocolList);
        Assert.Equal("TCP", first.Transport);
        Assert.Equal("Working by successful check", first.VerificationLabel);
        Assert.Equal("Fresh", first.Freshness);
        Assert.Equal("2026-12-24T19:24:15Z", first.SiteCheckedAt);
        Assert.Equal(93.3, first.SuccessRate, 1);
        Assert.Equal(8, first.Checks7d);
        Assert.Equal("https://publicvpnlist.com/server/69064/", first.DetailUrl);
        Assert.Equal("Not verified", first.LogPolicy);
        Assert.Null(first.IsOnline);
        Assert.Null(first.LastCheckedUtc);

        var second = servers[1];
        Assert.Equal("VN", second.CountryShort);
        Assert.Equal(1.66, second.SpeedMbps, 3);
        Assert.Equal(0, second.ApiPingMs);
        Assert.Equal(40, second.SuccessRate, 1);
        Assert.Equal("UDP", second.Transport);
        Assert.Equal("https://publicvpnlist.com/server/2/", second.DetailUrl);

        var third = servers[2];
        Assert.Equal("publicvpnlist:5", third.Id);
        Assert.Equal("", third.CountryShort);
        Assert.Equal(1194, third.OpenVpnPort);
    }

    [Fact]
    public void Store_MergeKeepsOtherSourcesAndMarksOnlyRefreshedSourceMissing()
    {
        var gate = new VpnServer
        {
            Id = "gate-1",
            IP = "203.0.113.5",
            HostName = "gate-1.opengw.net",
            Source = VpnServer.VpnGateSource,
        };
        var oldPublicVpnList = new VpnServer
        {
            Id = "publicvpnlist:1",
            IP = "198.51.100.1",
            Source = VpnServer.PublicVpnListSource,
            LastCheckedUtc = DateTimeOffset.UtcNow,
            IsOnline = false,
            ScanNote = "timeout",
        };
        var cachedPublicVpnList = new VpnServer
        {
            Id = "publicvpnlist:2",
            IP = "198.51.100.2",
            HostName = "198.51.100.2",
            Source = VpnServer.PublicVpnListSource,
        };
        var oldCached = new VpnServer
        {
            Id = "publicvpnlist:2",
            IP = "198.51.100.2",
            Source = VpnServer.PublicVpnListSource,
            LastCheckedUtc = DateTimeOffset.UtcNow,
            IsOnline = true,
            LatencyMs = 42,
            ScanNote = "ok",
        };

        var merged = VpnServerStore.Merge(
            [gate, oldPublicVpnList, oldCached],
            [cachedPublicVpnList]);

        Assert.Contains(merged, s => s.Id == "gate-1" && !s.IsMissingFromCatalog);
        var removed = Assert.Single(merged, s => s.Id == "publicvpnlist:1");
        Assert.True(removed.IsMissingFromCatalog);
        Assert.Equal("Not in latest PublicVPNList list", removed.CatalogNote);
        var refreshed = Assert.Single(merged, s => s.Id == "publicvpnlist:2");
        Assert.False(refreshed.IsMissingFromCatalog);
        Assert.True(refreshed.IsOnline);
        Assert.Equal(42, refreshed.LatencyMs);
        Assert.Equal("ok", refreshed.ScanNote);
    }
}
