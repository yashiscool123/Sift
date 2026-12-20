using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class PublicVpnConfigTests
{
    private const string OpenVpnText = "client\nremote 203.0.113.9 1194 udp\nproto udp\n<ca>\nCERT\n</ca>\n";
    private const string WireGuardText = "[Interface]\nPrivateKey = aGVsbG8=\nAddress = 10.0.0.2/32\nDNS = 1.1.1.1\n\n[Peer]\nPublicKey = d29ybGQ=\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = 198.51.100.20:51820\n";

    [Fact]
    public void ParseGitHubContents_ReadsNameAndDownloadUrl()
    {
        var json = "[{\"name\":\"server_0_JP.ovpn\",\"download_url\":\"https://raw.githubusercontent.com/9xN/auto-ovpn/main/configs/server_0_JP.ovpn\"}," +
                   "{\"name\":\"README.md\",\"download_url\":null}," +
                   "{\"name\":\"server_1_US.ovpn\",\"download_url\":\"https://raw.githubusercontent.com/9xN/auto-ovpn/main/configs/server_1_US.ovpn\"}]";
        var files = PublicVpnConfigParser.ParseGitHubContents(json);

        Assert.Equal(2, files.Count);
        Assert.Equal("server_0_JP.ovpn", files[0].Name);
        Assert.Contains("server_0_JP.ovpn", files[0].DownloadUrl);
        Assert.Equal("server_1_US.ovpn", files[1].Name);
    }

    [Fact]
    public void ParseGitHubContents_InvalidJson_ReturnsEmpty()
    {
        Assert.Empty(PublicVpnConfigParser.ParseGitHubContents("not json"));
    }

    [Fact]
    public void ParseOpenVpn_BuildsPublicServerEntry()
    {
        var server = PublicVpnConfigParser.ParseOpenVpn(OpenVpnText, "server_0_JP.ovpn", PublicVpnConfigService.AutoOvpnSource, "server_0_JP.ovpn");

        Assert.NotNull(server);
        Assert.Equal("server_0_JP", server!.ProfileName);
        Assert.Equal("JP", server.CountryShort);
        Assert.Equal("203.0.113.9", server.HostName);
        Assert.Equal(1194, server.OpenVpnPort);
        Assert.Equal(PublicVpnConfigService.AutoOvpnSource, server.Operator);
        Assert.True(server.HasOpenVpnConfig);
        Assert.True(server.SupportsOpenVpn);
        Assert.True(server.IsPublicConfig);
        Assert.True(server.IsImportedProfile);
        Assert.Equal(OpenVpnText, server.OpenVpnConfig);
        Assert.StartsWith("public-ovpn-", server.Id);
        Assert.Contains("shared with this VPN server", server.Message);
    }

    [Fact]
    public void ParseWireGuard_BuildsPublicServerEntry()
    {
        var server = PublicVpnConfigParser.ParseWireGuard(WireGuardText, "AAAAAAAAAAAAAA.conf", PublicVpnConfigService.WireGuardConfSource, "AAAAAAAAAAAAAA.conf");

        Assert.NotNull(server);
        Assert.Equal("198.51.100.20", server!.IP);
        Assert.Equal("198.51.100.20:51820", server.HostName);
        Assert.Equal(PublicVpnConfigService.WireGuardConfSource, server.Operator);
        Assert.True(server.SupportsWireGuard);
        Assert.True(server.IsPublicConfig);
        Assert.True(server.IsImportedProfile);
        Assert.Equal(WireGuardText, server.WireGuardConfig);
        Assert.StartsWith("public-wg-", server.Id);
    }

    [Fact]
    public void Parsers_RejectInvalidOrMissingFields()
    {
        Assert.Null(PublicVpnConfigParser.ParseOpenVpn("client\nproto udp\n", "bad.ovpn", "test"));
        Assert.Null(PublicVpnConfigParser.ParseOpenVpn("remote 203.0.113.9 99999\n", "bad.ovpn", "test"));
        Assert.Null(PublicVpnConfigParser.ParseWireGuard("[Interface]\nAddress = 10.0.0.2/32\n", "bad.conf", "test"));
        Assert.Null(PublicVpnConfigParser.ParseWireGuard("[Interface]\nPrivateKey = x\n[Peer]\nAllowedIPs = 0.0.0.0/0\n", "bad.conf", "test"));
    }

    [Fact]
    public void Parser_StableId_MatchesSameSourceAndFile()
    {
        var first = PublicVpnConfigParser.ParseOpenVpn(OpenVpnText, "server_0_JP.ovpn", PublicVpnConfigService.AutoOvpnSource, "server_0_JP.ovpn");
        var second = PublicVpnConfigParser.ParseOpenVpn(OpenVpnText, "server_0_JP.ovpn", PublicVpnConfigService.AutoOvpnSource, "server_0_JP.ovpn");
        Assert.Equal(first!.Id, second!.Id);
    }

    [Fact]
    public void ProtocolPlanner_SelectsOpenVpnAndWireGuardForPublicConfigs()
    {
        var openVpn = PublicVpnConfigParser.ParseOpenVpn(OpenVpnText, "server_0_JP.ovpn", "src", "server_0_JP.ovpn")!;
        var wireGuard = PublicVpnConfigParser.ParseWireGuard(WireGuardText, "wg.conf", "src", "wg.conf")!;

        Assert.Equal(new[] { VpnProtocol.OpenVpn }, VpnProtocolPlanner.Select(openVpn, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.Equal(new[] { VpnProtocol.WireGuard }, VpnProtocolPlanner.Select(wireGuard, hasOpenVpnTool: false, hasSoftEtherTool: false, hasWireGuardTool: true));
        Assert.Empty(VpnProtocolPlanner.Select(wireGuard, hasOpenVpnTool: true, hasSoftEtherTool: false));
    }

    [Fact]
    public void MergeAndPurge_KeepPublicConfigsAndDoNotMarkThemMissing()
    {
        var publicConfig = PublicVpnConfigParser.ParseOpenVpn(OpenVpnText, "server_0_JP.ovpn", "src", "server_0_JP.ovpn")!;
        var existing = new List<VpnServer> { publicConfig };
        var fetched = new List<VpnServer> { new() { Id = "192.0.2.1", IP = "192.0.2.1", CountryLong = "Japan" } };

        var merged = VpnServerStore.Merge(existing, fetched);
        var kept = merged.Single(s => s.Id == publicConfig.Id);
        Assert.False(kept.IsMissingFromCatalog);
        Assert.Equal("", kept.CatalogNote);

        kept.IsOnline = false;
        var path = Path.Combine(Path.GetTempPath(), "SiftVpnTests-" + Guid.NewGuid().ToString("N"), "vpn-servers.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            var store = new VpnServerStore(path);
            store.Save([kept]);
            Assert.Equal(0, store.PurgeNonWorking());
            Assert.Single(store.Load());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
