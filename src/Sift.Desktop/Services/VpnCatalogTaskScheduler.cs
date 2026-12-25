using System.Diagnostics;
using System.IO;
using Sift.Core.Models;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Keeps the per-user Windows scheduled task in sync with the VPN auto-update settings.</summary>
/// <remarks>
/// Calls to <see cref="Sync"/> never block the caller. schtasks runs on a background worker,
/// and only the newest pending settings are applied after the current schtasks call finishes.
/// </remarks>
public static class VpnCatalogTaskScheduler
{
    private static readonly object Gate = new();
    private static string? _lastSignature;
    private static string? _pendingSignature;
    private static int _pendingHours;
    private static string _pendingExe = "";
    private static bool _workerRunning;
    private static readonly bool DisabledForIsolatedData = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SIFT_DATA_DIR"));

    public static void Sync(AppSettings settings)
    {
        if (DisabledForIsolatedData || !settings.OnboardingCompleted) return;
        var hours = VpnAutoUpdate.ShouldRun(settings.VpnAutoUpdate, settings.VpnUpdateFrequency)
            ? VpnCatalogRefreshSchedule.IntervalHours(settings.VpnUpdateFrequency)
            : 0;
        var exe = Environment.ProcessPath ?? "";
        if (hours > 0 && (exe.Length == 0 || !File.Exists(exe))) return;
        var signature = $"{hours}|{exe}";
        lock (Gate)
        {
            if (signature == _lastSignature || signature == _pendingSignature) return;
            _pendingSignature = signature;
            _pendingHours = hours;
            _pendingExe = exe;
            if (_workerRunning) return;
            _workerRunning = true;
        }
        _ = Task.Run(DrainAsync);
    }

    private static async Task DrainAsync()
    {
        while (true)
        {
            string signature;
            int hours;
            string exe;
            lock (Gate)
            {
                if (_pendingSignature is null)
                {
                    _workerRunning = false;
                    return;
                }
                signature = _pendingSignature;
                hours = _pendingHours;
                exe = _pendingExe;
                _pendingSignature = null;
            }
            var args = hours > 0
                ? VpnCatalogRefreshSchedule.BuildCreateArguments(TaskName, exe, hours, DateTime.Now)
                : VpnCatalogRefreshSchedule.BuildDeleteArguments(TaskName);
            var ok = await Task.Run(() => Run(args)).ConfigureAwait(false);
            lock (Gate)
            {
                if (ok) _lastSignature = signature;
                else if (_lastSignature == signature) _lastSignature = null;
            }
        }
    }

    private static string TaskName => VpnCatalogRefreshSchedule.TaskNameFor(Environment.UserName);

    private static bool Run(IReadOnlyList<string> args)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var arg in args) psi.ArgumentList.Add(arg);
            using var process = Process.Start(psi);
            if (process is null) return false;
            _ = process.StandardOutput.ReadToEnd();
            _ = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(10000))
            {
                try { process.Kill(true); } catch (Exception) { }
                return false;
            }
            // Deleting a task that does not exist is already in the wanted state.
            if (args.Count > 0 && args[0] == "/Delete") return true;
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }
}
