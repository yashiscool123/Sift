using Sift.Core.Vpn;

namespace Sift.Core.Tests;

public class VpnPrerequisiteTests
{
    private static VpnServer OpenVpnServer() => new()
    {
        Id = "public-1",
        HostName = "203.0.113.9",
        IP = "203.0.113.9",
        SupportsOpenVpn = true,
        HasOpenVpnConfig = true,
        OpenVpnConfig = "client\nremote 203.0.113.9 1194 udp\n",
    };

    [Fact]
    public void MissingTool_OpenVpnConfigWithoutClient_ReturnsOpenVpn()
    {
        var server = OpenVpnServer();

        Assert.Equal(
            VpnProtocol.OpenVpn,
            VpnProtocolPlanner.MissingTool(server, null, hasOpenVpnTool: false, hasSoftEtherTool: false));
        Assert.Null(VpnProtocolPlanner.MissingTool(server, null, hasOpenVpnTool: true, hasSoftEtherTool: false));
        Assert.True(VpnProtocolPlanner.CanAutoInstall(VpnProtocol.OpenVpn));
    }

    [Fact]
    public void MissingTool_BuiltInProtocol_DoesNotRequestClient()
    {
        var server = OpenVpnServer();
        server.SupportsSstp = true;
        server.HostName = "public-1.opengw.net";

        Assert.Null(VpnProtocolPlanner.MissingTool(server, null, hasOpenVpnTool: false, hasSoftEtherTool: false));
    }

    [Fact]
    public void MissingTool_PreferredWireGuard_ReturnsWireGuardOnlyWhenMissing()
    {
        var server = new VpnServer
        {
            Id = "custom-1",
            HostName = "198.51.100.20",
            IP = "198.51.100.20",
            SupportsWireGuard = true,
            WireGuardConfig = "[Interface]\nPrivateKey = x\n[Peer]\nEndpoint = 198.51.100.20:51820\n",
        };

        Assert.Equal(
            VpnProtocol.WireGuard,
            VpnProtocolPlanner.MissingTool(server, VpnProtocol.WireGuard, hasOpenVpnTool: false, hasSoftEtherTool: false, hasWireGuardTool: false));
        Assert.Null(VpnProtocolPlanner.MissingTool(server, VpnProtocol.WireGuard, hasOpenVpnTool: false, hasSoftEtherTool: false, hasWireGuardTool: true));
        Assert.True(VpnProtocolPlanner.CanAutoInstall(VpnProtocol.WireGuard));
    }

    [Fact]
    public void MissingTool_SoftEther_IsNotAutoInstalled()
    {
        var server = new VpnServer { Id = "gate-1", IP = "203.0.113.5", SupportsSoftEther = true };

        Assert.Equal(
            VpnProtocol.SoftEther,
            VpnProtocolPlanner.MissingTool(server, null, hasOpenVpnTool: false, hasSoftEtherTool: false));
        Assert.False(VpnProtocolPlanner.CanAutoInstall(VpnProtocol.SoftEther));
        Assert.False(VpnProtocolPlanner.CanAutoInstall(VpnProtocol.Sstp));
    }

    [Fact]
    public void InstallerCatalog_ParsesLatestOfficialLinks()
    {
        const string openVpnHtml =
            "<a href='https://swupdate.openvpn.org/community/releases/OpenVPN-2.6.24-I001-amd64.msi'>old</a>" +
            "<a href='https://swupdate.openvpn.org/community/releases/OpenVPN-2.7.10-I001-amd64.msi'>new</a>" +
            "<a href='https://swupdate.openvpn.org/community/releases/OpenVPN-2.7.10-I002-amd64.msi'>rev</a>";
        const string wireGuardHtml =
            "<a href='wireguard-amd64-1.1.msi'>old</a>" +
            "<a href='wireguard-amd64-1.1.1.msi'>new</a>" +
            "<a href='wireguard-arm64-1.1.1.msi'>arm</a>";

        Assert.Equal(
            "https://swupdate.openvpn.org/community/releases/OpenVPN-2.7.10-I002-amd64.msi",
            VpnInstallerCatalog.ParseOpenVpnInstallerUrl(openVpnHtml, "amd64"));
        Assert.Equal(
            "https://download.wireguard.com/windows-client/wireguard-amd64-1.1.1.msi",
            VpnInstallerCatalog.ParseWireGuardInstallerUrl(wireGuardHtml, "amd64"));
        Assert.Equal(
            "https://download.wireguard.com/windows-client/wireguard-arm64-1.1.1.msi",
            VpnInstallerCatalog.ParseWireGuardInstallerUrl(wireGuardHtml, "arm64"));
        Assert.Null(VpnInstallerCatalog.ParseOpenVpnInstallerUrl("no links", "amd64"));
        Assert.Contains("OpenVPN-", VpnInstallerCatalog.OpenVpnFallbackUrl("amd64"));
        Assert.Contains("wireguard-amd64-", VpnInstallerCatalog.WireGuardFallbackUrl("amd64"));
    }

    [Fact]
    public void InstallerSignature_PublisherMatch_IsExact()
    {
        Assert.True(InstallerSignatureVerifier.IsExpectedPublisher(
            "OpenVPN Inc.", VpnInstallerCatalog.OpenVpnPublishers));
        Assert.True(InstallerSignatureVerifier.IsExpectedPublisher(
            "WireGuard LLC", VpnInstallerCatalog.WireGuardPublishers));
        Assert.False(InstallerSignatureVerifier.IsExpectedPublisher(
            "OpenVPN Inc. Evil", VpnInstallerCatalog.OpenVpnPublishers));
        Assert.False(InstallerSignatureVerifier.IsExpectedPublisher(
            "Microsoft Windows", VpnInstallerCatalog.WireGuardPublishers));
    }

    [Fact]
    public void InstallerSignature_UnsignedFile_ReturnsRealTrustError()
    {
        var path = Path.Combine(Path.GetTempPath(), "sift-unsigned-" + Guid.NewGuid().ToString("N") + ".msi");
        File.WriteAllBytes(path, new byte[4096]);
        try
        {
            var result = InstallerSignatureVerifier.VerifyVpnMsi(path, VpnProtocol.OpenVpn);
            Assert.False(result.Success);
            Assert.Contains("Authenticode", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("0x", result.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void InstallerSignature_MissingFile_ShowsActualError()
    {
        var path = Path.Combine(Path.GetTempPath(), "sift-missing-" + Guid.NewGuid().ToString("N") + ".msi");
        var result = InstallerSignatureVerifier.VerifyVpnMsi(path, VpnProtocol.WireGuard);
        Assert.False(result.Success);
        Assert.Contains("not found", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(path, result.Message);
    }
}
