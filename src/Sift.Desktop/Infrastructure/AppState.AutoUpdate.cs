using System.IO;
using System.Net.Http;
using Sift.Core.Filters;
using Sift.Core.Vpn;
using Sift.Desktop.Services;

namespace Sift.Desktop.Infrastructure;

public sealed record VpnCatalogUpdateResult(bool Success, int Count, int Added, string Message);

/// <summary>Background auto-update for enabled filter lists and the VPN server catalog.</summary>
public sealed partial class AppState
{
    private readonly SemaphoreSlim _filterUpdateGate = new(1, 1);
    private readonly SemaphoreSlim _vpnUpdateGate = new(1, 1);
    private int _filterAutoUpdateRunning;
    private int _vpnAutoUpdateRunning;
    private int _additionalVpnStartupRunning;

    public string LastFilterAutoUpdateError { get; private set; } = "";
    public string LastVpnAutoUpdateError { get; private set; } = "";
    public string LastVpnAutoUpdateNote { get; private set; } = "";
    public int LastX4BNetRangeCount { get; private set; }
    public string LastX4BNetError { get; private set; } = "";
    public DateTimeOffset? LastVpnUpdateUtc { get; private set; }
    public event EventHandler? FilterListsChanged;
    public event EventHandler? VpnServersChanged;
    public SemaphoreSlim FilterUpdateGate => _filterUpdateGate;

    /// <summary>Runs the application-start update for all enabled filters and the VPN server lists.</summary>
    public void TriggerStartupAutoUpdatesInBackground()
    {
        TriggerFilterAutoUpdateInBackground(force: true);
        if (VpnAutoUpdate.ShouldRun(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency))
            TriggerVpnAutoUpdateInBackground(force: true);
        else
            TriggerAdditionalVpnStartupSync();
    }

    /// <summary>Always refreshes PublicVPNList, ProxyFreeOnly and X4BNet on start, even when timed VPN updates are off.</summary>
    public void TriggerAdditionalVpnStartupSync()
    {
        if (Interlocked.Exchange(ref _additionalVpnStartupRunning, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await UpdateAdditionalCatalogAsync(background: true).ConfigureAwait(false);
                if (result.Success)
                {
                    LastVpnAutoUpdateError = "";
                    LastVpnAutoUpdateNote = $"VPN catalog updated: {result.Count} server(s) · {DateTime.Now:HH:mm}";
                }
                else
                {
                    LastVpnAutoUpdateError = result.Message;
                    LastVpnAutoUpdateNote = "";
                }
                VpnServersChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                // Background updates must not crash the app.
            }
            finally
            {
                Interlocked.Exchange(ref _additionalVpnStartupRunning, 0);
            }
        });
    }

    /// <summary>Called by the timer. Runs only when the saved interval has elapsed.</summary>
    public void TriggerScheduledAutoUpdatesInBackground()
    {
        if (!Settings.OnboardingCompleted) return;
        var now = DateTimeOffset.UtcNow;
        if (FilterAutoUpdate.IsRunDue(Settings.FilterAutoUpdate, Settings.FilterUpdateFrequency,
                Settings.LastFilterAutoUpdateAttemptUtc, now))
            TriggerFilterAutoUpdateInBackground(force: false);
        if (VpnAutoUpdate.IsRunDue(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency,
                Settings.LastVpnAutoUpdateAttemptUtc, now))
            TriggerVpnAutoUpdateInBackground(force: false);
    }

    public void TriggerFilterAutoUpdateInBackground(bool force = false)
    {
        if (!FilterAutoUpdate.ShouldRun(Settings.FilterAutoUpdate, Settings.FilterUpdateFrequency)) return;
        if (!force && !FilterAutoUpdate.IsRunDue(Settings.FilterAutoUpdate, Settings.FilterUpdateFrequency,
                Settings.LastFilterAutoUpdateAttemptUtc, DateTimeOffset.UtcNow)) return;
        if (Interlocked.Exchange(ref _filterAutoUpdateRunning, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RunFilterAutoUpdateCoreAsync(force).ConfigureAwait(false);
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
        if (!FilterAutoUpdate.ShouldRun(Settings.FilterAutoUpdate, Settings.FilterUpdateFrequency)) return 0;
        if (Interlocked.Exchange(ref _filterAutoUpdateRunning, 1) == 1) return 0;
        try
        {
            return await RunFilterAutoUpdateCoreAsync(force: false).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref _filterAutoUpdateRunning, 0);
        }
    }

    public static bool IsUnmeteredNetworkAvailable()
    {
        try
        {
            var interfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
            foreach (var ni in interfaces)
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is System.Net.NetworkInformation.NetworkInterfaceType.Loopback
                    or System.Net.NetworkInformation.NetworkInterfaceType.Tunnel) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wwanpp ||
                    ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wwanpp2) continue;
                return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException)
        {
            return true;
        }
    }

    private async Task<int> RunFilterAutoUpdateCoreAsync(bool force)
    {
        if (!FilterAutoUpdate.ShouldRun(Settings.FilterAutoUpdate, Settings.FilterUpdateFrequency)) return 0;
        if (Settings.AutoUpdateWifiOnly && !IsUnmeteredNetworkAvailable()) return 0;
        await _filterUpdateGate.WaitAsync().ConfigureAwait(false);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var all = Filters.Load();
            var target = force
                ? FilterAutoUpdate.EnabledLists(all)
                : FilterAutoUpdate.DueLists(all, Settings.FilterUpdateFrequency, now);
            Settings.LastFilterAutoUpdateAttemptUtc = now;
            SaveSettingsQuietly();
            if (target.Count == 0)
            {
                LastFilterAutoUpdateError = "";
                FilterListsChanged?.Invoke(this, EventArgs.Empty);
                return 0;
            }
            var total = target.Count;
            Activities.Begin("filters-auto", "Filter auto-update", $"Updating {total} enabled list(s) in parallel…", indeterminate: false, isBackground: true);
            var progress = new Progress<int>(done => Activities.Report("filters-auto", total == 0 ? 0 : done * 100.0 / total,
                $"Updated {done}/{total} list(s)…"));
            var results = await Filters.UpdateManyAsync(target, maxParallel: 4, progress: progress).ConfigureAwait(false);
            var latest = Filters.Load();
            foreach (var info in results)
            {
                var index = latest.FindIndex(l => l.Id == info.Id);
                if (index < 0) continue;
                latest[index].Enabled = info.Enabled;
                latest[index].RuleCount = info.RuleCount;
                latest[index].LastUpdatedUtc = info.LastUpdatedUtc;
                latest[index].Error = info.Error;
            }
            Filters.Save(latest);
            var updated = results.Count(r => r.Error.Length == 0);
            var autoDisabled = results.Count(r => !r.Enabled);
            var failed = results.Where(r => r.Error.Length > 0).ToList();
            LastFilterAutoUpdateError = FilterAutoUpdate.DescribeFailures(failed);
            if (updated > 0 || autoDisabled > 0)
            {
                LearnMlRulesNow();
                RefreshEngineInBackground();
                if (updated > 0 && Settings.FilterUpdateNotifications)
                    NotificationService.Notify("Filter lists updated",
                        $"{updated} filter list{(updated == 1 ? "" : "s")} updated.");
            }
            if (failed.Count > 0 && Settings.FilterUpdateNotifications)
            {
                var names = string.Join(", ", failed.Select(f => f.Name).Take(4));
                if (failed.Count > 4) names += $" and {failed.Count - 4} more";
                NotificationService.Notify("Filter update failed",
                    $"{failed.Count} filter list{(failed.Count == 1 ? "" : "s")} failed: {names}. {failed[0].Name}: {failed[0].Error}");
            }
            if (failed.Count > 0) Activities.Fail("filters-auto", $"Updated {updated}, failed {failed.Count}: {failed[0].Name}: {failed[0].Error}");
            else Activities.Complete("filters-auto", $"Updated {updated} filter list(s).");
            FilterListsChanged?.Invoke(this, EventArgs.Empty);
            return updated;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            LastFilterAutoUpdateError = "Filter update failed: " + ex.Message;
            if (Settings.FilterUpdateNotifications)
                NotificationService.Notify("Filter update failed", LastFilterAutoUpdateError);
            Activities.Fail("filters-auto", LastFilterAutoUpdateError);
            FilterListsChanged?.Invoke(this, EventArgs.Empty);
            return 0;
        }
        catch (Exception ex)
        {
            LastFilterAutoUpdateError = "Filter update failed: " + ex.Message;
            Activities.Fail("filters-auto", LastFilterAutoUpdateError);
            FilterListsChanged?.Invoke(this, EventArgs.Empty);
            return 0;
        }
        finally
        {
            _filterUpdateGate.Release();
        }
    }

    public void TriggerVpnAutoUpdateInBackground(bool force = false)
    {
        if (!VpnAutoUpdate.ShouldRun(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency)) return;
        if (!force && !VpnAutoUpdate.IsRunDue(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency,
                Settings.LastVpnAutoUpdateAttemptUtc, DateTimeOffset.UtcNow)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RunScheduledVpnAutoUpdateAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Background updates must not crash the app.
            }
        });
    }

    /// <summary>Runs one scheduled VPN and proxy catalog refresh. Used by the timer and the headless Windows task.</summary>
    public async Task<VpnCatalogUpdateResult> RunScheduledVpnAutoUpdateAsync(CancellationToken ct = default)
    {
        if (!VpnAutoUpdate.ShouldRun(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency))
            return new VpnCatalogUpdateResult(false, 0, 0, "VPN auto-update is disabled or set to manual.");
        if (Settings.AutoUpdateWifiOnly && !IsUnmeteredNetworkAvailable())
            return new VpnCatalogUpdateResult(false, 0, 0, "Scheduled VPN update skipped: this PC is not on Wi-Fi.");
        if (Interlocked.Exchange(ref _vpnAutoUpdateRunning, 1) == 1)
            return new VpnCatalogUpdateResult(false, 0, 0, "A VPN catalog update is already running.");
        try
        {
            Settings.LastVpnAutoUpdateAttemptUtc = DateTimeOffset.UtcNow;
            SaveSettingsQuietly();
            var result = await UpdateVpnCatalogAsync(ct, background: true).ConfigureAwait(false);
            if (result.Success)
            {
                LastVpnAutoUpdateError = "";
                LastVpnAutoUpdateNote = $"VPN servers updated: {result.Count} server(s) · {DateTime.Now:HH:mm}";
                if (Settings.VpnUpdateNotifications)
                    NotificationService.Notify("VPN servers updated",
                        $"{result.Count} VPN server{(result.Count == 1 ? "" : "s")} available.");
            }
            else
            {
                LastVpnAutoUpdateError = result.Message;
                LastVpnAutoUpdateNote = "";
                if (Settings.VpnUpdateNotifications)
                    NotificationService.Notify("VPN server update failed", result.Message);
            }
            VpnServersChanged?.Invoke(this, EventArgs.Empty);
            return result;
        }
        finally
        {
            Interlocked.Exchange(ref _vpnAutoUpdateRunning, 0);
        }
    }

    /// <summary>Fetches all VPN and proxy catalogs, merges servers into the local store and saves X4BNet ranges.</summary>
    public async Task<VpnCatalogUpdateResult> UpdateVpnCatalogAsync(CancellationToken ct = default, bool background = false) =>
        await UpdateCatalogsAsync(includeVpnGate: true, ct, background).ConfigureAwait(false);

    /// <summary>Fetches PublicVPNList, ProxyFreeOnly and X4BNet without VPN Gate.</summary>
    public async Task<VpnCatalogUpdateResult> UpdateAdditionalCatalogAsync(CancellationToken ct = default, bool background = false) =>
        await UpdateCatalogsAsync(includeVpnGate: false, ct, background).ConfigureAwait(false);

    private async Task<VpnCatalogUpdateResult> UpdateCatalogsAsync(bool includeVpnGate, CancellationToken ct, bool background)
    {
        var activityId = background ? "vpn-auto" : "vpn-refresh";
        var activityTitle = background ? "VPN server auto-update" : "VPN server refresh";
        var startDetail = includeVpnGate
            ? "Downloading VPN Gate and public VPN/proxy catalogs…"
            : "Downloading PublicVPNList, ProxyFreeOnly, public proxy feeds and X4BNet lists…";
        Activities.Begin(activityId, activityTitle, startDetail, indeterminate: true, isBackground: background);
        await _vpnUpdateGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var gateTask = includeVpnGate ? VpnCatalog.FetchAsync(ct) : null;
            var publicTask = PublicVpnList.FetchAsync(ct);
            var proxyTask = ProxyFreeOnly.FetchAsync(ct);
            var feedTask = PublicProxyFeeds.FetchAsync(ct);
            var rangesTask = X4BNet.FetchAndSaveAsync(ct);
            if (gateTask is not null) await gateTask.ConfigureAwait(false);
            await publicTask.ConfigureAwait(false);
            await proxyTask.ConfigureAwait(false);
            await feedTask.ConfigureAwait(false);
            await rangesTask.ConfigureAwait(false);
            var gateResult = gateTask?.Result;
            var publicResult = publicTask.Result;
            var proxyResult = proxyTask.Result;
            var feedResult = feedTask.Result;
            var rangesResult = rangesTask.Result;
            LastX4BNetRangeCount = rangesResult.RangeCount;
            LastX4BNetError = rangesResult.Error ?? "";
            var fetched = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            if (gateResult is not null)
            {
                if (gateResult.Error is not null) errors.Add(gateResult.Error);
                foreach (var server in gateResult.Servers) fetched[server.Id] = server;
            }
            if (publicResult.Error is not null) errors.Add(publicResult.Error);
            foreach (var server in publicResult.Servers) fetched.TryAdd(server.Id, server);
            if (proxyResult.Error is not null) errors.Add(proxyResult.Error);
            foreach (var server in proxyResult.Servers) fetched.TryAdd(server.Id, server);
            if (feedResult.Error is not null) errors.Add(feedResult.Error);
            foreach (var server in feedResult.Servers) fetched.TryAdd(server.Id, server);
            if (rangesResult.Error is not null) errors.Add(rangesResult.Error);
            if (fetched.Count == 0)
            {
                var failure = errors.Count > 0
                    ? string.Join("; ", errors.Distinct())
                    : "VPN catalog returned no servers.";
                LastVpnAutoUpdateError = failure;
                Activities.Fail(activityId, failure);
                VpnServersChanged?.Invoke(this, EventArgs.Empty);
                return new VpnCatalogUpdateResult(false, 0, 0, failure);
            }
            Activities.ReportIndeterminate(activityId, "Saving the VPN server list…");
            var existing = VpnStore.Load();
            var merged = VpnServerStore.Merge(existing, fetched.Values);
            VpnStore.Save(merged);
            LastVpnAutoUpdateError = errors.Count == 0 ? "" : string.Join("; ", errors.Distinct());
            LastVpnUpdateUtc = DateTimeOffset.UtcNow;
            var added = Math.Max(0, merged.Count - existing.Count);
            var parts = new List<string>();
            if (gateResult is { Servers.Count: > 0 }) parts.Add($"{gateResult.Servers.Count} from VPN Gate");
            if (publicResult.Servers.Count > 0) parts.Add($"{publicResult.Servers.Count} from PublicVPNList");
            if (proxyResult.Servers.Count > 0) parts.Add($"{proxyResult.Servers.Count} from ProxyFreeOnly");
            if (feedResult.Servers.Count > 0) parts.Add($"{feedResult.Servers.Count} from public proxy feeds");
            if (rangesResult.RangeCount > 0) parts.Add($"{rangesResult.RangeCount} X4BNet VPN ranges");
            var message = $"Updated {merged.Count} VPN server(s)" +
                          (parts.Count > 0 ? $" ({string.Join(", ", parts)})" : "") + ".";
            if (errors.Count > 0) message += " " + string.Join("; ", errors.Distinct());
            Activities.Complete(activityId, message);
            VpnServersChanged?.Invoke(this, EventArgs.Empty);
            return new VpnCatalogUpdateResult(true, merged.Count, added, message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or HttpRequestException or OperationCanceledException or InvalidOperationException)
        {
            var message = ex switch
            {
                IOException or UnauthorizedAccessException => "Could not save the VPN server list: " + ex.Message,
                OperationCanceledException => "VPN server list update was cancelled or timed out.",
                _ => "Could not download the VPN server lists: " + ex.Message,
            };
            LastVpnAutoUpdateError = message;
            Activities.Fail(activityId, message);
            VpnServersChanged?.Invoke(this, EventArgs.Empty);
            return new VpnCatalogUpdateResult(false, 0, 0, message);
        }
        catch (Exception ex)
        {
            var message = "VPN server list update failed: " + ex.Message;
            LastVpnAutoUpdateError = message;
            Activities.Fail(activityId, message);
            VpnServersChanged?.Invoke(this, EventArgs.Empty);
            return new VpnCatalogUpdateResult(false, 0, 0, message);
        }
        finally
        {
            _vpnUpdateGate.Release();
        }
    }

    /// <summary>Saves settings without firing UI change events. Used by background update checks.</summary>
    public void SaveSettingsWithoutNotify() => SaveSettingsQuietly();

    private void SaveSettingsQuietly()
    {
        try { _settingsStore.Save(Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
