using System.IO;
using System.Text;
using Sift.Core.Backup;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.GeoIp;
using Sift.Core.Ml;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Core.Tailscale;
using Sift.Core;
using Sift.Core.Vpn;
using Sift.Desktop.Services;

namespace Sift.Desktop.Infrastructure;

/// <summary>Holds the loaded settings and rule store. Save() writes to disk and notifies listeners.</summary>
public sealed partial class AppState
{
    private readonly SettingsStore _settingsStore;

    private readonly object _mlGate = new();
    private readonly object _debugGate = new();
    private long _mlEvaluated;
    private long _mlBlocked;
    private double _mlTotalMicros;

    public AppState(SettingsStore? settingsStore = null, RuleStore? ruleStore = null)
    {
        _settingsStore = settingsStore ?? new SettingsStore();
        RuleStore = ruleStore ?? new RuleStore();
        RuleStore.EnsureDefaultsSeeded();
        Settings = _settingsStore.Load();
        QueryHistory = new QueryHistoryStore();
        LoadPersistedQueries();
        ElementRules = new Sift.Core.Browser.BrowserElementRuleStore();
        VpnStore = new VpnServerStore();
        VpnCatalog = new VpnCatalogService();
        PublicVpnList = new PublicVpnListService();
        ProxyFreeOnly = new ProxyFreeOnlyService();
        PublicProxyFeeds = new PublicProxyFeedService();
        X4BNet = new X4BNetService();
        Filters = new FilterListService();
        Filters.EnsureCatalogSeeded();
        AppUpdates = new AppUpdateManager(this);
        GeoIp = new GeoIpService();
        FirewallRules = new FirewallRulesStore();
        Tailscale = new TailscaleClient();
        HttpsFiltering = new HttpsFilteringRuntime(this);
        Engine.EventReceived += OnEngineEvent;
    }

    public ActivityCenter Activities { get; } = new();
    public QuerySession Queries { get; } = new(20000);
    public QueryHistoryStore QueryHistory { get; }
    public Sift.Core.Browser.BrowserElementRuleStore ElementRules { get; }
    public VpnServerStore VpnStore { get; }
    public VpnCatalogService VpnCatalog { get; }
    public PublicVpnListService PublicVpnList { get; }
    public ProxyFreeOnlyService ProxyFreeOnly { get; }
    public PublicProxyFeedService PublicProxyFeeds { get; }
    public X4BNetService X4BNet { get; }
    public VpnConnectionService Vpn { get; } = new();
    private readonly LocalTunnelManager _localTunnel = new();
    public FilterListService Filters { get; }
    public AppUpdateManager AppUpdates { get; }
    public GeoIpService GeoIp { get; }
    public FirewallRulesStore FirewallRules { get; }
    public TailscaleClient Tailscale { get; }
    public HttpsFilteringRuntime HttpsFiltering { get; }

    private int _queriesSincePrune;
    private long _lifetimeCounterSaveTick;

    private void TrackLifetime(bool blocked)
    {
        Settings.LifetimeQueries++;
        if (blocked) Settings.LifetimeBlocked++;
        if (blocked && Settings.MilestoneNotifications)
        {
            var milestone = NotificationScheduler.NextMilestone(Settings.LifetimeBlocked, Settings.LastMilestoneNotified);
            if (milestone > 0)
            {
                Settings.LastMilestoneNotified = milestone;
                try { _settingsStore.Save(Settings); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                NotificationService.Notify("Sift milestone reached", $"{milestone:N0} blocked queries. Nice work!");
            }
        }
        if (++_lifetimeCounterSaveTick >= 500)
        {
            _lifetimeCounterSaveTick = 0;
            try { _settingsStore.Save(Settings); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void OnEngineEvent(EngineEvent evt)
    {
        if (evt is EngineQueryEvent query)
        {
            TrackLifetime(query.Blocked);
            var record = new QueryRecord(DateTimeOffset.Now, query.Domain, query.Blocked, query.QType, query.Ms, query.Ip, query.BlockedBy);
            if (Settings.RecordDnsLogs)
            {
                Queries.Add(record);
                QueryHistory.Append(record);
                if (++_queriesSincePrune >= 100)
                {
                    _queriesSincePrune = 0;
                    PruneQueriesIfNeeded();
                }
            }
            DebugLog($"QUERY {query.Domain} blocked={query.Blocked} qtype={query.QType} ms={query.Ms} by={query.BlockedBy}");
            return;
        }
        if (evt is EngineMlEvent ml)
        {
            OnMlEvent(ml);
            DebugLog($"ML {ml.Domain} blocked={ml.Blocked} category={ml.Category} score={ml.Score} micros={ml.Micros:0.##}");
            return;
        }
        if (evt is EngineReadyEvent ready) DebugLog($"ENGINE READY {ready.Host}:{ready.Port}");
        else if (evt is EngineRulesEvent rules) DebugLog($"RULES loaded={rules.Loaded} skipped={rules.Skipped}");
        else if (evt is EngineStoppedEvent) DebugLog("ENGINE STOPPED");
    }

    private void LoadPersistedQueries()
    {
        var loaded = QueryHistory.Load(20000);
        Queries.Seed(loaded);
        PruneQueriesIfNeeded();
    }

    private void PruneQueriesIfNeeded()
    {
        if (Settings.LogRetentionDays <= 0) return;
        var removed = Queries.PruneOlderThan(Settings.LogRetentionDays);
        if (removed > 0) QueryHistory.Save(Queries.SnapshotOldestFirst());
    }

    public void PruneQueryHistory() => PruneQueriesIfNeeded();

    public void ClearQueryHistory()
    {
        Queries.Clear();
        QueryHistory.Clear();
    }

    private void OnMlEvent(EngineMlEvent evt)
    {
        lock (_mlGate)
        {
            _mlEvaluated++;
            if (evt.Blocked) _mlBlocked++;
            _mlTotalMicros += Math.Max(0, evt.Micros);
        }
        if (evt.Blocked && Settings.MlEnabled && !string.IsNullOrWhiteSpace(evt.Domain))
            AddMlDynamicRule(evt.Domain, evt.Category, evt.Score);
        MlChanged?.Invoke();
    }

    public long MlEvaluated { get { lock (_mlGate) return _mlEvaluated; } }
    public long MlBlocked { get { lock (_mlGate) return _mlBlocked; } }
    public double MlAverageMicros
    {
        get
        {
            lock (_mlGate) return _mlEvaluated == 0 ? 0 : _mlTotalMicros / _mlEvaluated;
        }
    }
    public event Action? MlChanged;

    private void AddMlDynamicRule(string rawDomain, string category, int score)
    {
        var domain = DomainRuleValidator.SanitizeDomain(rawDomain);
        if (domain.Length == 0) return;
        var key = MlDomainScorer.CodeFromCategory(category);
        if (key.Length == 0) return;
        if (MlExceptionValidator.MatchesException(domain, Settings.MlExceptions)) return;
        if (Settings.MlDismissedDomains.Contains(domain, StringComparer.OrdinalIgnoreCase)) return;
        lock (_mlGate)
        {
            if (Settings.MlDynamicRules.Any(r => string.Equals(r.Domain, domain, StringComparison.OrdinalIgnoreCase))) return;
            if (Settings.MlDynamicRules.Count >= 2048)
            {
                var oldest = Settings.MlDynamicRules
                    .Where(r => r.Source != "classifier" || Settings.MlDynamicRules.Count(r2 => r2.Source == "classifier") > 256)
                    .OrderBy(r => r.CreatedUtc)
                    .Take(256)
                    .ToList();
                foreach (var old in oldest) Settings.MlDynamicRules.Remove(old);
            }
            Settings.MlDynamicRules.Add(new MlDynamicRule
            {
                Domain = domain,
                Category = key,
                Score = score,
                CreatedUtc = DateTimeOffset.UtcNow,
                Source = "classifier",
            });
            try { _settingsStore.Save(Settings); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    public void DebugLog(string message)
    {
        if (!Settings.LocalDebugLogging || string.IsNullOrWhiteSpace(message)) return;
        try
        {
            lock (_debugGate)
            {
                var dir = Path.GetDirectoryName(AppPaths.DebugLogFile);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(AppPaths.DebugLogFile, $"{DateTimeOffset.Now:O} {message}\n", new UTF8Encoding(false));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Debug logging must not break the app.
        }
    }

    public IReadOnlyList<string> DebugLogTail(int maxLines = 200)
    {
        try
        {
            if (!File.Exists(AppPaths.DebugLogFile)) return [];
            var lines = File.ReadAllLines(AppPaths.DebugLogFile);
            return lines.Length <= maxLines ? lines : lines[^maxLines..];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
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

    /// <summary>Lightweight Mode keeps the ML classifier enabled, then learns rules from enabled filters.</summary>
    public int LearnMlRulesNow()
    {
        if (Settings.LightweightMode && !Settings.MlEnabled)
        {
            Settings.MlEnabled = true;
            _settingsStore.Save(Settings);
        }
        var learned = MlRuleLearner.Learn(Filters.EnabledDomains(), Settings);
        if (learned > 0) _settingsStore.Save(Settings);
        return learned;
    }

    private int WriteEngineRules()
    {
        LearnMlRulesNow();
        var active = Settings.MlEnabled &&
                     (Settings.MlPausedUntilUtc is null || Settings.MlPausedUntilUtc <= DateTimeOffset.UtcNow);
        var extra = new List<string>();
        if (active) extra.AddRange(MlRuleFile.FormatLines(Settings.MlDynamicRules, Settings.MlExceptions));
        foreach (var raw in Settings.MlExceptions)
        {
            var domain = DomainRuleValidator.SanitizeDomain(raw);
            if (domain.StartsWith("*.", StringComparison.Ordinal)) domain = domain[2..];
            if (domain.Length > 0) extra.Add($"ML-EXCEPTION,{domain},PASS");
        }
        return EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load(), extra);
    }

    /// <summary>Writes the current Domain Rules and starts the loopback filtering engine.</summary>
    public async Task<bool> StartLocalEngineAsync(int port = EngineOptions.DefaultPort)
    {
        Activities.Begin("engine-start", "Starting local filtering", "Building rules and starting the local DNS helper…");
        EngineOptions options;
        try
        {
            options = await Task.Run(() =>
            {
                WriteEngineRules();
                return BuildEngineOptions(port);
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Activities.Fail("engine-start", "Could not write rules: " + ex.Message);
            return false;
        }
        var started = await Engine.StartAsync(options).ConfigureAwait(false);
        if (started) Activities.Complete("engine-start", "Local filtering is running.");
        else Activities.Fail("engine-start", Engine.LastError ?? "Local filtering could not start.");
        return started;
    }

    /// <summary>Restarts a running local filtering engine with the current settings and rules.</summary>
    public async Task<bool> RefreshEngineIfRunningAsync()
    {
        if (Engine.State != EngineState.Running) return false;
        var port = Engine.Port;
        Activities.Begin("engine-refresh", "Reloading filter rules", "Rebuilding rules and restarting the local engine…", isBackground: true);
        EngineOptions options;
        try
        {
            options = await Task.Run(() =>
            {
                WriteEngineRules();
                return BuildEngineOptions(port);
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Activities.Fail("engine-refresh", "Could not write rules: " + ex.Message);
            return false;
        }
        var restarted = await Engine.RestartIfRunningAsync(options).ConfigureAwait(false);
        if (restarted) Activities.Complete("engine-refresh", "Filter rules reloaded.");
        else Activities.Fail("engine-refresh", Engine.LastError ?? "The local engine could not restart.");
        return restarted;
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

    public async Task StopLocalEngineAsync()
    {
        Activities.Begin("engine-stop", "Stopping local filtering", "Stopping the local DNS helper…");
        await Engine.StopAsync().ConfigureAwait(false);
        Activities.Complete("engine-stop", "Local filtering stopped.");
    }

    public bool LocalTunnelActive => _localTunnel.IsSystemDnsApplied;

    /// <summary>Starts the local engine and the local DNS tunnel that sends Windows DNS through it.</summary>
    public async Task<SystemActionResult> StartLocalTunnelAsync(int port = EngineOptions.DefaultPort)
    {
        if (LocalTunnelActive && Engine.State == EngineState.Running)
            return new SystemActionResult(true, "Local tunnel is already active.");
        if (!await StartLocalEngineAsync(port).ConfigureAwait(false))
            return new SystemActionResult(false, Engine.LastError ?? "Local filtering could not start.");
        var result = await _localTunnel.StartAsync(Environment.ProcessId, port, AppPaths.DataDirectory).ConfigureAwait(false);
        if (!result.Success)
        {
            await StopLocalEngineAsync().ConfigureAwait(false);
            return new SystemActionResult(false, result.Message);
        }
        return new SystemActionResult(true, result.Message);
    }

    /// <summary>Re-applies local DNS when a VPN or proxy adds a new adapter.</summary>
    public async Task<SystemActionResult> RefreshLocalTunnelAsync()
    {
        if (!LocalTunnelActive)
            return new SystemActionResult(true, "Local tunnel is not active.");
        var result = await _localTunnel.RefreshAsync().ConfigureAwait(false);
        return result.Success
            ? new SystemActionResult(true, result.Message)
            : new SystemActionResult(false, result.Message);
    }

    public async Task<SystemActionResult> StopLocalTunnelAsync()
    {
        var hadTunnel = LocalTunnelActive;
        await _localTunnel.StopAsync().ConfigureAwait(false);
        await StopLocalEngineAsync().ConfigureAwait(false);
        return new SystemActionResult(true,
            hadTunnel ? "Local filtering stopped. Windows DNS restored." : "Local filtering stopped.");
    }

    public async Task<SystemActionResult> PauseLocalTunnelAsync()
    {
        var result = await _localTunnel.PauseAsync().ConfigureAwait(false);
        if (!result.Success) return new SystemActionResult(false, result.Message);
        await StopLocalEngineAsync().ConfigureAwait(false);
        return new SystemActionResult(true, result.Message);
    }

    public async Task<SystemActionResult> ResumeLocalTunnelAsync()
    {
        if (!await StartLocalEngineAsync().ConfigureAwait(false))
            return new SystemActionResult(false, Engine.LastError ?? "Local filtering could not start.");
        var result = await _localTunnel.ResumeAsync().ConfigureAwait(false);
        if (!result.Success)
        {
            await StopLocalEngineAsync().ConfigureAwait(false);
            return new SystemActionResult(false, result.Message);
        }
        return new SystemActionResult(true, result.Message);
    }

    public void StopEngineOnExit()
    {
        _localTunnel.StopOnExit();
        Engine.Dispose();
    }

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
        PruneQueriesIfNeeded();
        RefreshEngineInBackground();
        TriggerFilterAutoUpdateInBackground(force: true);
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

    public void ResetSettings()
    {
        var fresh = new AppSettings
        {
            OnboardingCompleted = Settings.OnboardingCompleted,
            LifetimeQueries = Settings.LifetimeQueries,
            LifetimeBlocked = Settings.LifetimeBlocked,
            LastMilestoneNotified = Settings.LastMilestoneNotified,
        };
        foreach (var property in typeof(AppSettings).GetProperties())
        {
            if (property.CanWrite) property.SetValue(Settings, property.GetValue(fresh));
        }
        Save();
    }
}
