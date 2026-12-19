namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class EngineTests
{
    [Fact]
    public void Home_StartAndStopLocalTest_ShowsRealState()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);

        app.WaitText("Not connected");
        app.WaitButton("Start local test");
        Assert.False(app.HasText("Local test mode"));

        app.ClickButton("Start local test");

        app.WaitText("Local test mode", 15000);
        app.WaitButton("Stop local test");
        app.WaitText("Local DNS · 127.0.0.1:53053 · running", 5000);
        Assert.False(app.HasText("Not connected"));

        app.ClickButton("Stop local test");

        app.WaitText("Not connected", 15000);
        app.WaitButton("Start local test");
        app.WaitText("Local DNS · not running", 5000);
    }

    [Fact]
    public void RuleChange_WhileRunning_RestartsLocalEngineWithNewRules()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.ClickButton("Start local test");
        app.WaitText("Local test mode", 15000);

        app.SelectListItem("Domain Rules");
        app.WaitButton("Add domain rule");
        app.ClickButton("Add domain rule");
        app.WaitText("Add Blocklist Rule");
        app.SetText("Rule parameter", "example.org");
        app.ClickButton("Save");

        app.WaitText("Local test restarted with new rules.", 15000);
        app.WaitFor(() => app.ReadDataFile("engine-rules.txt").Contains("HOST-SUFFIX,example.org,REJECT"),
            "engine rule file to contain the new rule");
    }
}
