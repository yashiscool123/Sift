namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class EngineTests
{
    [Fact]
    public void Home_StartAndStopLocalFiltering_ShowsRealState()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);

        app.WaitText("Not connected");
        app.WaitButton("Start filtering");
        Assert.False(app.HasText("Local filtering active"));

        app.ClickButton("Start filtering");

        app.WaitText("Local filtering active", 15000);
        app.WaitButton("Stop filtering");
        app.WaitText("Local DNS · 127.0.0.1:53053 · running", 5000);
        Assert.False(app.HasText("Not connected"));

        app.ClickButton("Stop filtering");

        app.WaitText("Not connected", 15000);
        app.WaitButton("Start filtering");
        app.WaitText("Local DNS · not running", 5000);
    }

    [Fact]
    public void RuleChange_WhileRunning_RestartsLocalEngineWithNewRules()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.ClickButton("Start filtering");
        app.WaitText("Local filtering active", 15000);

        app.SelectListItem("Domain Rules");
        app.WaitButton("Add domain rule");
        app.ClickButton("Add domain rule");
        app.WaitText("Add Blocklist Rule");
        app.SetText("Rule parameter", "example.org");
        app.ClickButton("Save");

        app.WaitText("Local filtering restarted with new rules.", 15000);
        app.WaitFor(() => app.ReadDataFile("engine-rules.txt").Contains("HOST-SUFFIX,example.org,REJECT"),
            "engine rule file to contain the new rule");
    }

    [Fact]
    public void Home_QuickActions_IncludeAndroidStyleOptions_AndRealPause()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.WaitButton("Test ad blocking");
        app.WaitButton("DNS leak test");
        app.WaitButton("Domain Rules");
        app.WaitButton("System protection");
        app.WaitButton("VPN servers");
        app.WaitButton("Browser");
        app.WaitButton("Statistics");
        app.WaitButton("Logs");
        app.WaitButton("Pause 15 min");
        Assert.False(app.Find(FlaUI.Core.Definitions.ControlType.Button, "Pause 15 min")!.IsEnabled);

        app.ClickButton("Start filtering");
        app.WaitText("Local filtering active", 15000);
        app.ClickButton("Pause 15 min");
        app.WaitText("Paused", 15000);
        app.WaitButton("Resume filtering");
        app.WaitTextGone("Local filtering active");

        app.ClickButton("Resume filtering");
        app.WaitText("Local filtering active", 15000);
        app.WaitButton("Pause 15 min");
        app.ClickButton("Stop filtering");
        app.WaitText("Not connected", 15000);
    }
}
