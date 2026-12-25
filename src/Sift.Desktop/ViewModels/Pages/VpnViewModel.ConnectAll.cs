using Sift.Core.Engine;
using Sift.Core.Vpn;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class VpnViewModel
{
    private CancellationTokenSource? _bulkConnectCts;
    private bool _bulkSetupActive;

    [ObservableProperty]
    private bool _isBulkConnecting;

    public bool CanConnectAll => !IsBusy && !IsConnected && Servers.Any(r => r.CanConnect);

    partial void OnIsBulkConnectingChanged(bool value) => OnPropertyChanged(nameof(CanConnectAll));

    [RelayCommand]
    private void CancelConnectAll() => _bulkConnectCts?.Cancel();

    [RelayCommand]
    private async Task ConnectAllAsync()
    {
        if (IsBusy || IsConnected) return;
        var rows = Servers.Where(r => r.CanConnect).ToList();
        if (rows.Count == 0)
        {
            var reason = "No connectable VPN servers are shown. Install a missing client or change the filter.";
            ConnectionProgress.Fail(reason, "Cannot connect");
            Host.ShowSnackbar(reason);
            return;
        }

        var total = rows.Count;
        const string activityId = "vpn-connect-all";
        IsBusy = true;
        IsBulkConnecting = true;
        _bulkConnectCts = new CancellationTokenSource();
        var ct = _bulkConnectCts.Token;
        var firstDetail = $"Trying server 1/{total}: {ServerLabel(rows[0].Server)}…";
        ConnectionProgress.Start("Resolve & connect all", firstDetail, indeterminate: false);
        State.App.Activities.Begin(activityId, "VPN connect all", firstDetail, indeterminate: false);
        var attempted = 0;
        var skippedSetup = 0;
        string? lastError = null;
        var failedSetup = new HashSet<VpnProtocol>();
        try
        {
            for (var index = 0; index < total; index++)
            {
                ct.ThrowIfCancellationRequested();
                var server = rows[index].Server;
                var basePercent = index * 100.0 / total;
                var detail = $"Trying server {index + 1}/{total}: {ServerLabel(server)}…";
                ConnectionProgress.Report(basePercent, detail);
                State.App.Activities.Report(activityId, basePercent, detail);
                var isProxy = VpnProtocolPlanner.IsProxyOnlyCatalogEntry(server);
                if (isProxy && State.App.HttpsFiltering.GetStatus().Enabled)
                {
                    lastError = "Turn off HTTPS filtering before connecting to a proxy server.";
                    continue;
                }
                VpnProtocol? protocol = null;
                if (!isProxy)
                    protocol = VpnClientTools.SelectProtocol(server, PreferredProtocol);
                if (!isProxy && protocol is null)
                {
                    var missing = VpnClientTools.MissingClient(server, PreferredProtocol);
                    if (missing is null || !VpnClientTools.CanAutoInstall(missing.Value))
                    {
                        lastError = VpnClientTools.UnavailableReason(server, PreferredProtocol);
                        continue;
                    }
                    if (failedSetup.Contains(missing.Value))
                    {
                        skippedSetup++;
                        lastError = $"{VpnProtocolPlanner.DisplayName(missing.Value)} setup failed earlier.";
                        continue;
                    }
                    var install = await InstallForConnectAllAsync(missing.Value, index, total, activityId, ct);
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    if (!install.Success)
                    {
                        failedSetup.Add(missing.Value);
                        skippedSetup++;
                        lastError = install.Message;
                        continue;
                    }
                    ApplyFilter();
                    protocol = VpnClientTools.SelectProtocol(server, PreferredProtocol);
                    if (protocol is null)
                    {
                        lastError = VpnClientTools.UnavailableReason(server, PreferredProtocol);
                        continue;
                    }
                }

                ct.ThrowIfCancellationRequested();
                attempted++;
                var connecting = $"Server {index + 1}/{total}: connecting to {ServerLabel(server)}…";
                ConnectionProgress.Report(basePercent, connecting);
                State.App.Activities.Report(activityId, basePercent, connecting);
                _lastFilteringError = "";
                var status = await _vpn.ConnectAsync(server, protocol, isProxy ? StartFilteringForProxyAsync : StartCombinedFilteringAsync, ct);
                if (!string.IsNullOrWhiteSpace(server.OpenVpnConfig) || !string.IsNullOrWhiteSpace(server.ProxyConfig)) SaveCatalog();
                ApplyStatus(status);
                UpdateFilteringStatus();
                if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                if (status.State == VpnConnectionState.Connected)
                {
                    var verified = await VerifyInternetWithFilteringAsync(ct);
                    ApplyStatus(verified);
                    if (verified.State != VpnConnectionState.Connected || !verified.InternetOk)
                    {
                        lastError = "Internet is unreachable through Sift filtering: " + verified.Message;
                        await _vpn.DisconnectAsync();
                        ApplyStatus(_vpn.Status);
                        await StopCombinedFilteringAsync();
                        UpdateFilteringStatus();
                        var failedCheckPercent = (index + 1) * 100.0 / total;
                        var failedCheck = $"Server {index + 1}/{total} failed internet check after filtering started.";
                        ConnectionProgress.Report(failedCheckPercent, failedCheck);
                        State.App.Activities.Report(activityId, failedCheckPercent, failedCheck);
                        continue;
                    }
                    ConnectionProgress.Stop();
                    State.App.Activities.Complete(activityId,
                        $"Connected to {ServerLabel(server)} on attempt {index + 1}/{total}. Sift filtering is active.");
                    Host.ShowSnackbar(
                        $"VPN connected to {ServerLabel(server)} on attempt {index + 1}/{total} of {total}. " + FilteringStatus);
                    return;
                }
                if (_lastFilteringError.Length > 0)
                {
                    var reason = "VPN closed because Sift filtering could not start: " + _lastFilteringError;
                    await StopCombinedFilteringAsync();
                    UpdateFilteringStatus();
                    ConnectionProgress.Fail(reason, "Protection failed");
                    State.App.Activities.Fail(activityId, reason);
                    Host.ShowSnackbar(reason);
                    return;
                }

                lastError = status.Message;
                var nextPercent = (index + 1) * 100.0 / total;
                var failed = $"Server {index + 1}/{total} failed: {status.Message}";
                ConnectionProgress.Report(nextPercent, failed);
                State.App.Activities.Report(activityId, nextPercent, failed);
            }

            var summary = $"Could not connect to any VPN server. Tried {attempted} of {total}." +
                (skippedSetup > 0 ? $" {skippedSetup} server(s) skipped because setup failed." : "") +
                (lastError is not null ? " Last error: " + lastError : "");
            ConnectionProgress.Fail(summary, "Connect all failed");
            State.App.Activities.Fail(activityId, summary);
            await StopCombinedFilteringAsync();
            Host.ShowSnackbar(summary);
        }
        catch (OperationCanceledException)
        {
            var message = $"Stopped after trying {attempted} of {total} server(s).";
            ConnectionProgress.Fail(message, "Connect all stopped");
            State.App.Activities.Fail(activityId, message);
            await StopCombinedFilteringAsync();
            Host.ShowSnackbar(message);
        }
        catch (Exception ex)
        {
            var message = "Connect all failed: " + ex.Message;
            ConnectionProgress.Fail(message, "Connect all failed");
            State.App.Activities.Fail(activityId, message);
            await StopCombinedFilteringAsync();
            Host.ShowSnackbar(message);
        }
        finally
        {
            _bulkSetupActive = false;
            _bulkConnectCts?.Dispose();
            _bulkConnectCts = null;
            IsBulkConnecting = false;
            IsBusy = false;
        }
    }

    private async Task<VpnPrerequisiteInstallResult> InstallForConnectAllAsync(
        VpnProtocol missing, int index, int total, string activityId, CancellationToken ct)
    {
        var name = VpnProtocolPlanner.DisplayName(missing);
        var detail = $"Server {index + 1}/{total}: preparing the {name} installer…";
        ConnectionProgress.Report(index * 100.0 / total, detail);
        State.App.Activities.Report(activityId, index * 100.0 / total, detail);
        _bulkSetupActive = true;
        var progress = new Progress<VpnInstallProgress>(update => RunOnUi(() =>
        {
            if (!_bulkSetupActive) return;
            var fraction = update.Percent is { } percent ? percent / 100.0 : 0;
            var overall = (index + fraction) * 100.0 / total;
            ConnectionProgress.Report(overall, update.Message);
            State.App.Activities.Report(activityId, overall, update.Message);
            if (!update.Message.Contains('%')) Host.ShowSnackbar(update.Message);
        }));
        try
        {
            return await VpnPrerequisiteInstaller.EnsureInstalledAsync(missing, progress, ct);
        }
        finally
        {
            _bulkSetupActive = false;
        }
    }

    private async Task<bool> StartFilteringForProxyAsync()
    {
        _lastFilteringError = "";
        if (!State.App.LocalTunnelActive)
        {
            var tunnel = await State.App.StartLocalTunnelAsync();
            if (!tunnel.Success)
            {
                _lastFilteringError = tunnel.Message;
                return false;
            }
            _startedLocalForVpn = true;
        }
        else
        {
            var refresh = await State.App.RefreshLocalTunnelAsync();
            if (!refresh.Success)
            {
                _lastFilteringError = refresh.Message;
                return false;
            }
            await State.App.RefreshEngineIfRunningAsync();
        }
        return true;
    }

    private async Task<bool> StartCombinedFilteringAsync()
    {
        _lastFilteringError = "";
        if (!State.App.LocalTunnelActive)
        {
            var tunnel = await State.App.StartLocalTunnelAsync();
            if (!tunnel.Success)
            {
                _lastFilteringError = tunnel.Message;
                return false;
            }
            _startedLocalForVpn = true;
        }
        else
        {
            var refresh = await State.App.RefreshLocalTunnelAsync();
            if (!refresh.Success)
            {
                _lastFilteringError = refresh.Message;
                return false;
            }
            await State.App.RefreshEngineIfRunningAsync();
        }
        var https = State.App.HttpsFiltering;
        var config = https.LoadConfig();
        var status = https.GetStatus();
        if (!status.Enabled && config.Enabled && status.CertInstalled)
            _startedHttpsForVpn = (await https.EnableAsync(config.Port)).Success;
        return true;
    }

    private async Task<VpnConnectionStatus> VerifyInternetWithFilteringAsync(CancellationToken ct = default)
    {
        var checkedStatus = await _vpn.RefreshInternetAsync(ct);
        if (checkedStatus is { State: VpnConnectionState.Connected, InternetOk: true })
            return checkedStatus;
        await State.App.RefreshLocalTunnelAsync();
        await Task.Delay(500, ct);
        return await _vpn.RefreshInternetAsync(ct);
    }

    private async Task StopCombinedFilteringAsync()
    {
        if (_startedLocalForVpn)
        {
            await State.App.StopLocalTunnelAsync();
            _startedLocalForVpn = false;
        }
        if (_startedHttpsForVpn)
        {
            State.App.HttpsFiltering.Disable();
            _startedHttpsForVpn = false;
        }
        UpdateFilteringStatus();
    }

    private void UpdateFilteringStatus()
    {
        if (_vpn.Status.State != VpnConnectionState.Connected)
        {
            FilteringStatus = _lastFilteringError.Length > 0
                ? "Sift filtering did not start: " + _lastFilteringError
                : "Sift filtering starts automatically when you connect to a VPN server.";
            return;
        }
        if (_lastFilteringError.Length > 0)
        {
            FilteringStatus = "Sift filtering is not active: " + _lastFilteringError;
            return;
        }
        var parts = new List<string>();
        if (State.App.LocalTunnelActive)
            parts.Add("local DNS tunnel on 127.0.0.1:53 (all Windows DNS through the filter engine)");
        else if (State.App.Engine.State == EngineState.Running)
            parts.Add($"local DNS filtering on 127.0.0.1:{State.App.Engine.Port}");
        var httpsStatus = State.App.HttpsFiltering.GetStatus();
        if (httpsStatus.Enabled)
            parts.Add($"HTTPS filtering proxy on 127.0.0.1:{httpsStatus.Port}");
        FilteringStatus = parts.Count > 0
            ? "VPN + Sift filters active: " + string.Join(" + ", parts) + "."
            : "VPN is connected, but Sift filtering is not running.";
    }

    private static string ServerLabel(VpnServer server) =>
        server.IsImportedProfile ? server.ProfileName : $"{server.CountryLong} · {server.IP}";
}
