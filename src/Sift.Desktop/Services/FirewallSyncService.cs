using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

/// <summary>Saves desired firewall rules and applies them through the UAC admin helper.</summary>
public static class FirewallSyncService
{
    public static async Task<SystemActionResult> ApplyAsync(AppState app, List<FirewallRule> rules, List<FirewallRule> previous)
    {
        app.FirewallRules.Save(rules);
        if (!app.Settings.FirewallEnabled)
            return new SystemActionResult(true, "Rules saved. Firewall protection is off, so Windows Firewall is not changed.");
        var result = await AdminLauncher.RunAsync($"firewall-sync \"{AppPaths.FirewallRulesFile}\"");
        if (!result.Success) app.FirewallRules.Save(previous);
        return result;
    }

    public static async Task<SystemActionResult> ApplyMasterAsync(AppState app, bool enabled)
    {
        var previous = app.Settings.FirewallEnabled;
        app.Settings.FirewallEnabled = enabled;
        app.Save();
        var result = await AdminLauncher.RunAsync(enabled
            ? $"firewall-sync \"{AppPaths.FirewallRulesFile}\""
            : $"firewall-sync \"{AppPaths.FirewallRulesFile}\" off");
        if (!result.Success)
        {
            app.Settings.FirewallEnabled = previous;
            app.Save();
        }
        return result;
    }
}
