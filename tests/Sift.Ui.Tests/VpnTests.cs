namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class VpnTests
{
    private const string SeededVpn = """
        [
          {
            "Id": "203.0.113.10",
            "HostName": "public-vpn-1",
            "IP": "203.0.113.10",
            "Score": 2500000,
            "ApiPingMs": 12,
            "SpeedMbps": 180.5,
            "CountryLong": "Japan",
            "CountryShort": "JP",
            "Sessions": 120,
            "UptimeDays": 56.4,
            "TotalUsers": 34598869,
            "TotalTrafficGb": 1723281,
            "LogPolicy": "2weeks",
            "Operator": "Test operator",
            "SupportsL2tp": true,
            "SupportsOpenVpn": true,
            "SupportsSstp": true,
            "SupportsSoftEther": true,
            "IsOnline": true,
            "LatencyMs": 42,
            "ScanNote": "TCP 443 open (42 ms)",
            "LastCheckedUtc": "2026-12-19T17:30:00+00:00"
          },
          {
            "Id": "198.51.100.20",
            "HostName": "public-vpn-2",
            "IP": "198.51.100.20",
            "Score": 1500000,
            "ApiPingMs": 30,
            "SpeedMbps": 50,
            "CountryLong": "Germany",
            "CountryShort": "DE",
            "Sessions": 40,
            "UptimeDays": 10,
            "TotalUsers": 1000,
            "TotalTrafficGb": 20,
            "LogPolicy": "1week",
            "Operator": "Other operator",
            "SupportsL2tp": false,
            "SupportsOpenVpn": false,
            "IsOnline": false,
            "ScanNote": "No reply"
          }
        ]
        """;

    private static string SeededSettingsWithProxyTab => AppSession.SeededSettings
        .Replace("\"WindowMaximized\": false", "\"WindowMaximized\": false,\n  \"SecondaryTab\": \"Proxy\"");

    [Fact]
    public void ProxyTab_ShowsSeededCatalogRowsAndStatus()
    {
        using var app = AppSession.Launch(SeededSettingsWithProxyTab, vpnJson: SeededVpn);

        app.WaitText("Not connected");
        app.SelectListItem("Proxy");
        app.WaitText("Proxy & VPN");
        app.WaitText("VPN STATUS");
        app.WaitText("Not connected");
        app.WaitText("Internet check runs after connect.");
        app.WaitText("Japan · 203.0.113.10");
        app.WaitText("Germany · 198.51.100.20");
        app.WaitTextContaining("Scan: online · 42 ms");
        app.WaitTextContaining("L2TP/IPsec · OpenVPN · SSTP · SSL-VPN");
        app.WaitTextContaining("2 VPN Gate servers · 1 SSTP · 1 L2TP · 1 OpenVPN · 1 SSL-VPN");
        app.WaitTextContaining("Connect with: SSTP");
        app.WaitButton("Disconnect");
        Assert.True(app.Find(FlaUI.Core.Definitions.ControlType.Button, "Connect")!.IsEnabled);
        Assert.False(app.Find(FlaUI.Core.Definitions.ControlType.Button, "No protocol")!.IsEnabled);
        Assert.True(app.Find(FlaUI.Core.Definitions.ControlType.Button, "Resolve & connect all")!.IsEnabled);
        Assert.False(app.HasButton("Stop trying"));
    }

    [Fact]
    public void ProxyTab_SearchAndFilter_UpdateServerList()
    {
        using var app = AppSession.Launch(SeededSettingsWithProxyTab, vpnJson: SeededVpn);
        app.SelectListItem("Proxy");
        app.WaitText("Japan · 203.0.113.10");

        app.SetText("Search VPN servers", "Germany");
        app.WaitFor(() => app.HasText("Germany · 198.51.100.20") && !app.HasText("Japan · 203.0.113.10"),
            "search to show only Germany");

        app.SetText("Search VPN servers", "");
        app.WaitText("Japan · 203.0.113.10");
        app.SelectListItem("L2TP");
        app.WaitFor(() => app.HasText("Japan · 203.0.113.10") && !app.HasText("Germany · 198.51.100.20"),
            "L2TP filter to hide servers without L2TP");

        app.SelectListItem("SSTP");
        app.WaitFor(() => app.HasText("Japan · 203.0.113.10") && !app.HasText("Germany · 198.51.100.20"),
            "SSTP filter to hide servers without SSTP");

        app.SelectListItem("L2TP/IPsec");
        app.WaitTextContaining("Connect with: L2TP/IPsec");
        app.SelectListItem("Auto");
        app.WaitTextContaining("Connect with: SSTP");
        app.SelectListItem("Online");
        app.WaitFor(() => app.HasText("Japan · 203.0.113.10") && !app.HasText("Germany · 198.51.100.20"),
            "Online filter to show only online servers");
    }

    [Fact]
    public void Settings_ProxyAndVpnRow_OpensVpnPage()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings, vpnJson: SeededVpn);
        app.WaitText("Not connected");
        app.SelectListItem("Settings");
        app.WaitButton("Proxy & VPN");
        app.ClickButton("Proxy & VPN");

        app.WaitText("Free public VPN Gate servers");
        app.WaitText("VPN STATUS");
        app.WaitText("Japan · 203.0.113.10");
        app.WaitText("How the VPN works");
    }
}
