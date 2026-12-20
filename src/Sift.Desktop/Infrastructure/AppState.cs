using System.IO;
using Sift.Core.Backup;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.GeoIp;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Core.Tailscale;
using Sift.Core.Vpn;
using Sift.Desktop.Services;

namespace Sift.Desktop.Infrastructure;

/// <summary>Holds the loaded settings and rule store. Save() writes to disk and notifies listeners.</summary>
public sealed class AppState
{
    private readonly SettingsStore _settingsStore;

    public AppState(SettingsStore? settingsStore = null, RuleStore? ruleStore = null)
    {
        _settingsStore = settingsStore ?? new SettingsStore();
        RuleStore = ruleStore ?? new RuleStore();
        Settings = _settingsStore.Load();
        VpnStore = new VpnServerStore();
        VpnCatalog = new VpnCatalogService();
        Filters = new FilterListService();
        GeoIp = new GeoIpService();
        FirewallRules = new FirewallRulesStore();
        Tailscale = new TailscaleClient();
        HttpsFiltering = new HttpsFilteringRuntime(this);
        Engine.EventReceived += OnEngineEvent;
    }

    public QuerySession Queries { get; } = new();
    public VpnServerStore VpnStore { get; }
    public VpnCatalogService VpnCatalog { get; }
    public VpnConnectionService Vpn { get; } = new();
    public FilterListService Filters { get; }
    public GeoIpService GeoIp { get; }
    public FirewallRulesStore FirewallRules { get; }
    public TailscaleClient Tailscale { get; }
    public HttpsFilteringRuntime HttpsFiltering { get; }

    private void OnEngineEvent(EngineEvent evt)
    {
        if (evt is not EngineQueryEvent query) return;
        Queries.Add(query);
        if (Settings.LogRetentionDays > 0) Queries.PruneOlderThan(Settings.LogRetentionDays);
    }

    public AppSettings Settings { get; }
    public RuleStore RuleStore { get; }
    public EngineProcessHost Engine { get; } = new();
    public event Action? SettingsChanged;

    public void Save()
    {
        _settingsStore.Save(Settings);
        SettingsChanged?.Invoke();
    }

    /// <summary>Writes the current Domain Rules and starts the loopback test engine.</summary>
    public async Task<bool> StartLocalEngineAsync(int port = EngineOptions.DefaultPort)
    {
        try
        {
            EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var options = BuildEngineOptions(port);
        var started = await Engine.StartAsync(options).ConfigureAwait(false);
        if (started) Queries.Clear();
        return started;
    }

    /// <summary>Restarts a running local test engine with the current settings and rules.</summary>
    public async Task<bool> RefreshEngineIfRunningAsync()
    {
        if (Engine.State != EngineState.Running) return false;
        try
        {
            EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var options = BuildEngineOptions(Engine.Port);
        return await Engine.RestartIfRunningAsync(options).ConfigureAwait(false);
    }

    private EngineOptions BuildEngineOptions(int port)
    {
        var artifacts = Filters.EnabledArtifacts();
        return EngineOptions.FromSettings(Settings, AppPaths.EngineRulesFile, port,
            artifacts.Select(a => a.Trie), artifacts.Select(a => a.Bloom));
    }

    /// <summary>Fire-and-forget engine refresh for overlays that close before the restart finishes.</summary>
    public void RefreshEngineInBackground()
    {
        if (Engine.State != EngineState.Running) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshEngineIfRunningAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The engine state exposes the error.
            }
        });
    }

    public Task StopLocalEngineAsync() => Engine.StopAsync();

    public void StopEngineOnExit() => Engine.Dispose();

    public void StopVpnOnExit() => Vpn.StopOnExit();

    public void StopHttpsOnExit() => HttpsFiltering.StopOnExit();

    /// <summary>Applies a restored backup to settings and saved lists, then refreshes the engine.</summary>
    public void ApplyBackup(SiftBackup backup)
    {
        SiftBackupService.ApplySettings(Settings, backup.Settings);
        RuleStore.Save(backup.Rules);
        FirewallRules.Save(backup.FirewallRules);
        Filters.Save(backup.FilterLists);
        Save();
        RefreshEngineInBackground();
    }

    /// <summary>Updates filter lists that are older than the auto-update interval. Returns updated count.</summary>
    public async Task<int> RunFilterAutoUpdateAsync()
    {
        if (!Settings.FilterAutoUpdate || FilterAutoUpdate.IsManual(Settings.FilterUpdateFrequency)) return 0;
        var all = Filters.Load();
        var due = FilterAutoUpdate.DueLists(all, Settings.FilterUpdateFrequency, DateTimeOffset.UtcNow);
        if (due.Count == 0) return 0;
        var updated = 0;
        foreach (var list in due)
        {
            try
            {
                var result = await Filters.AddOrUpdateAsync(list).ConfigureAwait(false);
                if (result.Error.Length == 0) updated++;
            }
            catch (Exception)
            {
                // The list keeps its old artifacts on failure.
            }
        }
        if (updated > 0)
        {
            Filters.Save(all);
            RefreshEngineInBackground();
        }
        return updated;
    }

    public void ResetSettings()
    {
        var fresh = new AppSettings { OnboardingCompleted = Settings.OnboardingCompleted };
        foreach (var property in typeof(AppSettings).GetProperties())
        {
            if (property.CanWrite) property.SetValue(Settings, property.GetValue(fresh));
        }
        Save();
    }
}
