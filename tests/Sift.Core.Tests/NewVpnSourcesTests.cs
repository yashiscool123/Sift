using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class NewVpnSourcesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SiftNewVpnSources-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void AllServersParser_ParsesProtocolsDetailsAndPagination()
    {
        const string html = """
            <html><body>
            <span>Page 1 of 3</span>
            <table>
            <tr><th>Endpoint</th><th>Connection</th></tr>
            <tr>
              <td data-label="Endpoint"><span class="pvl-protocol-label">VLESS</span><a href="/vless/server/pvlp_c1569e8c73b356019ae6389f/"><code>64.204.147.16:52014</code></a><span class="vless-status-badge">Tunnel OK</span></td>
              <td data-label="Connection"><div><strong>TCP</strong><span>REALITY</span></div></td>
              <td data-label="Exit IP"><code class="vless-exit-ip">64.204.212.16</code><span class="vless-exit-country">Germany</span></td>
              <td data-label="Performance"><div><span><small>Speed</small><strong>7 Mbps</strong></span><span><small>Handshake</small><strong>288 ms</strong></span><span><small>HTTPS</small><strong>491 ms</strong></span></div></td>
              <td data-label="Checked"><time datetime="2026-12-20T21:48:25Z">2026-12-20</time><span class="pvl-stability" data-checks="2" data-success="50"><strong>50% successful</strong></span></td>
              <td data-label="Source"><span>0xRadikal verified downloadable configs</span></td>
            </tr>
            <tr>
              <td data-label="Endpoint"><span class="pvl-protocol-label">SHADOWSOCKS</span><a href="/shadowsocks/server/pvlp_abc/"><code>82.47.142.9:19999</code></a><span class="vless-status-badge">Tunnel OK</span></td>
              <td data-label="Connection"><div><strong>TCP</strong><span>NONE</span></div></td>
              <td data-label="Exit IP"><span class="vless-exit-country">Croatia</span></td>
              <td data-label="Performance"><div><span><small>Speed</small><strong>3 Mbps</strong></span><span><small>Tunnel RTT</small><strong>240 ms</strong></span></div></td>
              <td data-label="Checked"><time datetime="2026-12-17T06:42:33Z">2026-12-17</time><span class="pvl-stability" data-checks="0" data-success=""><strong>unavailable</strong></span></td>
              <td data-label="Source"><span>Matin Shadowsocks</span></td>
            </tr>
            </table>
            </body></html>
            """;
        Assert.Equal(3, PublicVpnListAllServersParser.ExtractTotalPages(html));
        var servers = PublicVpnListAllServersParser.Parse(html);
        Assert.Equal(2, servers.Count);

        var first = servers[0];
        Assert.Equal("publicvpnlist:pvlp_c1569e8c73b356019ae6389f", first.Id);
        Assert.Equal(VpnServer.PublicVpnListAllSource, first.Source);
        Assert.Equal("Germany #pvlp_c1569e8c73b356019ae6389f", first.ProfileName);
        Assert.Equal("0xRadikal verified downloadable configs", first.Operator);
        Assert.Equal("VLESS", first.CatalogProtocol);
        Assert.Equal("VLESS", first.ProtocolList);
        Assert.Equal("Germany", first.CountryLong);
        Assert.Equal("DE", first.CountryShort);
        Assert.Equal("64.204.147.16", first.HostName);
        Assert.Equal("64.204.147.16", first.IP);
        Assert.Equal(52014, first.OpenVpnPort);
        Assert.Equal("TCP", first.Transport);
        Assert.Contains("REALITY", first.CatalogDetails);
        Assert.Contains("64.204.212.16", first.CatalogDetails);
        Assert.Equal(7, first.SpeedMbps, 3);
        Assert.Equal(491, first.ApiPingMs);
        Assert.Equal(50, first.SuccessRate, 1);
        Assert.Equal(2, first.Checks7d);
        Assert.Equal("Tunnel OK", first.VerificationLabel);
        Assert.Equal("2026-12-20T21:48:25Z", first.SiteCheckedAt);
        Assert.Equal("https://publicvpnlist.com/vless/server/pvlp_c1569e8c73b356019ae6389f/", first.DetailUrl);
        Assert.False(first.HasOpenVpnConfig);

        var second = servers[1];
        Assert.Equal("publicvpnlist:pvlp_abc", second.Id);
        Assert.Equal("Shadowsocks", second.CatalogProtocol);
        Assert.Equal("Croatia", second.CountryLong);
        Assert.Equal("HR", second.CountryShort);
        Assert.Equal(240, second.ApiPingMs);
        Assert.Equal(0, second.SuccessRate, 1);
        Assert.Equal("Matin Shadowsocks", second.Operator);
    }

    [Fact]
    public void ProxyFreeOnlyParser_ReadsNextDataVpnList()
    {
        const string html = """
            <html><body>
            <script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{"totalPages":15,"vpnList":[{"ip":"90.189.153.227","host":"vpn255126195.opengw.net","latency":"9 ms","username":"vpn","password":"vpn","speed":"6 ms","upTime":95,"updatedAt":"8 min","country":{"name":"Russia","code":"russia","countryCode":"RU"}}]}}}</script>
            </body></html>
            """;
        var page = ProxyFreeOnlyParser.ParsePage(html);
        Assert.Equal(15, page.TotalPages);
        var server = Assert.Single(page.Servers);
        Assert.Equal("proxyfreeonly:vpn255126195.opengw.net", server.Id);
        Assert.Equal(VpnServer.ProxyFreeOnlySource, server.Source);
        Assert.Equal("Russia #90.189.153.227", server.ProfileName);
        Assert.Equal("vpn255126195.opengw.net", server.HostName);
        Assert.Equal("90.189.153.227", server.IP);
        Assert.Equal("Russia", server.CountryLong);
        Assert.Equal("RU", server.CountryShort);
        Assert.Equal("OpenVPN", server.CatalogProtocol);
        Assert.True(server.SupportsOpenVpn);
        Assert.False(server.HasOpenVpnConfig);
        Assert.Equal(443, server.OpenVpnPort);
        Assert.Equal(9, server.ApiPingMs);
        Assert.Equal(95, server.SuccessRate, 1);
        Assert.Equal("Online", server.VerificationLabel);
        Assert.Equal("Updated 8 min", server.Freshness);
        Assert.Contains("Login vpn / vpn", server.CatalogDetails);
        Assert.Contains("IP 90.189.153.227", server.CatalogDetails);
        Assert.Contains("Load 6 ms", server.CatalogDetails);
        Assert.Equal("https://proxyfreeonly.com/free-vpn-list", server.DetailUrl);
    }

    [Fact]
    public void X4BNetParser_KeepsOnlyValidIpv4Cidrs()
    {
        var ranges = X4BNetParser.Parse("""
            # comment
            1.12.0.0/14
            1.44.96.0/24
            bad line
            300.1.1.1/24
            10.0.0.0/33
            203.0.113.5
            1.12.0.0/14
            198.51.100.0/24 # inline comment
            """);
        Assert.Equal(["1.12.0.0/14", "1.44.96.0/24", "198.51.100.0/24"], ranges);
        Assert.True(X4BNetParser.IsValid("10.0.0.0/8"));
        Assert.False(X4BNetParser.IsValid("10.0.0.0/33"));
        Assert.False(X4BNetParser.IsValid("nope"));
    }

    [Fact]
    public void Store_MergeLabelsMissingEntriesPerNewSource()
    {
        var oldProxyFreeOnly = new VpnServer { Id = "proxyfreeonly:a", Source = VpnServer.ProxyFreeOnlySource };
        var oldAllServers = new VpnServer { Id = "publicvpnlist:pvlp_old", Source = VpnServer.PublicVpnListAllSource };
        var oldVpnGate = new VpnServer { Id = "gate-1", Source = VpnServer.VpnGateSource };
        var merged = VpnServerStore.Merge(
            [oldProxyFreeOnly, oldAllServers, oldVpnGate],
            [
                new VpnServer { Id = "proxyfreeonly:b", Source = VpnServer.ProxyFreeOnlySource },
                new VpnServer { Id = "publicvpnlist:pvlp_new", Source = VpnServer.PublicVpnListAllSource },
            ]);

        var missingProxy = Assert.Single(merged, s => s.Id == "proxyfreeonly:a");
        Assert.Equal("Not in latest ProxyFreeOnly list", missingProxy.CatalogNote);
        var missingAll = Assert.Single(merged, s => s.Id == "publicvpnlist:pvlp_old");
        Assert.Equal("Not in latest PublicVPNList all-servers list", missingAll.CatalogNote);
        var gate = Assert.Single(merged, s => s.Id == "gate-1");
        Assert.False(gate.IsMissingFromCatalog);
    }

    [Fact]
    public void ConfigResolver_BuildProxyFreeOnlyConfigRewritesRemoteAndProto()
    {
        const string template = "client\ndev tun\nproto udp\nremote 219.100.37.7 1194\ncipher AES-128-CBC\n<ca>\nCERT\n</ca>\n";
        var config = VpnCatalogConfigResolver.BuildProxyFreeOnlyConfig(template, "vpn839780674.opengw.net");
        Assert.Contains("remote vpn839780674.opengw.net 443", config);
        Assert.Contains("proto tcp", config);
        Assert.DoesNotContain("remote 219.100.37.7 1194", config);
        Assert.DoesNotContain("proto udp", config);
        Assert.Contains("<ca>", config);
        Assert.EndsWith("\n", config);
        Assert.Throws<ArgumentException>(() => VpnCatalogConfigResolver.BuildProxyFreeOnlyConfig(template, "bad host"));
    }

    [Fact]
    public void ConfigResolver_ReadsNumericIdFromIdOrDetailUrl()
    {
        var fromId = new VpnServer { Id = "publicvpnlist:3733528", Source = VpnServer.PublicVpnListSource };
        Assert.Equal("3733528", VpnCatalogConfigResolver.NumericId(fromId));
        var fromUrl = new VpnServer { Id = "custom:abc", DetailUrl = "https://publicvpnlist.com/server/915221/" };
        Assert.Equal("915221", VpnCatalogConfigResolver.NumericId(fromUrl));
    }

    [Fact]
    public void ProtocolPlanner_SelectsOpenVpnForDownloadableCatalogEntries()
    {
        var publicVpnList = new VpnServer
        {
            Id = "publicvpnlist:3733528",
            Source = VpnServer.PublicVpnListSource,
            SupportsOpenVpn = true,
            HasOpenVpnConfig = false,
        };
        var proxyFreeOnly = new VpnServer
        {
            Id = "proxyfreeonly:vpn1.opengw.net",
            Source = VpnServer.ProxyFreeOnlySource,
            SupportsOpenVpn = true,
            HasOpenVpnConfig = false,
        };
        var proxyOnly = new VpnServer
        {
            Id = "publicvpnlist:pvlp_abc",
            Source = VpnServer.PublicVpnListAllSource,
            CatalogProtocol = "VLESS",
            SupportsOpenVpn = false,
        };

        Assert.Equal(new[] { VpnProtocol.OpenVpn }, VpnProtocolPlanner.Select(publicVpnList, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.Equal(new[] { VpnProtocol.OpenVpn }, VpnProtocolPlanner.Select(proxyFreeOnly, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.Equal<VpnProtocol?>(VpnProtocol.OpenVpn, VpnProtocolPlanner.MissingTool(publicVpnList, null, hasOpenVpnTool: false, hasSoftEtherTool: false));
        Assert.Empty(VpnProtocolPlanner.Select(proxyOnly, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.True(VpnProtocolPlanner.IsProxyOnlyCatalogEntry(proxyOnly));
        Assert.False(VpnProtocolPlanner.IsProxyOnlyCatalogEntry(publicVpnList));
    }
}
