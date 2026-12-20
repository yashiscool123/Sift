using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public sealed class CustomVpnProfileTests
{
    [Fact]
    public void Parser_ImportsWireGuardProfileAndSelectsWireGuardOnlyWithTool()
    {
        const string text = """
            [Interface]
            PrivateKey = private-key-value
            Address = 10.8.0.2/32
            DNS = 1.1.1.1

            [Peer]
            PublicKey = peer-public-key
            Endpoint = vpn.example.test:51820
            AllowedIPs = 0.0.0.0/0
            """;

        var result = CustomVpnProfileParser.Parse(text, "Work Tunnel.conf", ".conf");

        Assert.Null(result.Error);
        var profile = Assert.IsType<VpnServer>(result.Profile);
        Assert.True(profile.IsCustomProfile);
        Assert.True(profile.SupportsWireGuard);
        Assert.Equal("Work Tunnel", profile.ProfileName);
        Assert.Equal("vpn.example.test", profile.IP);
        Assert.Equal("vpn.example.test", profile.HostName);
        Assert.Equal("WireGuard", profile.Operator);
        Assert.Contains("PrivateKey", profile.WireGuardConfig);
        Assert.Equal("WireGuard", profile.ProtocolList);

        Assert.Empty(VpnProtocolPlanner.Select(profile, hasOpenVpnTool: true, hasSoftEtherTool: true));
        Assert.Equal([VpnProtocol.WireGuard],
            VpnProtocolPlanner.Select(profile, hasOpenVpnTool: false, hasSoftEtherTool: false, hasWireGuardTool: true));
    }

    [Fact]
    public void Parser_ImportsOpenVpnProfileAndRejectsIncompleteProfiles()
    {
        const string openVpn = """
            client
            dev tun
            remote vpn.example.test 443
            <ca>
            cert-data
            </ca>
            """;

        var result = CustomVpnProfileParser.Parse(openVpn, "Office.ovpn", ".ovpn");

        Assert.Null(result.Error);
        var profile = Assert.IsType<VpnServer>(result.Profile);
        Assert.True(profile.IsCustomProfile);
        Assert.True(profile.SupportsOpenVpn);
        Assert.True(profile.HasOpenVpnConfig);
        Assert.Equal("vpn.example.test", profile.OpenVpnRemote);
        Assert.Equal(443, profile.OpenVpnPort);
        Assert.Equal("Office", profile.ProfileName);
        Assert.Equal([VpnProtocol.OpenVpn],
            VpnProtocolPlanner.Select(profile, hasOpenVpnTool: true, hasSoftEtherTool: false, hasWireGuardTool: true));

        var badWireGuard = CustomVpnProfileParser.Parse("[Interface]\nPrivateKey = key\nAddress = 10.0.0.2/32\n", "Bad.conf", ".conf");
        Assert.Null(badWireGuard.Profile);
        Assert.Contains("Peer", badWireGuard.Error);

        var badOpenVpn = CustomVpnProfileParser.Parse("client\ndev tun\n", "Bad.ovpn", ".ovpn");
        Assert.Null(badOpenVpn.Profile);
        Assert.Contains("remote", badOpenVpn.Error);

        var badPort = CustomVpnProfileParser.Parse("client\nremote vpn.example.test 70000\n", "BadPort.ovpn", ".ovpn");
        Assert.Null(badPort.Profile);
        Assert.Contains("65535", badPort.Error);

        var badEndpoint = CustomVpnProfileParser.Parse(
            "[Interface]\nPrivateKey = key\nAddress = 10.0.0.2/32\n[Peer]\nPublicKey = peer\nEndpoint = vpn.example.test\n",
            "BadEndpoint.conf", ".conf");
        Assert.Null(badEndpoint.Profile);
        Assert.Contains("Endpoint", badEndpoint.Error);
    }

    [Fact]
    public void Store_MergeAndPurgeKeepCustomProfiles()
    {
        var custom = CustomVpnProfileParser.Parse(
            "[Interface]\nPrivateKey = key\nAddress = 10.0.0.2/32\n[Peer]\nPublicKey = peer\nEndpoint = vpn.example.test:51820\n",
            "Home", ".conf").Profile!;
        var gate = new VpnServer { Id = "192.0.2.1", IP = "192.0.2.1", CountryLong = "Japan", IsOnline = false };

        var merged = VpnServerStore.Merge([custom, gate], []);

        Assert.Equal(2, merged.Count);
        var keptCustom = merged.Single(s => s.IsCustomProfile);
        Assert.Equal("", keptCustom.CatalogNote);
        Assert.Equal("Home", keptCustom.ProfileName);
        Assert.Single(merged, s => s.Id == gate.Id && s.CatalogNote == "Not in latest VPN Gate list");

        var path = Path.Combine(Path.GetTempPath(), "sift-vpn-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new VpnServerStore(path);
            custom.IsOnline = false;
            store.Save([custom]);
            Assert.Equal(0, store.PurgeNonWorking([custom.Id]));
            store.Save([custom]);
            Assert.Equal(0, store.PurgeNonWorking());
            Assert.Single(store.Load(), s => s.IsCustomProfile);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task Scanner_LeavesCustomProfileUnchanged()
    {
        var custom = CustomVpnProfileParser.Parse(
            "client\nremote vpn.example.test 443\n", "Office", ".ovpn").Profile!;
        custom.ScanNote = "old";

        var scanned = await VpnServerScanner.ScanOneAsync(custom);

        Assert.True(scanned.IsCustomProfile);
        Assert.Equal("Imported profile", scanned.ScanNote);
        Assert.Equal("vpn.example.test", scanned.IP);
        Assert.Equal("Office", scanned.ProfileName);
        Assert.Null(scanned.LastCheckedUtc);
    }
}
