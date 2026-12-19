using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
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
    DateTimeOffset? ConnectedAtUtc)
{
    public static VpnConnectionStatus Idle { get; } =
        new(VpnConnectionState.Disconnected, null, "", "", false, false, false, "", null);

    public static VpnConnectionStatus Failed(string message) =>
        new(VpnConnectionState.Faulted, null, "", "", false, false, false, message, null);
}

/// <summary>
/// Connects to a VPN Gate server with the Windows built-in L2TP/IPsec client.
/// It creates a per-user profile, dials it, verifies internet through the tunnel, and removes the profile on disconnect.
/// </summary>
public sealed class VpnConnectionService
{
    public const string ProfileName = "Sift VPN";
    private const string UserName = "vpn";
    private const string Password = "vpn";
    private const string Psk = "vpn";

    private static readonly Regex RasErrorRegex = new(@"Remote Access error (\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private VpnConnectionStatus _status = VpnConnectionStatus.Idle;

    public event EventHandler? StatusChanged;

    public VpnConnectionStatus Status => Volatile.Read(ref _status);

    /// <summary>Connects, then checks that a real HTTPS request exits through a different public IP.</summary>
    public async Task<VpnConnectionStatus> ConnectAsync(VpnServer server, CancellationToken ct = default)
    {
        if (!IPAddress.TryParse(server.IP, out var ip))
            return Update(VpnConnectionStatus.Failed("The server has an invalid IP address."));

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, Status.DirectIp, "", false, false, false,
                "Preparing the connection and checking the direct public IP…", null));

            await CleanupAsync(ct).ConfigureAwait(false);
            var direct = await VpnInternetProbe.ProbeAsync(8000, ct).ConfigureAwait(false);
            var directIp = direct.Success ? direct.Ip : "";

            Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
                $"Adding the Windows VPN profile for {server.IP}…", null));

            var add = await RunPowerShellAsync(BuildAddProfileCommand(ip.ToString()), 30000, ct).ConfigureAwait(false);
            if (add.ExitCode != 0)
            {
                await CleanupAsync(ct).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed("Could not create the VPN profile: " + Shorten(add.Output)));
            }

            Update(new VpnConnectionStatus(VpnConnectionState.Connecting, server, directIp, "", false, false, false,
                "Connecting to the VPN server…", null));

            var dial = await RunProcessAsync("rasdial.exe", $"\"{ProfileName}\" {UserName} {Password}", 50000, ct).ConfigureAwait(false);
            if (IsRasFailure(dial))
            {
                await CleanupAsync(ct).ConfigureAwait(false);
                return Update(VpnConnectionStatus.Failed(FriendlyRasError(dial.Output)));
            }

            Update(new VpnConnectionStatus(VpnConnectionState.Connected, server, directIp, "", false, false, false,
                "Connected. Checking internet access through the VPN tunnel…", DateTimeOffset.UtcNow));

            var probe = await ProbeThroughTunnelAsync(ct).ConfigureAwait(false);
            return Update(BuildConnectedStatus(server, directIp, probe));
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

    /// <summary>Re-runs the HTTPS internet probe while connected and updates the tunnel status.</summary>
    public async Task<VpnConnectionStatus> RefreshInternetAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var current = Status;
            if (current.State != VpnConnectionState.Connected || current.Server is null) return current;
            Update(current with { Message = "Checking internet through the VPN tunnel…" });
            var probe = await VpnInternetProbe.ProbeAsync(10000, ct).ConfigureAwait(false);
            return Update(BuildConnectedStatus(current.Server, current.DirectIp, probe));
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
            Update(Status with { State = VpnConnectionState.Disconnecting, Message = "Disconnecting the VPN and removing the temporary profile…" });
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
            RunProcess("rasdial.exe", $"\"{ProfileName}\" /disconnect", 4000);
            RunPowerShellSync(BuildRemoveProfileCommand(), 5000);
        }
        catch (Exception)
        {
            // App exit must not throw.
        }
    }

    private static VpnConnectionStatus BuildConnectedStatus(VpnServer server, string directIp, VpnProbeResult probe)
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
            message, DateTimeOffset.UtcNow);
    }

    private static async Task<VpnProbeResult> ProbeThroughTunnelAsync(CancellationToken ct)
    {
        VpnProbeResult probe = new(false, "", "No probe attempt");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0) await Task.Delay(1800, ct).ConfigureAwait(false);
            probe = await VpnInternetProbe.ProbeAsync(10000, ct).ConfigureAwait(false);
            if (probe.Success) break;
        }
        return probe;
    }

    private static bool IsRasFailure(ProcessResult result) =>
        result.ExitCode != 0 || RasErrorRegex.IsMatch(result.Output) || result.Output.Contains("error ", StringComparison.OrdinalIgnoreCase);

    private static string FriendlyRasError(string output)
    {
        var match = RasErrorRegex.Match(output);
        if (!match.Success) return "Windows could not connect the VPN: " + Shorten(output);
        return match.Groups[1].Value switch
        {
            "691" => "The VPN server rejected the username or password (error 691).",
            "720" => "Windows could not set up VPN network settings (error 720). The WAN Miniport networking binding may be broken.",
            "789" => "The L2TP/IPsec security negotiation failed (error 789). The server may not accept L2TP right now.",
            "809" => "The VPN server did not reply in time (error 809). The network or firewall may block L2TP.",
            "868" => "The VPN server address could not be resolved (error 868).",
            _ => $"Windows VPN connection failed (Remote Access error {match.Groups[1].Value}).",
        };
    }

    private static string Shorten(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())
            .FirstOrDefault(l => l.Length > 0) ?? "unknown error";
        return line.Length > 160 ? line[..160] : line;
    }

    private static string BuildAddProfileCommand(string ip)
    {
        var safeIp = ip.Replace("'", "", StringComparison.Ordinal);
        return "$ErrorActionPreference='Stop'; " +
               $"if (Get-VpnConnection -Name '{ProfileName}' -ErrorAction SilentlyContinue) {{ Remove-VpnConnection -Name '{ProfileName}' -Force -ErrorAction SilentlyContinue }}; " +
               $"Add-VpnConnection -Name '{ProfileName}' -ServerAddress '{safeIp}' -TunnelType L2tp -L2tpPsk '{Psk}' " +
               "-AuthenticationMethod MSChapv2 -EncryptionLevel Required -RememberCredential -Force";
    }

    private static string BuildRemoveProfileCommand() =>
        $"if (Get-VpnConnection -Name '{ProfileName}' -ErrorAction SilentlyContinue) {{ Remove-VpnConnection -Name '{ProfileName}' -Force -ErrorAction SilentlyContinue }}";

    private static Task<ProcessResult> RunPowerShellAsync(string command, int timeoutMs, CancellationToken ct)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        return RunProcessAsync("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}", timeoutMs, ct);
    }

    private static async Task CleanupAsync(CancellationToken ct)
    {
        try
        {
            await RunProcessAsync("rasdial.exe", $"\"{ProfileName}\" /disconnect", 8000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No active connection is fine.
        }
        try
        {
            await RunPowerShellAsync(BuildRemoveProfileCommand(), 12000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Missing profile is fine.
        }
    }

    private static void RunPowerShellSync(string command, int timeoutMs)
    {
        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
            RunProcess("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}", timeoutMs);
        }
        catch (Exception)
        {
            // Best effort.
        }
    }

    private static void RunProcess(string file, string args, int timeoutMs)
    {
        using var process = StartProcess(file, args);
        if (process is null) return;
        try { process.WaitForExit(timeoutMs); } catch (Exception) { /* best effort */ }
        try { if (!process.HasExited) process.Kill(true); } catch (Exception) { /* best effort */ }
    }

    private static async Task<ProcessResult> RunProcessAsync(string file, string args, int timeoutMs, CancellationToken ct)
    {
        using var process = StartProcess(file, args);
        if (process is null) return new ProcessResult(-1, file + " could not start.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timeoutMs);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { process.Kill(true); } catch (Exception) { /* best effort */ }
            return new ProcessResult(-1, file + " timed out.");
        }
        var output = ((await stdoutTask.ConfigureAwait(false)) + "\n" + (await stderrTask.ConfigureAwait(false))).Trim();
        return new ProcessResult(process.ExitCode, output);
    }

    private static Process? StartProcess(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            var process = new Process { StartInfo = psi };
            return process.Start() ? process : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private VpnConnectionStatus Update(VpnConnectionStatus status)
    {
        Volatile.Write(ref _status, status);
        StatusChanged?.Invoke(this, EventArgs.Empty);
        return status;
    }

    private readonly record struct ProcessResult(int ExitCode, string Output);
}
