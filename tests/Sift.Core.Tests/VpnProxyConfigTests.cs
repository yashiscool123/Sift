using System.Text;
using System.Text.Json;
using Sift.Core.Vpn;
using Xunit;

namespace Sift.Core.Tests;

public class VpnProxyConfigTests
{
    [Fact]
    public void ExtractConfigLink_DecodesHtmlAndMakesAbsolute()
    {
        const string html = "<a href=\"/protocols/download.php?protocol=vless&amp;id=abc123\">Download</a>";
        Assert.Equal("https://publicvpnlist.com/protocols/download.php?protocol=vless&id=abc123",
            VpnProxyConfigParser.ExtractConfigLink(html));
        Assert.Null(VpnProxyConfigParser.ExtractConfigLink("<p>No config here</p>"));
    }

    [Fact]
    public void ExtractProxyUri_ReadsFirstSupportedUri()
    {
        const string body = "  vless://uuid@1.2.3.4:443?security=tls#DE | node\n";
        Assert.Equal("vless://uuid@1.2.3.4:443?security=tls#DE | node",
            VpnProxyConfigParser.ExtractProxyUri(body));
        Assert.Equal("https://publicvpnlist.com/protocols/download.php?protocol=vless&id=abc",
            VpnProxyConfigParser.ExtractConfigLink("<a href='https://publicvpnlist.com/protocols/download.php?protocol=vless&amp;id=abc'>x</a>"));
        Assert.Null(VpnProxyConfigParser.ExtractProxyUri("plain text"));
    }

    [Theory]
    [InlineData("VLESS", "vless")]
    [InlineData("Shadowsocks", "shadowsocks")]
    [InlineData("Hysteria2", "hysteria2")]
    [InlineData("VMess", "vmess")]
    [InlineData("Trojan", "trojan")]
    public void ProtocolKey_MapsCatalogLabels(string label, string expected)
    {
        Assert.Equal(expected, VpnProxyConfigParser.ProtocolKey(label));
        Assert.True(VpnProxyConfigParser.IsSupportedProtocol(expected));
    }

    [Fact]
    public void ParseVless_RealityUri_ProducesEngineConfig()
    {
        const string uri = "vless://11111111-2222-3333-4444-555555555555@example.com:443?security=reality&sni=cdn.example.com&pbk=abcDEF&sid=12ab&fp=chrome&type=tcp&flow=xtls-rprx-vision#DE | node";
        var result = VpnProxyConfigParser.Parse(uri);
        Assert.True(result.Success, result.Error);
        Assert.Equal("vless", result.Protocol);
        Assert.Equal("example.com", result.Server);
        Assert.Equal(443, result.Port);
        using var doc = JsonDocument.Parse(result.ConfigJson);
        var root = doc.RootElement;
        Assert.Equal("11111111-2222-3333-4444-555555555555", root.GetProperty("uuid").GetString());
        Assert.Equal("reality", root.GetProperty("security").GetString());
        Assert.Equal("abcDEF", root.GetProperty("publicKey").GetString());
        Assert.Equal("12ab", root.GetProperty("shortId").GetString());
        Assert.Equal("chrome", root.GetProperty("fingerprint").GetString());
        Assert.Equal("DE | node", root.GetProperty("tag").GetString());
    }

    [Fact]
    public void ParseVmess_Base64Json_ProducesEngineConfig()
    {
        const string json = "{\"v\":\"2\",\"ps\":\"JP node\",\"add\":\"jp.example.com\",\"port\":\"8443\",\"id\":\"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee\",\"aid\":\"0\",\"net\":\"ws\",\"type\":\"none\",\"host\":\"cdn.example.com\",\"path\":\"/ws\",\"tls\":\"tls\",\"sni\":\"sni.example.com\"}";
        var uri = "vmess://" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var result = VpnProxyConfigParser.Parse(uri);
        Assert.True(result.Success, result.Error);
        Assert.Equal("vmess", result.Protocol);
        Assert.Equal("jp.example.com", result.Server);
        Assert.Equal(8443, result.Port);
        using var doc = JsonDocument.Parse(result.ConfigJson);
        var root = doc.RootElement;
        Assert.Equal("tls", root.GetProperty("tls").GetString());
        Assert.Equal("ws", root.GetProperty("network").GetString());
        Assert.Equal("/ws", root.GetProperty("wsPath").GetString());
        Assert.Equal("sni.example.com", root.GetProperty("sni").GetString());
    }

    [Fact]
    public void ParseTrojan_WebSocketUri_ProducesEngineConfig()
    {
        var result = VpnProxyConfigParser.Parse("trojan://secret-pass@trojan.example.com:443?type=ws&path=%2Fws&sni=cdn.example.com&allowInsecure=1#US");
        Assert.True(result.Success, result.Error);
        Assert.Equal("trojan", result.Protocol);
        using var doc = JsonDocument.Parse(result.ConfigJson);
        var root = doc.RootElement;
        Assert.Equal("secret-pass", root.GetProperty("password").GetString());
        Assert.Equal("/ws", root.GetProperty("wsPath").GetString());
        Assert.True(root.GetProperty("allowInsecure").GetBoolean());
    }

    [Fact]
    public void ParseShadowsocks_Sip002AndLegacy_ProduceEngineConfig()
    {
        var userInfo = Convert.ToBase64String(Encoding.UTF8.GetBytes("aes-256-gcm:pass123"));
        var uri = $"ss://{userInfo}@ss.example.com:8388?security=tls&sni=ss.example.com#SG";
        var result = VpnProxyConfigParser.Parse(uri);
        Assert.True(result.Success, result.Error);
        Assert.Equal("shadowsocks", result.Protocol);
        using var doc = JsonDocument.Parse(result.ConfigJson);
        var root = doc.RootElement;
        Assert.Equal("aes-256-gcm", root.GetProperty("method").GetString());
        Assert.Equal("pass123", root.GetProperty("password").GetString());
        Assert.Equal("tls", root.GetProperty("security").GetString());

        var legacy = "ss://" + Convert.ToBase64String(Encoding.UTF8.GetBytes("chacha20-ietf-poly1305:pw@legacy.example.com:9000")) + "#Legacy";
        var legacyResult = VpnProxyConfigParser.Parse(legacy);
        Assert.True(legacyResult.Success, legacyResult.Error);
        Assert.Equal("legacy.example.com", legacyResult.Server);
        Assert.Equal(9000, legacyResult.Port);
    }

    [Fact]
    public void ParseHysteria2_Uri_ProducesEngineConfig()
    {
        var result = VpnProxyConfigParser.Parse("hysteria2://authpass@hy.example.com:443?sni=hy.example.com&insecure=1&obfs=salamander&obfs-password=obfspw#FI");
        Assert.True(result.Success, result.Error);
        Assert.Equal("hysteria2", result.Protocol);
        using var doc = JsonDocument.Parse(result.ConfigJson);
        var root = doc.RootElement;
        Assert.Equal("authpass", root.GetProperty("password").GetString());
        Assert.Equal("salamander", root.GetProperty("obfs").GetString());
        Assert.Equal("obfspw", root.GetProperty("obfsPassword").GetString());
        Assert.True(root.GetProperty("allowInsecure").GetBoolean());
    }

    [Fact]
    public void Parse_InvalidInput_ReturnsError()
    {
        Assert.False(VpnProxyConfigParser.Parse("").Success);
        Assert.False(VpnProxyConfigParser.Parse("not-a-uri").Success);
        Assert.False(VpnProxyConfigParser.Parse("wireguard://key@host:51820").Success);
        Assert.False(VpnProxyConfigParser.Parse("vless://@host:443").Success);
    }
}
