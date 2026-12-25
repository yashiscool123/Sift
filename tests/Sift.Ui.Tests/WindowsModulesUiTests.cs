using Xunit;

namespace Sift.Ui.Tests;

[Collection("ui")]
public class WindowsModulesUiTests
{
    [Fact]
    public void Settings_NewWindowsPages_OpenWithoutAdminPrompt()
    {
        using var app = AppSession.Launch(AppSession.CompactSettings);
        app.WaitText("Not connected");
        app.SelectListItem("Settings");

        app.WaitButton("System protection");
        app.ClickButton("System protection");
        app.WaitText("SERVICE STATUS");
        app.WaitTextContaining("SiftProtection");
        app.WaitButton("Install and enable system protection");
        app.ClickButton("Back to Settings");

        app.WaitButton("HTTPS Filtering (BETA)");
        app.ClickButton("HTTPS Filtering (BETA)");
        app.WaitText("Local HTTP/HTTPS filtering proxy, user root certificate and Windows proxy settings.");
        app.WaitTextContaining("HTTPS filtering is off");
        app.WaitText("Root certificate: not installed in current user trusted root store.");
        app.ClickButton("Back to Settings");

        app.WaitButton("Tailscale");
        app.ClickButton("Tailscale");
        app.WaitText("Front end for the installed Tailscale CLI (tailscale.exe).");
        app.WaitText("PEERS & EXIT NODES");
        app.WaitTextContaining("Tailscale");
    }

    [Fact]
    public void Settings_AutoUpdateRows_AreShownForFiltersAndVpn()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");
        app.SelectListItem("Settings");

        app.WaitButton("Enable auto-update");
        app.WaitButton("Update frequency");
        app.WaitButton("Enable VPN auto-update");
        app.WaitButton("VPN update frequency");
        app.WaitButton("VPN update notifications");
        app.ClickButton("VPN update frequency");
        app.WaitText("VPN update frequency");
        app.WaitText("How often Sift refreshes the VPN and proxy catalogs when Enable VPN auto-update is on. Updates run at app start, on the app timer and from a background Windows task.");
    }
}
