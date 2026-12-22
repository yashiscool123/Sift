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

    public string LastFilterAutoUpdateError { get; private set; } = "";
    public string LastVpnAutoUpdateError { get; private set; } = "";
    public string LastVpnAutoUpdateNote { get; private set; } = "";
    public DateTimeOffset? LastVpnUpdateUtc { get; private set; }
    public event EventHandler? FilterListsChanged;
    public event EventHandler? VpnServersChanged;
    public SemaphoreSlim FilterUpdateGate => _filterUpdateGate;

    /// <summary>Runs the application-start update for all enabled filters and the VPN server list.</summary>
    public void TriggerStartupAutoUpdatesInBackground()
    {
        TriggerFilterAutoUpdateInBackground(force: true);
        TriggerVpnAutoUpdateInBackground(force: true);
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
        if (Interlocked.Exchange(ref _vpnAutoUpdateRunning, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RunVpnAutoUpdateCoreAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Background updates must not crash the app.
            }
            finally
            {
                Interlocked.Exchange(ref _vpnAutoUpdateRunning, 0);
            }
        });
    }

    private async Task RunVpnAutoUpdateCoreAsync()
    {
        if (!VpnAutoUpdate.ShouldRun(Settings.VpnAutoUpdate, Settings.VpnUpdateFrequency)) return;
        if (Settings.AutoUpdateWifiOnly && !IsUnmeteredNetworkAvailable()) return;
        Settings.LastVpnAutoUpdateAttemptUtc = DateTimeOffset.UtcNow;
        SaveSettingsQuietly();
        var result = await UpdateVpnCatalogAsync(background: true).ConfigureAwait(false);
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
    }

    /// <summary>Fetches VPN Gate with parallel endpoints, merges into the local store and reports real errors.</summary>
    public async Task<VpnCatalogUpdateResult> UpdateVpnCatalogAsync(CancellationToken ct = default, bool background = false)
    {
        var activityId = background ? "vpn-auto" : "vpn-refresh";
        var activityTitle = background ? "VPN server auto-update" : "VPN server refresh";
        Activities.Begin(activityId, activityTitle, "Downloading VPN Gate server list…", indeterminate: true, isBackground: background);
        await _vpnUpdateGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var result = await VpnCatalog.FetchAsync(ct).ConfigureAwait(false);
            if (result.Error is not null)
            {
                LastVpnAutoUpdateError = result.Error;
                Activities.Fail(activityId, result.Error);
                VpnServersChanged?.Invoke(this, EventArgs.Empty);
                return new VpnCatalogUpdateResult(false, 0, 0, result.Error);
            }
            Activities.ReportIndeterminate(activityId, "Saving the VPN server list…");
            var existing = VpnStore.Load();
            var merged = VpnServerStore.Merge(existing, result.Servers);
            VpnStore.Save(merged);
            LastVpnAutoUpdateError = "";
            LastVpnUpdateUtc = DateTimeOffset.UtcNow;
            var added = Math.Max(0, merged.Count - existing.Count);
            var message = $"Updated {merged.Count} VPN server(s) from VPN Gate.";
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
                _ => "Could not download the VPN Gate list: " + ex.Message,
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

    private void SaveSettingsQuietly()
    {
        try { _settingsStore.Save(Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
