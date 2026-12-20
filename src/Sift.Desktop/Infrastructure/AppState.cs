using System.IO;
using Sift.Core.Backup;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.GeoIp;
using Sift.Core.Ml;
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
        RuleStore.EnsureDefaultsSeeded();
        Settings = _settingsStore.Load();
        VpnStore = new VpnServerStore();
        VpnCatalog = new VpnCatalogService();
        Filters = new FilterListService();
        Filters.EnsureCatalogSeeded();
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
    private int _filterAutoUpdateRunning;
    public event Action? SettingsChanged;

    public void Save()
    {
        _settingsStore.Save(Settings);
        SettingsChanged?.Invoke();
    }

    /// <summary>Lightweight Mode keeps the ML classifier enabled, then learns rules from enabled filters.</summary>
    private void EnsureMlRules()
    {
        if (Settings.LightweightMode && !Settings.MlEnabled)
        {
            Settings.MlEnabled = true;
            _settingsStore.Save(Settings);
        }
        var learned = MlRuleLearner.Learn(Filters.EnabledDomains(), Settings);
        if (learned > 0) _settingsStore.Save(Settings);
    }

    private int WriteEngineRules()
    {
        EnsureMlRules();
        var mlLines = MlRuleFile.FormatLines(Settings.MlDynamicRules, Settings.MlExceptions);
        return EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load(), mlLines);
    }

    /// <summary>Writes the current Domain Rules and starts the loopback test engine.</summary>
    public async Task<bool> StartLocalEngineAsync(int port = EngineOptions.DefaultPort)
    {
        try
        {
            WriteEngineRules();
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
            WriteEngineRules();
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
        ApplyBackupVpnServers(backup.VpnServers);
        Save();
        if (Settings.LogRetentionDays > 0) Queries.PruneOlderThan(Settings.LogRetentionDays);
        RefreshEngineInBackground();
        TriggerFilterAutoUpdateInBackground();
    }

    private void ApplyBackupVpnServers(List<VpnServerBackup> backups)
    {
        if (backups.Count == 0) return;
        var existing = VpnStore.Load();
        foreach (var item in backups)
        {
            if (string.IsNullOrWhiteSpace(item.Host) &&
                string.IsNullOrWhiteSpace(item.OpenVpnConfig) &&
                string.IsNullOrWhiteSpace(item.WireGuardConfig)) continue;
            var host = item.Host.Trim();
            var duplicate = existing.Any(s =>
                (item.Id.Length > 0 && s.Id.Equals(item.Id, StringComparison.OrdinalIgnoreCase)) ||
                (host.Length > 0 && (s.IP.Equals(host, StringComparison.OrdinalIgnoreCase) || s.HostName.Equals(host, StringComparison.OrdinalIgnoreCase))));
            if (duplicate) continue;
            var isWireGuard = item.WireGuardConfig.Length > 0 || item.Protocol.Contains("wireguard", StringComparison.OrdinalIgnoreCase);
            var isOpenVpn = item.OpenVpnConfig.Length > 0 || item.Protocol.Contains("openvpn", StringComparison.OrdinalIgnoreCase);
            existing.Add(new VpnServer
            {
                Id = item.Id.Length > 0 ? item.Id : Guid.NewGuid().ToString("N"),
                ProfileName = item.Name,
                HostName = host,
                IP = System.Net.IPAddress.TryParse(host, out _) ? host : "",
                OpenVpnRemote = host,
                OpenVpnPort = item.Port,
                CountryLong = item.Country,
                CountryShort = item.CountryCode,
                OpenVpnConfig = item.OpenVpnConfig,
                WireGuardConfig = item.WireGuardConfig,
                SupportsOpenVpn = isOpenVpn,
                SupportsWireGuard = isWireGuard,
                IsCustomProfile = true,
            });
        }
        VpnStore.Save(existing);
    }

    /// <summary>
    /// Starts a non-blocking auto-update for due lists. Calls only when enabled and not manual,
    /// so startup and import do not make unexpected requests.
    /// </summary>
    public void TriggerFilterAutoUpdateInBackground()
    {
        var enabled = Settings.FilterAutoUpdate;
        var frequency = Settings.FilterUpdateFrequency;
        if (!FilterAutoUpdate.ShouldRun(enabled, frequency)) return;
        if (Interlocked.Exchange(ref _filterAutoUpdateRunning, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RunFilterAutoUpdateCoreAsync(enabled, frequency).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Background updates must not crash the app.
            }
            finally
            {
                Interlocked.Exchange(ref _filterAutoUpdateRunning, 0);
            }
        });
    }

    /// <summary>Updates filter lists that are older than the auto-update interval. Returns updated count.</summary>
    public async Task<int> RunFilterAutoUpdateAsync()
    {
        var enabled = Settings.FilterAutoUpdate;
        var frequency = Settings.FilterUpdateFrequency;
        if (!FilterAutoUpdate.ShouldRun(enabled, frequency)) return 0;
        if (Interlocked.Exchange(ref _filterAutoUpdateRunning, 1) == 1) return 0;
        try
        {
            return await RunFilterAutoUpdateCoreAsync(enabled, frequency).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref _filterAutoUpdateRunning, 0);
        }
    }

    private async Task<int> RunFilterAutoUpdateCoreAsync(bool enabled, string? frequency)
    {
        if (!FilterAutoUpdate.ShouldRun(enabled, frequency)) return 0;
        var all = Filters.Load();
        var due = FilterAutoUpdate.DueLists(all, frequency, DateTimeOffset.UtcNow);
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
            // Reload so lists added while the downloads ran are kept.
            var latest = Filters.Load();
            foreach (var info in due.Where(i => i.Error.Length == 0))
            {
                var index = latest.FindIndex(l => l.Id == info.Id);
                if (index >= 0) latest[index] = info;
            }
            Filters.Save(latest);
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
