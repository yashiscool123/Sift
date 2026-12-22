using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Runs the OpenVPN command-line client with the server profile from the VPN Gate catalog.</summary>
internal sealed class VpnOpenVpnConnector
{
    private static readonly Regex RedirectGatewayRegex = new(
        @"(?im)^\s*redirect-gateway\b", RegexOptions.Compiled);

    private Process? _process;
    private string? _tempDir;

    public async Task<string?> ConnectAsync(VpnServer server, string executable, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(server.OpenVpnConfig))
            return "This server list entry has no OpenVPN profile. Refresh the server list and try again.";

        var dir = Path.Combine(Path.GetTempPath(), "Sift", "openvpn-" + Guid.NewGuid().ToString("N"));
        var configPath = Path.Combine(dir, "server.ovpn");
        var authPath = Path.Combine(dir, "auth.txt");
        var isCustom = server.IsImportedProfile;
        var configText = server.OpenVpnConfig;
        if (!RedirectGatewayRegex.IsMatch(configText))
            configText = configText.TrimEnd() + "\nredirect-gateway def1 bypass-dhcp\n";
        try
        {
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(configPath, configText, new UTF8Encoding(false), ct).ConfigureAwait(false);
            if (!isCustom)
                await File.WriteAllTextAsync(authPath, "vpn\nvpn\n", new UTF8Encoding(false), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDeleteDirectory(dir);
            return "Could not write the OpenVPN profile: " + ex.Message;
        }

        var args = new List<string>
        {
            "--config", configPath,
            "--verb", "3",
        };
        if (!isCustom)
        {
            args.Add("--auth-user-pass");
            args.Add(authPath);
            args.Add("--auth-nocache");
        }

        var process = StartOpenVpn(executable, args, out var started, out var log, out var sync);
        if (process is null)
        {
            TryDeleteDirectory(dir);
            return "Could not start OpenVPN at " + executable + ".";
        }

        var connected = false;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(60000);
            var delay = Task.Delay(Timeout.Infinite, timeout.Token);
            var winner = await Task.WhenAny(started.Task, delay).ConfigureAwait(false);
            if (winner == started.Task) connected = started.Task.Result;
        }

        if (!connected || process.HasExited)
        {
            var exited = process.HasExited;
            VpnProcessRunner.TryKill(process);
            process.Dispose();
            var detail = Summary(log, sync);
            TryDeleteDirectory(dir);
            if (ct.IsCancellationRequested) return "OpenVPN connection was cancelled.";
            return exited && detail.Length > 0
                ? "OpenVPN failed: " + detail
                : "OpenVPN did not connect within 60 seconds. " + detail;
        }

        _process = process;
        _tempDir = dir;
        return null;
    }

    public Task DisconnectAsync()
    {
        Stop();
        return Task.CompletedTask;
    }

    public void StopOnExit() => Stop();

    private static Process? StartOpenVpn(
        string executable,
        IReadOnlyList<string> args,
        out TaskCompletionSource<bool> started,
        out StringBuilder log,
        out object sync)
    {
        var startedSource = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var outputLog = new StringBuilder();
        var gate = new object();

        void HandleLine(string? line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            var text = line.Trim();
            lock (gate)
            {
                if (outputLog.Length < 4000) outputLog.AppendLine(text);
            }
            if (text.Contains("Initialization Sequence Completed", StringComparison.OrdinalIgnoreCase))
                startedSource.TrySetResult(true);
            else if (text.StartsWith("AUTH_FAILED", StringComparison.OrdinalIgnoreCase) ||
                     text.StartsWith("Options error", StringComparison.OrdinalIgnoreCase) ||
                     text.Contains("Exiting due to fatal error", StringComparison.OrdinalIgnoreCase))
                startedSource.TrySetResult(false);
        }

        try
        {
            var psi = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var arg in args) psi.ArgumentList.Add(arg);
            var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => HandleLine(e.Data);
            process.ErrorDataReceived += (_, e) => HandleLine(e.Data);
            process.Exited += (_, _) => startedSource.TrySetResult(false);
            if (!process.Start())
            {
                process.Dispose();
                started = startedSource;
                log = outputLog;
                sync = gate;
                return null;
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            started = startedSource;
            log = outputLog;
            sync = gate;
            return process;
        }
        catch (Exception)
        {
            started = startedSource;
            log = outputLog;
            sync = gate;
            return null;
        }
    }

    private static string Summary(StringBuilder log, object sync)
    {
        string text;
        lock (sync) text = log.ToString();
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        var errorLine = lines.LastOrDefault(IsErrorLine);
        var summary = errorLine ?? string.Join(" | ", lines.TakeLast(2));
        foreach (var noise in new[] { "Options error: " })
        {
            if (summary.StartsWith(noise, StringComparison.OrdinalIgnoreCase))
                summary = summary[noise.Length..];
        }
        return summary.Length > 220 ? summary[..220] : summary;
    }

    private static bool IsErrorLine(string line) =>
        line.StartsWith("AUTH_FAILED", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("Options error", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("TLS Error", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("Exiting due to fatal error", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("TLS handshake failed", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("Cannot resolve host address", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("Connection refused", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("Network is unreachable", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("No route to host", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("Connection timed out", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("Error", StringComparison.OrdinalIgnoreCase) ||
        line.Contains(" failed", StringComparison.OrdinalIgnoreCase) ||
        line.Contains(" error", StringComparison.OrdinalIgnoreCase);

    private void Stop()
    {
        if (_process is not null)
        {
            VpnProcessRunner.TryKill(_process);
            try { _process.Dispose(); } catch (Exception) { /* best effort */ }
            _process = null;
        }
        if (_tempDir is not null)
        {
            TryDeleteDirectory(_tempDir);
            _tempDir = null;
        }
    }

    private static void TryDeleteDirectory(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch (Exception) { /* best effort */ }
    }
}
