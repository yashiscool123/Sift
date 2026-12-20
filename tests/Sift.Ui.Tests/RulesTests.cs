namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class RulesTests
{
    [Fact]
    public void AddRule_ValidatesPreview_SavesAndPersists()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings, "[]");
        app.WaitText("Not connected");

        app.SelectListItem("Domain Rules");
        app.WaitButton("Add domain rule");
        app.WaitText("No blocklist rules yet.");

        app.ClickButton("Add domain rule");
        app.WaitText("Add Blocklist Rule");
        app.WaitText("HOST-SUFFIX,<param>,REJECT");

        // Empty parameter must show an error and save nothing.
        app.ClickButton("Save");
        app.WaitText("Enter a domain name.");
        Assert.True(app.HasText("Add Blocklist Rule"));

        // The preview shows the raw parameter; Save stores the normalized domain.
        app.SetText("Rule parameter", "https://Example.COM/path");
        app.WaitText("HOST-SUFFIX,https://Example.COM/path,REJECT");
        app.WaitTextGone("Enter a domain name.");

        app.ClickButton("Save");
        app.WaitText("Rule saved.");
        app.WaitTextGone("Add Blocklist Rule");
        app.WaitText("HOST-SUFFIX,example.com,REJECT");
        app.WaitButton("Delete rule");
        app.WaitFor(() => app.ReadDataFile("rules.json").Contains("example.com"), "rule written to rules.json");
    }

    [Fact]
    public void DeleteRule_AsksForConfirm_ThenRemovesIt()
    {
        const string rules = """
            [
              {
                "Id": "11111111111111111111111111111111",
                "List": "Blocklist",
                "Type": "HOST-SUFFIX",
                "Param": "example.com",
                "Policy": "REJECT",
                "TargetApp": "",
                "Enabled": true,
                "CreatedUtc": "2026-12-19T00:00:00+00:00"
              }
            ]
            """;
        using var app = AppSession.Launch(AppSession.SeededSettings, rules);
        app.WaitText("Not connected");

        app.SelectListItem("Domain Rules");
        app.WaitText("HOST-SUFFIX,example.com,REJECT");
        app.WaitText("1 rule");

        // Cancel keeps the rule.
        app.ClickButton("Delete rule");
        app.WaitText("Delete the rule HOST-SUFFIX,example.com,REJECT?");
        app.ClickButton("Cancel");
        app.WaitTextGone("Delete the rule HOST-SUFFIX,example.com,REJECT?");
        app.WaitText("HOST-SUFFIX,example.com,REJECT");

        // Confirm removes it.
        app.ClickButton("Delete rule");
        app.WaitText("Delete the rule HOST-SUFFIX,example.com,REJECT?");
        app.ClickButton("Delete");
        app.WaitText("Rule deleted.");
        app.WaitTextGone("Delete the rule HOST-SUFFIX,example.com,REJECT?");
        app.WaitText("No blocklist rules yet.");
        app.WaitFor(() => !app.ReadDataFile("rules.json").Contains("example.com"), "rule removed from rules.json");
    }
}
