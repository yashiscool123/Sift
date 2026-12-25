using System.Net;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

public enum VpnConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Disconnecting,
    Faulted,
}

public sealed record VpnConnectionStatus(
    VpnConnectionState State,
    VpnServer? Server,
    string DirectIp,
    string ExitIp,
    bool InternetCheckDone,
    bool InternetOk,
    bool TunnelVerified,
    string Message,
    DateTimeOffset? ConnectedAtUtc,
    VpnProtocol? Protocol = null)
{
    public static VpnConnectionStatus Idle { get; } =
        new(VpnConnectionState.Disconnected, null, "", "", false, false, false, "", null);

    public static VpnConnectionStatus Failed(string message) =>
        new(VpnConnectionState.Faulted, null, "", "", false, false, false, message, null);
}

/// <summary>
/// Connects to a VPN Gate server with SSTP or L2TP/IPsec through Windows,
/// or with OpenVPN / SoftEther when those optional clients are installed.
/// </summary>
public sealed class VpnConnectionService
{
    public const string ProfileName = "Sift VPN";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly VpnCatalogConfigResolver _configResolver = new();
    private readonly VpnOpenVpnConnector _openVpn = new();
    private readonly VpnSoftEtherConnector _softEther = new();
    private readonly VpnWireGuardConnector _wireGuard = new();
    private readonly VpnProxyConnector _proxy = new();
    private int _proxyPort;
    private bool _proxySystemProxySet;
    private VpnConnectionStatus _status = VpnConnectionStatus.Idle;

    public event EventHandler? StatusChanged;

    public VpnConnectionStatus Status => Volatile.Read(ref _status);

    /// <summary>Connects, optionally starts local filtering before probing, then checks that a real HTTPS request exits through the tunnel.</summary>
    public Task<VpnConnectionStatus> ConnectAsync(VpnServer server, VpnProtocol? preferred = null, CancellationToken ct = default) =>
        ConnectAsync(server, preferred, beforeProbeAsync: null, ct);

    public async Task<VpnConnectionStatus> ConnectAsync(
        VpnServer server,
        VpnProtocol? preferred,
        Func<Task<bool>>? beforeProbeAsync,
        CancellationToken ct = default)
    {
        if (!VpnProtocolPlanner.IsProxyOnlyCatalogEntry(server) &&
            !server.IsImportedProfile && !IPAddress.TryParse(server.IP, out _))
            return Update(VpnConnectionStatus.Failed("The server has an invalid IP address."));
        if (server.IsImportedProfile && string.IsNullOrWhiteSpace(server.IP))
            return Update(VpnConnectionStatus.Failed("The profile has no server endpoint."));

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, Status.DirectIp, "", false, false, false,
                "Preparing the connection and checking the direct public IP…", null));

            await CleanupAsync(ct).ConfigureAwait(false);
            var direct = await VpnInternetProbe.ProbeAsync(8000, ct).ConfigureAwait(false);
            var directIp = direct.Success ? direct.Ip : "";

            if (VpnProtocolPlanner.IsProxyOnlyCatalogEntry(server))
                return await ConnectProxyCoreAsync(server, directIp, beforeProbeAsync, ct).ConfigureAwait(false);

            var protocol = VpnClientTools.SelectProtocol(server, preferred);
            if (protocol is null)
            {
                await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed(VpnClientTools.UnavailableReason(server, preferred)));
            }

            if (protocol.Value == VpnProtocol.OpenVpn && string.IsNullOrWhiteSpace(server.OpenVpnConfig))
            {
                Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
                    "Downloading the OpenVPN config for this server…", null, protocol));
                var resolved = await _configResolver.ResolveOpenVpnConfigAsync(server, ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(resolved.Config))
                {
                    await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                    return Update(VpnConnectionStatus.Failed(resolved.Error ?? "Could not download the OpenVPN config."));
                }
                server.OpenVpnConfig = resolved.Config;
                server.HasOpenVpnConfig = true;
                if (string.IsNullOrWhiteSpace(server.OpenVpnRemote)) server.OpenVpnRemote = server.HostName;
                if (server.OpenVpnPort <= 0) server.OpenVpnPort = VpnCatalogConfigResolver.ProxyFreeOnlyOpenVpnPort;
            }

            var protocolName = VpnProtocolPlanner.DisplayName(protocol.Value);
            Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
                $"Connecting with {protocolName} to {server.IP}…", null, protocol));

            var error = protocol.Value switch
            {
                VpnProtocol.L2tp or VpnProtocol.Sstp =>
                    await VpnRasConnector.ConnectAsync(server, protocol.Value, ct).ConfigureAwait(false),
                VpnProtocol.OpenVpn when VpnClientTools.OpenVpnExecutable is { } openVpnPath =>
                    await _openVpn.ConnectAsync(server, openVpnPath, ct).ConfigureAwait(false),
                VpnProtocol.SoftEther when VpnClientTools.SoftEtherVpnCmd is { } vpncmdPath =>
                    await _softEther.ConnectAsync(server, vpncmdPath, ct).ConfigureAwait(false),
                VpnProtocol.WireGuard when VpnClientTools.WireGuardExecutable is { } wireGuardPath =>
                    await _wireGuard.ConnectAsync(server, wireGuardPath, ct).ConfigureAwait(false),
                _ => $"The {protocolName} client is not available.",
            };
            if (error is not null)
            {
                await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed(error));
            }

            Update(new VpnConnectionStatus(VpnConnectionState.Connected, server, directIp, "", false, false, false,
                "Connected. Enabling Sift filtering and checking internet access…", DateTimeOffset.UtcNow, protocol));

            if (beforeProbeAsync is not null)
            {
                var filterReady = await beforeProbeAsync().ConfigureAwait(false);
                if (!filterReady)
                {
                    await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                    return Update(VpnConnectionStatus.Failed(
                        "VPN closed because Sift filtering could not start."));
                }
            }

            var probe = await ProbeThroughTunnelAsync(ct).ConfigureAwait(false);
            if (!probe.Success)
            {
                await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed(
                    "Connected, but no internet access was detected through the VPN. The connection was closed."));
            }
            return Update(BuildConnectedStatus(server, protocol.Value, directIp, probe));
        }
        catch (OperationCanceledException)
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed("The VPN connection was cancelled."));
        }
        catch (Exception ex)
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed("VPN error: " + ex.Message));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<VpnConnectionStatus> ConnectProxyCoreAsync(
        VpnServer server, string directIp, Func<Task<bool>>? beforeProbeAsync, CancellationToken ct)
    {
        var display = server.CatalogProtocol;
        var key = VpnProtocolPlanner.ProxyProtocolKey(server);
        Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
            $"Downloading the {display} config for this server…", null));
        var resolved = await _configResolver.ResolveProxyConfigAsync(server, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(resolved.Config))
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed(resolved.Error ?? "Could not download the proxy config."));
        }
        server.ProxyConfig = resolved.Config;
        var parsed = VpnProxyConfigParser.Parse(resolved.Config);
        if (!parsed.Success)
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed(parsed.Error));
        }

        Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
            $"Starting the {display} proxy…", null));
        var started = await _proxy.ConnectAsync(key, parsed.ConfigJson, ct).ConfigureAwait(false);
        if (started.Error is not null || started.Port <= 0)
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed(started.Error ?? "Could not start the proxy helper."));
        }
        _proxyPort = started.Port;
        SystemProxyManager.BackupAndEnable(_proxyPort);
        _proxySystemProxySet = true;

        Update(new VpnConnectionStatus(VpnConnectionState.Connected, server, directIp, "", false, false, false,
            $"Connected through the {display} proxy. Enabling Sift filtering and checking internet access…",
            DateTimeOffset.UtcNow, null));

        if (beforeProbeAsync is not null)
        {
            var filterReady = await beforeProbeAsync().ConfigureAwait(false);
            if (!filterReady)
            {
                await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed("Proxy closed because Sift filtering could not start."));
            }
        }

        var probe = await ProbeThroughProxyAsync(ct).ConfigureAwait(false);
        if (!probe.Success)
        {
            await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
            return Update(VpnConnectionStatus.Failed(
                "Connected, but no internet access was detected through the proxy. The connection was closed."));
        }
        return Update(BuildProxyConnectedStatus(server, directIp, probe));
    }

    private async Task<VpnProbeResult> ProbeThroughProxyAsync(CancellationToken ct)
    {
        VpnProbeResult probe = new(false, "", "No probe attempt");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0) await Task.Delay(1500, ct).ConfigureAwait(false);
            probe = await VpnInternetProbe.ProbeAsync(12000, ct, _proxyPort).ConfigureAwait(false);
            if (probe.Success) break;
        }
        return probe;
    }

    /// <summary>Re-runs the HTTPS internet probe while connected and updates the tunnel status.</summary>
    public async Task<VpnConnectionStatus> RefreshInternetAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var current = Status;
            if (current.State != VpnConnectionState.Connected || current.Server is null) return current;
            Update(current with { Message = "Checking internet through the VPN tunnel…" });
            var probe = _proxyPort > 0
                ? await VpnInternetProbe.ProbeAsync(12000, ct, _proxyPort).ConfigureAwait(false)
                : await VpnInternetProbe.ProbeAsync(10000, ct).ConfigureAwait(false);
            if (!probe.Success)
            {
                await CleanupAsync(CancellationToken.None).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed(
                    "Internet access through the VPN was lost. The VPN connection was closed."));
            }
            if (_proxyPort > 0) return Update(BuildProxyConnectedStatus(current.Server, current.DirectIp, probe));
            var protocol = current.Protocol ?? VpnProtocol.L2tp;
            return Update(BuildConnectedStatus(current.Server, protocol, current.DirectIp, probe));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Status.State == VpnConnectionState.Disconnected && Status.Message.Length == 0) return;
            Update(Status with { State = VpnConnectionState.Disconnecting, Message = "Disconnecting the VPN and removing temporary settings…" });
            await CleanupAsync(ct).ConfigureAwait(false);
            var probe = await VpnInternetProbe.ProbeAsync(8000, ct).ConfigureAwait(false);
            Update(new VpnConnectionStatus(VpnConnectionState.Disconnected, null, probe.Success ? probe.Ip : Status.DirectIp,
                "", false, false, false, "", null));
        }
        catch (OperationCanceledException)
        {
            Update(VpnConnectionStatus.Idle);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Best-effort synchronous cleanup when the app closes.</summary>
    public void StopOnExit()
    {
        try
        {
            if (Status.State != VpnConnectionState.Connected && Status.State != VpnConnectionState.Connecting) return;
            _openVpn.StopOnExit();
            _softEther.StopOnExit();
            _wireGuard.StopOnExit();
            _proxy.StopOnExit();
            if (_proxySystemProxySet)
            {
                SystemProxyManager.Restore();
                _proxySystemProxySet = false;
            }
            VpnRasConnector.StopOnExit();
        }
        catch (Exception)
        {
            // App exit must not throw.
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        await _openVpn.DisconnectAsync().ConfigureAwait(false);
        await _softEther.DisconnectAsync(ct).ConfigureAwait(false);
        await _wireGuard.DisconnectAsync(ct).ConfigureAwait(false);
        await VpnRasConnector.DisconnectAsync(ct).ConfigureAwait(false);
        _proxy.Stop();
        _proxyPort = 0;
        if (_proxySystemProxySet)
        {
            try { SystemProxyManager.Restore(); } catch (Exception) { /* best effort */ }
            _proxySystemProxySet = false;
        }
    }

    private static VpnConnectionStatus BuildProxyConnectedStatus(VpnServer server, string directIp, VpnProbeResult probe)
    {
        var internetOk = probe.Success;
        var verified = internetOk && directIp.Length > 0 && !string.Equals(probe.Ip, directIp, StringComparison.OrdinalIgnoreCase);
        var message = (verified, internetOk) switch
        {
            (true, _) => $"Connected through the {server.CatalogProtocol} proxy using Windows system proxy. The exit IP differs from the direct IP. Apps that ignore Windows proxy settings are not tunneled.",
            (false, true) => $"Connected through the {server.CatalogProtocol} proxy using Windows system proxy, but the exit IP was not verified. Apps that ignore Windows proxy settings are not tunneled.",
            _ => $"Connected through the {server.CatalogProtocol} proxy, but the internet check failed.",
        };
        return new VpnConnectionStatus(VpnConnectionState.Connected, server, directIp, probe.Ip, true, internetOk, verified,
            message, DateTimeOffset.UtcNow, null);
    }

    private static VpnConnectionStatus BuildConnectedStatus(VpnServer server, VpnProtocol protocol, string directIp, VpnProbeResult probe)
    {
        var internetOk = probe.Success;
        var verified = internetOk && directIp.Length > 0 && !string.Equals(probe.Ip, directIp, StringComparison.OrdinalIgnoreCase);
        var message = (verified, internetOk, directIp.Length > 0) switch
        {
            (true, _, _) => "All internet traffic is routed through the VPN server. The exit IP differs from the direct IP.",
            (false, true, false) => "Internet works, but the direct IP could not be checked, so the tunnel route is not verified.",
            (false, true, true) => "Internet works, but the exit IP equals the direct IP. Traffic is not verified through the tunnel.",
            _ => "Connected, but the internet check failed. Traffic may not reach the internet through the VPN.",
        };
        return new VpnConnectionStatus(VpnConnectionState.Connected, server, directIp, probe.Ip, true, internetOk, verified,
            message, DateTimeOffset.UtcNow, protocol);
    }

    private static async Task<VpnProbeResult> ProbeThroughTunnelAsync(CancellationToken ct)
    {
        VpnProbeResult probe = new(false, "", "No probe attempt");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Task.Delay(2000, ct).ConfigureAwait(false);
            probe = await VpnInternetProbe.ProbeAsync(10000, ct).ConfigureAwait(false);
            if (probe.Success) break;
        }
        return probe;
    }

    private VpnConnectionStatus Update(VpnConnectionStatus status)
    {
        Volatile.Write(ref _status, status);
        StatusChanged?.Invoke(this, EventArgs.Empty);
        return status;
    }
}
