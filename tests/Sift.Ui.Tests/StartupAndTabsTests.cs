namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class StartupAndTabsTests
{
    [Fact]
    public void Onboarding_AllSteps_FinishOnHome()
    {
        using var app = AppSession.Launch();

        app.WaitText("Block ads on this PC");
        app.WaitText("Step 1 of 7");

        app.ClickButton("Next");
        app.WaitText("Choose a DNS server");
        app.WaitText("Step 2 of 7");

        app.ClickButton("Next");
        app.WaitText("Background protection");
        app.WaitText("Step 3 of 7");

        app.ClickButton("Next");
        app.WaitText("Notifications");
        app.WaitText("Step 4 of 7");

        app.ClickButton("Next");
        app.WaitText("Keep protection running");
        app.WaitText("Step 5 of 7");

        app.ClickButton("Next");
        app.WaitText("Help improve Sift");
        app.WaitText("Step 6 of 7");
        app.SelectRadio("No, thanks");

        app.ClickButton("Next");
        app.WaitText("You're all set");
        app.WaitText("Step 7 of 7");

        app.ClickButton("Get Started");
        app.WaitText("Not connected");
        app.WaitTextGone("You're all set");
        app.WaitFor(() => app.ReadDataFile("settings.json").Contains("\"OnboardingCompleted\": true"),
            "onboarding completion saved to settings.json");
    }

    [Fact]
    public void Onboarding_Skip_GoesStraightToHome()
    {
        using var app = AppSession.Launch();
        app.WaitText("Block ads on this PC");

        app.ClickButton("Skip onboarding");

        app.WaitText("Not connected");
        app.WaitTextGone("Step 1 of 7");
        app.WaitFor(() => !app.HasButton("Skip onboarding"), "onboarding view to close");
    }

    [Fact]
    public void Startup_WithSavedSettings_StartsOnHome()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);

        app.WaitText("Not connected");
        app.WaitButton("Set up protection");
        app.WaitFor(() => app.IsListItemSelected("Home"), "Home tab selected");
        Assert.False(app.HasButton("Skip onboarding"));
    }

    [Fact]
    public void Tabs_Switch_ShowsEachPage()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings);
        app.WaitText("Not connected");

        app.SelectListItem("Filter");
        app.WaitText("SEARCH FILTER LISTS");
        app.WaitFor(() => app.IsListItemSelected("Filter"), "Filter tab selected");
        app.WaitTextGone("Not connected");

        app.SelectListItem("Firewall");
        app.WaitText("How Windows differs");
        app.WaitFor(() => app.IsListItemSelected("Firewall"), "Firewall tab selected");
        app.WaitTextGone("SEARCH FILTER LISTS");

        app.SelectListItem("Domain Rules");
        app.WaitButton("Add domain rule");
        app.WaitFor(() => app.IsListItemSelected("Domain Rules"), "Domain Rules tab selected");
        app.WaitTextGone("How Windows differs");

        app.SelectListItem("Settings");
        app.WaitButton("DNS Server");
        app.WaitFor(() => app.IsListItemSelected("Settings"), "Settings tab selected");
        app.WaitFor(() => !app.HasButton("Add domain rule"), "Domain Rules page to close");

        app.SelectListItem("Home");
        app.WaitText("Not connected");
        app.WaitFor(() => app.IsListItemSelected("Home"), "Home tab selected again");
        app.WaitFor(() => !app.HasButton("DNS Server"), "Settings page to close");
    }
}
