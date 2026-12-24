namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class DialogsTests
{
    [Fact]
    public void DnsResponseSheet_RejectsBadIp_SavesGoodIp()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.SelectListItem("Settings");
        app.WaitButton("DNS Server");
        app.ClickButton("DNS Server");
        app.WaitText("BUILT-IN PROVIDERS");
        app.WaitButton("Change DNS response type");

        app.ClickButton("Change DNS response type");
        app.WaitText("Choose the answer for a blocked domain. It applies when filtering is active.");
        app.WaitText("DNS response type");

        app.SelectRadio("Custom IP");
        app.SetText("Blocked IP address", "300.1.1.1");
        app.ClickButton("Save");
        app.WaitText("Enter a valid IPv4 address, for example 0.0.0.0.");
        app.WaitFor(() => app.HasText("DNS response type"), "sheet to stay open after a bad IP");

        app.SetText("Blocked IP address", "0.0.0.0");
        app.ClickButton("Save");
        app.WaitText("DNS response type saved.");
        app.WaitTextGone("Choose the answer for a blocked domain. It applies when filtering is active.");
        app.WaitFor(() => app.ReadDataFile("settings.json").Contains("0.0.0.0"), "custom blocked IP saved to settings.json");
    }

    [Fact]
    public void ResetSettings_Dialog_CancelKeeps_ConfirmResets()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.SelectListItem("Settings");
        app.WaitButton("Reset settings");

        // Cancel closes the dialog and keeps the saved dark theme.
        app.ClickButton("Reset settings");
        app.WaitText("Restore all settings to their defaults? Your saved domain rules are not deleted.");
        app.WaitButton("Reset");
        app.ClickButton("Cancel");
        app.WaitTextGone("Restore all settings to their defaults? Your saved domain rules are not deleted.");
        Assert.Contains("\"ThemeMode\": \"Dark\"", app.ReadDataFile("settings.json"));

        // Confirm resets settings to defaults.
        app.ClickButton("Reset settings");
        app.WaitText("Restore all settings to their defaults? Your saved domain rules are not deleted.");
        app.ClickButton("Reset");
        app.WaitText("Settings reset to defaults.");
        app.WaitTextGone("Restore all settings to their defaults? Your saved domain rules are not deleted.");
        app.WaitFor(() => app.ReadDataFile("settings.json").Contains("\"ThemeMode\": \"System\""),
            "settings.json to return to the default theme");
    }

    [Fact]
    public void SystemDns_OnboardingAndSettings_ShowResolvedDnsNotZeroIp()
    {
        using var app = AppSession.Launch();
        app.WaitText("Block ads on this PC");
        app.ClickButton("Next");
        app.WaitText("Choose a DNS server");
        app.WaitTextContaining("System Default");
        Assert.False(app.HasTextContaining("0.0.0.0"));

        app.ClickButton("Skip onboarding");
        app.WaitText("Not connected");
        app.SelectListItem("Settings");
        app.WaitButton("DNS Server");
        app.ClickButton("DNS Server");
        app.WaitText("BUILT-IN PROVIDERS");
        app.WaitTextContaining("System Default");
        Assert.False(app.HasTextContaining("0.0.0.0"));
        app.WaitFor(() => app.Window.FindAllDescendants().Any(e =>
        {
            var text = e.Properties.Name.ValueOrDefault ?? "";
            return e.ControlType == FlaUI.Core.Definitions.ControlType.Text &&
                   System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(?!0\.0\.0\.0\b)\d{1,3}(?:\.\d{1,3}){3}\b");
        }), "resolved non-0.0.0.0 system DNS IPv4 address");
    }
}
