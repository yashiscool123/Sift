using System.Text;
using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class PublicProxyFeedTests
{
    [Fact]
    public void Parser_ReadsSupportedProxyUrisWithConfigs()
    {
        const string body = """
            # comment
            trojan://secret@203.0.113.5:443?security=tls#US fast node
            vless://11111111-1111-1111-1111-111111111111@203.0.113.6:8443?security=tls&sni=example.com#DE node
            """;

        var servers = PublicProxyFeedParser.Parse(body, "test feed", "https://example.com/feed");

        Assert.Equal(2, servers.Count);
        var trojan = servers.Single(s => s.HostName == "203.0.113.5");
        Assert.Equal(VpnServer.PublicProxyFeedSource, trojan.Source);
        Assert.Equal("Trojan", trojan.CatalogProtocol);
        Assert.Equal(443, trojan.OpenVpnPort);
        Assert.Equal("US", trojan.CountryShort);
        Assert.Contains("trojan://", trojan.ProxyConfig);
        Assert.True(VpnProtocolPlanner.IsProxyOnlyCatalogEntry(trojan));
        var vless = servers.Single(s => s.HostName == "203.0.113.6");
        Assert.Equal("VLESS", vless.CatalogProtocol);
        Assert.Equal("vless", VpnProtocolPlanner.ProxyProtocolKey(vless));
        Assert.True(VpnProtocolPlanner.IsProxyOnlyCatalogEntry(vless));
    }

    [Fact]
    public void Parser_ReadsBase64SubscriptionBody()
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            "trojan://secret@203.0.113.7:443?security=tls#NL node\n"));

        var servers = PublicProxyFeedParser.Parse(encoded, "test feed", "https://example.com/feed");

        Assert.Single(servers);
        Assert.Equal("203.0.113.7", servers[0].HostName);
        Assert.Equal("Trojan", servers[0].CatalogProtocol);
    }
}
