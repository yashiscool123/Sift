using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;

namespace Sift.Desktop.Services;

public sealed record LocalTunnelResult(bool Success, bool SystemDnsApplied, string Message);

/// <summary>Runs the loopback DNS relay and the elevated DNS point/restore helper for Start filtering.</summary>
public sealed class LocalTunnelManager : IDisposable
{
    private readonly object _gate = new();
    private DnsRelay? _relay;
    private DnsRelay? _relayV6;
    private Process? _helper;
    private string? _controlFile;
    private string? _readyFile;
    private bool _systemDnsApplied;

    public bool IsSystemDnsApplied
    {
        get { lock (_gate) return _systemDnsApplied; }
    }

    public static bool IsSystemTunnelEnabled
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("SIFT_LOCAL_TUNNEL");
            return !(string.Equals(value, "off", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(value, "0", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(value, "false", StringComparison.OrdinalIgnoreCase));
        }
    }

    public async Task<LocalTunnelResult> StartAsync(int processId, int enginePort, string dataDir,
        CancellationToken ct = default)
    {
        if (!IsSystemTunnelEnabled)
            return new LocalTunnelResult(true, false, "Local tunnel is off in this test session.");

        lock (_gate)
        {
            if (_helper is { HasExited: false } && _systemDnsApplied)
                return new LocalTunnelResult(true, true, "Local tunnel is already active.");
        }

        var relay = new DnsRelay(IPAddress.Loopback, 53, enginePort);
        try
        {
            await relay.StartAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Net.Sockets.SocketException)
        {
            return new LocalTunnelResult(false, false, ex.Message);
        }
        DnsRelay? relayV6 = null;
        if (System.Net.Sockets.Socket.OSSupportsIPv6)
        {
            var candidateV6 = new DnsRelay(IPAddress.IPv6Loopback, 53, enginePort);
            try
            {
                await candidateV6.StartAsync(ct).ConfigureAwait(false);
                relayV6 = candidateV6;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Net.Sockets.SocketException)
            {
                await candidateV6.DisposeAsync().ConfigureAwait(false);
            }
        }

        var dir = Path.Combine(dataDir, "local-tunnel");
        var controlFile = Path.Combine(dir, "control.txt");
        var readyFile = Path.Combine(dir, "ready.json");
        Process? helper = null;
        try
        {
            Directory.CreateDirectory(dir);
            TryDelete(readyFile);
            await File.WriteAllTextAsync(controlFile, "run", ct).ConfigureAwait(false);
            var ipv6Arg = relayV6 is not null ? "" : " --no-v6";
            helper = AdminLauncher.StartElevated(
                $"local-tunnel {processId} \"{controlFile}\" \"{readyFile}\"{ipv6Arg}");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            await relay.DisposeAsync().ConfigureAwait(false);
            if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
            return new LocalTunnelResult(false, false, "Administrator approval was cancelled. Nothing was changed.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            await relay.DisposeAsync().ConfigureAwait(false);
            if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
            return new LocalTunnelResult(false, false, ex.Message);
        }

        if (helper is null)
        {
            await relay.DisposeAsync().ConfigureAwait(false);
            if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
            return new LocalTunnelResult(false, false, "Administrator helper did not start.");
        }

        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(readyFile))
            {
                try
                {
                    var result = JsonSerializer.Deserialize<SystemActionResult>(await File.ReadAllTextAsync(readyFile, ct).ConfigureAwait(false));
                    if (result is not null)
                    {
                        if (result.Success)
                        {
                            lock (_gate)
                            {
                                _relay = relay;
                                _relayV6 = relayV6;
                                _helper = helper;
                                _controlFile = controlFile;
                                _readyFile = readyFile;
                                _systemDnsApplied = true;
                            }
                            return new LocalTunnelResult(true, true, result.Message);
                        }
                        try { if (!helper.HasExited) helper.Kill(); } catch (Exception) { }
                        await relay.DisposeAsync().ConfigureAwait(false);
                        if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
                        return new LocalTunnelResult(false, false, result.Message);
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException) { }
            }
            if (helper.HasExited)
            {
                await relay.DisposeAsync().ConfigureAwait(false);
                if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
                return new LocalTunnelResult(false, false, "Administrator helper stopped before the local tunnel started.");
            }
            await Task.Delay(150, ct).ConfigureAwait(false);
        }

        try { if (!helper.HasExited) helper.Kill(); } catch (Exception) { }
        await relay.DisposeAsync().ConfigureAwait(false);
        if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
        return new LocalTunnelResult(false, false, "Administrator helper did not report ready within 60 seconds.");
    }

    public async Task<LocalTunnelResult> PauseAsync(CancellationToken ct = default)
    {
        string? controlFile;
        Process? helper;
        bool applied;
        lock (_gate)
        {
            controlFile = _controlFile;
            helper = _helper;
            applied = _systemDnsApplied;
        }
        if (!IsSystemTunnelEnabled || controlFile is null || helper is null || helper.HasExited || !applied)
            return new LocalTunnelResult(true, false, "Local tunnel paused.");

        try
        {
            await File.WriteAllTextAsync(controlFile, "pause", ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LocalTunnelResult(false, true, "Could not pause the local tunnel: " + ex.Message);
        }

        var restored = await WaitForBackupAsync(false, helper, TimeSpan.FromSeconds(8), ct).ConfigureAwait(false);
        if (!restored)
            return new LocalTunnelResult(false, true, "Windows DNS was not restored in time.");
        lock (_gate) _systemDnsApplied = false;
        return new LocalTunnelResult(true, false, "Local tunnel paused. Windows DNS restored.");
    }

    public async Task<LocalTunnelResult> ResumeAsync(CancellationToken ct = default)
    {
        string? controlFile;
        string? readyFile;
        Process? helper;
        lock (_gate)
        {
            controlFile = _controlFile;
            readyFile = _readyFile;
            helper = _helper;
        }
        if (!IsSystemTunnelEnabled || controlFile is null || readyFile is null || helper is null || helper.HasExited)
            return new LocalTunnelResult(true, false, "Local tunnel resumed.");

        try
        {
            TryDelete(readyFile);
            await File.WriteAllTextAsync(controlFile, "run", ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LocalTunnelResult(false, false, "Could not resume the local tunnel: " + ex.Message);
        }

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(readyFile))
            {
                lock (_gate) _systemDnsApplied = true;
                return new LocalTunnelResult(true, true, "Local tunnel active. Windows DNS restored to the local filter.");
            }
            if (helper.HasExited)
                return new LocalTunnelResult(false, false, "Administrator helper stopped while resuming the local tunnel.");
            await Task.Delay(150, ct).ConfigureAwait(false);
        }
        return new LocalTunnelResult(false, false, "Windows DNS was not pointed to the local tunnel in time.");
    }

    /// <summary>Asks the elevated helper to point newly active adapters (such as a VPN adapter) at loopback.</summary>
    public async Task<LocalTunnelResult> RefreshAsync(CancellationToken ct = default)
    {
        string? controlFile;
        string? readyFile;
        Process? helper;
        bool applied;
        lock (_gate)
        {
            controlFile = _controlFile;
            readyFile = _readyFile;
            helper = _helper;
            applied = _systemDnsApplied;
        }
        if (!IsSystemTunnelEnabled || controlFile is null || readyFile is null || helper is null || helper.HasExited || !applied)
            return new LocalTunnelResult(true, applied, "Local tunnel refreshed.");

        try
        {
            TryDelete(readyFile);
            await File.WriteAllTextAsync(controlFile, "apply", ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LocalTunnelResult(false, true, "Could not update local DNS adapters: " + ex.Message);
        }

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(readyFile))
            {
                try
                {
                    var result = JsonSerializer.Deserialize<SystemActionResult>(
                        await File.ReadAllTextAsync(readyFile, ct).ConfigureAwait(false));
                    if (result is not null)
                        return new LocalTunnelResult(result.Success, result.Success, result.Message);
                }
                catch (Exception ex) when (ex is IOException or JsonException) { }
            }
            if (helper.HasExited)
                return new LocalTunnelResult(false, true, "Administrator helper stopped while updating local DNS.");
            await Task.Delay(150, ct).ConfigureAwait(false);
        }
        return new LocalTunnelResult(false, true, "Windows DNS was not updated for the new VPN adapter in time.");
    }

    public async Task StopAsync()
    {
        DnsRelay? relay;
        DnsRelay? relayV6;
        Process? helper;
        string? controlFile;
        string? readyFile;
        bool applied;
        lock (_gate)
        {
            relay = _relay;
            relayV6 = _relayV6;
            helper = _helper;
            controlFile = _controlFile;
            readyFile = _readyFile;
            applied = _systemDnsApplied;
            _relay = null;
            _relayV6 = null;
            _helper = null;
            _controlFile = null;
            _readyFile = null;
            _systemDnsApplied = false;
        }

        if (controlFile is not null)
        {
            try { await File.WriteAllTextAsync(controlFile, "stop").ConfigureAwait(false); } catch (Exception) { }
        }

        if (helper is not null && applied)
            await WaitForBackupAsync(false, helper, TimeSpan.FromSeconds(6), CancellationToken.None).ConfigureAwait(false);

        if (relay is not null) await relay.DisposeAsync().ConfigureAwait(false);
        if (relayV6 is not null) await relayV6.DisposeAsync().ConfigureAwait(false);
        if (helper is not null)
        {
            if (!helper.HasExited)
                await WaitForExitAsync(helper, TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            helper.Dispose();
        }
        if (controlFile is not null) TryDelete(controlFile);
        if (readyFile is not null) TryDelete(readyFile);
    }

    public void StopOnExit()
    {
        DnsRelay? relay;
        DnsRelay? relayV6;
        Process? helper;
        string? controlFile;
        lock (_gate)
        {
            relay = _relay;
            relayV6 = _relayV6;
            helper = _helper;
            controlFile = _controlFile;
            _relay = null;
            _relayV6 = null;
            _helper = null;
            _controlFile = null;
            _readyFile = null;
            _systemDnsApplied = false;
        }
        if (controlFile is not null)
        {
            try { File.WriteAllText(controlFile, "stop"); } catch (Exception) { }
        }
        relay?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        relayV6?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        helper?.Dispose();
    }

    public void Dispose() => StopOnExit();

    private static async Task<bool> WaitForBackupAsync(bool expectedExists, Process helper, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(MachinePaths.DnsBackupFile) == expectedExists) return true;
            if (helper.HasExited) return File.Exists(MachinePaths.DnsBackupFile) == expectedExists;
            try { await Task.Delay(120, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return false; }
        }
        return File.Exists(MachinePaths.DnsBackupFile) == expectedExists;
    }

    private static async Task WaitForExitAsync(Process helper, TimeSpan timeout)
    {
        try { await helper.WaitForExitAsync(new CancellationTokenSource(timeout).Token).ConfigureAwait(false); }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException) { }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
