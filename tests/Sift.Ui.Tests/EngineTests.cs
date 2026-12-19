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
}
