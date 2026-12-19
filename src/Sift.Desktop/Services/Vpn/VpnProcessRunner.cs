using System.Diagnostics;
using System.Text;

namespace Sift.Desktop.Services;

internal readonly record struct VpnProcessResult(int ExitCode, string Output);

/// <summary>Runs VPN helper processes with timeouts and combined stdout/stderr output.</summary>
internal static class VpnProcessRunner
{
    public static Task<VpnProcessResult> RunAsync(string file, string args, int timeoutMs, CancellationToken ct) =>
        RunAsync(file, [args], timeoutMs, ct);

    public static async Task<VpnProcessResult> RunAsync(string file, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct)
    {
        using var process = StartHidden(file, args, redirectOutput: true);
        if (process is null) return new VpnProcessResult(-1, file + " could not start.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timeoutMs);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(process);
            return new VpnProcessResult(-1, file + " timed out.");
        }
        var output = ((await stdoutTask.ConfigureAwait(false)) + "\n" + (await stderrTask.ConfigureAwait(false))).Trim();
        return new VpnProcessResult(process.ExitCode, output);
    }

    public static void RunSync(string file, IReadOnlyList<string> args, int timeoutMs)
    {
        using var process = StartHidden(file, args, redirectOutput: false);
        if (process is null) return;
        try { process.WaitForExit(timeoutMs); } catch (Exception) { /* best effort */ }
        if (!process.HasExited) TryKill(process);
    }

    public static Task<VpnProcessResult> RunPowerShellAsync(string command, int timeoutMs, CancellationToken ct)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        return RunAsync("powershell.exe",
            ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", encoded],
            timeoutMs, ct);
    }

    public static void RunPowerShellSync(string command, int timeoutMs)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        RunSync("powershell.exe",
            ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", encoded],
            timeoutMs);
    }

    public static Process? StartHidden(string file, IReadOnlyList<string> args, bool redirectOutput)
    {
        try
        {
            var psi = new ProcessStartInfo(file)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = redirectOutput,
                RedirectStandardError = redirectOutput,
            };
            foreach (var arg in args) psi.ArgumentList.Add(arg);
            var process = new Process { StartInfo = psi };
            return process.Start() ? process : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(true); } catch (Exception) { /* best effort */ }
    }
}
