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
        var result = await AdminLauncher.RunAsync($"firewall-sync \"{AppPaths.FirewallRulesFile}\"");
        if (!result.Success) app.FirewallRules.Save(previous);
        return result;
    }
}
