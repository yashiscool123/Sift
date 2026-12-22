using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Sift.Core.SystemIntegration;

namespace Sift.Desktop.Services;

/// <summary>Starts Sift.Admin.exe with UAC approval and returns its real result.</summary>
public static class AdminLauncher
{
    public static string? FindAdminExe()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Sift.Admin.exe");
        if (File.Exists(local)) return local;
        var config = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Sift.Admin", "bin", config, "net10.0", "Sift.Admin.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public static string? FindServiceExe()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Sift.Service.exe");
        if (File.Exists(local)) return local;
        var config = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Sift.Service", "bin", config, "net10.0", "Sift.Service.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public static Process StartElevated(string arguments)
    {
        var admin = FindAdminExe();
        if (admin is null)
            throw new InvalidOperationException("Sift.Admin.exe was not found. Build the solution or run the installer.");
        var psi = new ProcessStartInfo(admin)
        {
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        return Process.Start(psi) ?? throw new InvalidOperationException("Administrator helper did not start.");
    }

    public static async Task<SystemActionResult> RunAsync(string arguments, int timeoutMs = 90000)
    {
        var admin = FindAdminExe();
        if (admin is null)
            return new SystemActionResult(false, "Sift.Admin.exe was not found. Build the solution or run the installer.");
        var resultFile = Path.Combine(Path.GetTempPath(), "sift-admin-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var psi = new ProcessStartInfo(admin)
            {
                Arguments = $"{arguments} --result \"{resultFile}\"",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var process = Process.Start(psi);
            if (process is null) return new SystemActionResult(false, "Administrator helper did not start.");
            using var timeout = new CancellationTokenSource(timeoutMs);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new SystemActionResult(false, "Administrator action timed out.");
            }
            if (File.Exists(resultFile))
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<SystemActionResult>(await File.ReadAllTextAsync(resultFile).ConfigureAwait(false));
                    if (parsed is not null) return parsed;
                }
                catch (Exception ex) when (ex is IOException or JsonException) { }
            }
            return process.ExitCode == 0
                ? new SystemActionResult(true, "Administrator action completed.")
                : new SystemActionResult(false, $"Administrator action failed (exit code {process.ExitCode}).");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new SystemActionResult(false, "Administrator approval was cancelled. Nothing was changed.");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return new SystemActionResult(false, "Could not start the administrator helper: " + ex.Message);
        }
        finally
        {
            try { if (File.Exists(resultFile)) File.Delete(resultFile); } catch (Exception) { }
        }
    }
}
