using FlaUI.Core.Definitions;

namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class CompactLayoutTests
{
    [Fact]
    public void CompactWindow_UsesBottomNav_AndSettingsDrillDown()
    {
        using var app = AppSession.Launch(AppSession.CompactSettings);

        app.WaitText("Not connected");
        app.WaitFor(() => app.Window.FindFirstDescendant(cf => cf.ByAutomationId("BottomNavBox")) is not null,
            "bottom navigation bar");
        app.WaitFor(() => app.Window.FindFirstDescendant(cf => cf.ByAutomationId("RailNavBox")) is null,
            "side rail to be hidden");

        app.SelectListItem("Settings");
        app.WaitButton("ML Domain Classifier");
        app.WaitButton("DNS Server");
        app.WaitFor(() => !app.HasButton("Back to Settings"), "settings list without a detail pane");

        app.ClickButton("ML Domain Classifier");
        app.WaitButton("Back to Settings");
        app.WaitText("Evaluated");
        app.WaitFor(() => !app.HasButton("DNS Server"), "compact detail to replace the settings list");

        app.ClickButton("Back to Settings");
        app.WaitTextGone("Evaluated");
        app.WaitButton("DNS Server");
        app.WaitFor(() => app.Window.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("Back to Settings"))) is null,
            "back button to disappear after returning to the list");
    }
}
