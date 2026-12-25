using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Sift.Core.Updates;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

public sealed record AppUpdateOutcome(bool UpdateFound, bool InstallerStarted, string Message);

/// <summary>Checks for a Sift update, downloads the installer and starts a silent install.</summary>
public sealed class AppUpdateManager
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);
    private static readonly HttpClient DownloadClient = CreateDownloadClient();
    private readonly AppState _app;
    private int _running;

    public AppUpdateManager(AppState app) => _app = app;

    /// <summary>Raised after the installer helper starts. The app must exit so files can be replaced.</summary>
    public event EventHandler? InstallerStarted;

    public void TriggerBackground()
    {
        if (!IsDue()) return;
        _ = Task.Run(async () =>
        {
            try
            {
                var outcome = await CheckAndInstallAsync(manual: false).ConfigureAwait(false);
                if (outcome.UpdateFound)
                    NotificationService.Notify("Sift update", outcome.Message);
            }
            catch (Exception)
            {
                // Background update checks must not crash the app.
            }
        });
    }

    public bool IsDue()
    {
        if (!_app.Settings.AutoAppUpdate) return false;
        var last = _app.Settings.LastAppUpdateCheckUtc;
        return last is null || DateTimeOffset.UtcNow - last.Value >= CheckInterval;
    }

    public async Task<AppUpdateOutcome> CheckAndInstallAsync(bool manual, CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
            return new AppUpdateOutcome(false, false, "An update check is already running.");
        const string activityId = "app-update";
        var started = false;
        try
        {
            _app.Activities.Begin(activityId, "Sift update", "Checking for updates…", indeterminate: true);
            var result = await UpdateCheckService.CheckAsync(_app.Settings.UpdateChannel, AppVersion.Current, ct).ConfigureAwait(false);
            _app.Settings.LastAppUpdateCheckUtc = DateTimeOffset.UtcNow;
            _app.SaveSettingsWithoutNotify();
            if (!result.UpdateAvailable || result.Release is null)
            {
                _app.Activities.Complete(activityId, result.Message);
                return new AppUpdateOutcome(false, false, result.Message);
            }

            var release = result.Release;
            if (release.InstallerUrl.Length == 0)
            {
                _app.Activities.Fail(activityId, result.Message);
                return new AppUpdateOutcome(true, false, result.Message);
            }

            _app.Activities.ReportIndeterminate(activityId, $"Downloading Sift {release.Version}…");
            var installerPath = await DownloadInstallerAsync(release, activityId, ct).ConfigureAwait(false);
            _app.Activities.ReportIndeterminate(activityId, $"Starting the Sift {release.Version} installer…");
            StartInstaller(installerPath);
            started = true;
            var message = $"Sift {release.Version} is installing. Sift restarts when it finishes.";
            _app.Activities.Complete(activityId, message);
            InstallerStarted?.Invoke(this, EventArgs.Empty);
            return new AppUpdateOutcome(true, true, message);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException
            or OperationCanceledException or InvalidOperationException or Win32Exception)
        {
            var message = UpdateErrorMessage(ex);
            _app.Activities.Fail(activityId, message);
            return new AppUpdateOutcome(false, started, message);
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    private async Task<string> DownloadInstallerAsync(UpdateRelease release, string activityId, CancellationToken ct)
    {
        var directory = Path.Combine(Path.GetTempPath(), "Sift", "Updates");
        Directory.CreateDirectory(directory);
        var name = Path.GetFileName(release.AssetName);
        if (name.Length == 0) name = $"SiftSetup-{release.Version}.exe";
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name += ".exe";
        var targetPath = Path.Combine(directory, name);
        var tempPath = targetPath + ".part";

        using var response = await DownloadClient
            .GetAsync(release.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var totalBytes = response.Content.Headers.ContentLength ?? 0;
        var buffer = new byte[128 * 1024];
        var downloaded = 0L;
        var lastReported = DateTime.UtcNow;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
        {
            while (true)
            {
                var read = await input.ReadAsync(buffer, ct).ConfigureAwait(false);
                if (read <= 0) break;
                await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                downloaded += read;
                if (totalBytes > 0 && (DateTime.UtcNow - lastReported).TotalMilliseconds >= 300)
                {
                    lastReported = DateTime.UtcNow;
                    var percent = Math.Clamp(downloaded * 100.0 / totalBytes, 0, 100);
                    _app.Activities.Report(activityId, percent, $"Downloading Sift {release.Version}… {percent:0}%");
                }
            }
        }

        if (release.Sha256.Trim().Length > 0)
        {
            var expected = release.Sha256.Trim();
            var actual = Convert.ToHexString(hash.GetHashAndReset());
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(tempPath);
                throw new InvalidDataException("The update installer failed the SHA-256 check.");
            }
        }
        if (File.Exists(targetPath)) File.Delete(targetPath);
        File.Move(tempPath, targetPath);
        return targetPath;
    }

    // Must match AppId in installer/sift.iss (Inno Setup adds the _is1 suffix to the uninstall key).
    internal const string InstallerUninstallKey = "{7E3F4C2A-9B1D-4D6E-8F4A-5C6B7D8E9F10}_is1";

    private static void StartInstaller(string installerPath)
    {
        var processPath = Environment.ProcessPath;
        var currentExe = !string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath)
            ? Path.GetFullPath(processPath)
            : Path.Combine(AppContext.BaseDirectory, "Sift.exe");

        var scriptPath = Path.Combine(Path.GetDirectoryName(installerPath)!, "sift-auto-update.ps1");
        var script = BuildInstallerScript(installerPath, currentExe);
        File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var start = new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        Process.Start(start);
    }

    internal static string BuildInstallerScript(string installerPath, string currentExePath)
    {
        var key = Escape(InstallerUninstallKey);
        return new StringBuilder()
            .AppendLine("$ErrorActionPreference = 'SilentlyContinue'")
            .AppendLine($"Start-Process -FilePath '{Escape(installerPath)}' -ArgumentList @('/SILENT','/CLOSEAPPLICATIONS','/FORCECLOSEAPPLICATIONS','/NORESTART') -Wait")
            .AppendLine("$relaunch = ''")
            .AppendLine("$uninstallKeys = @(")
            .AppendLine($"  'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{key}',")
            .AppendLine($"  'HKLM:\\SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{key}',")
            .AppendLine($"  'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{key}'")
            .AppendLine(")")
            .AppendLine("foreach ($uninstallKey in $uninstallKeys) {")
            .AppendLine("  $installDir = (Get-ItemProperty -Path $uninstallKey -Name InstallLocation -ErrorAction SilentlyContinue).InstallLocation")
            .AppendLine("  if ($installDir) {")
            .AppendLine("    $candidate = Join-Path ($installDir.Trim('\"')) 'Sift.exe'")
            .AppendLine("    if (Test-Path -LiteralPath $candidate) { $relaunch = $candidate; break }")
            .AppendLine("  }")
            .AppendLine("}")
            .AppendLine($"if (-not $relaunch) {{ $relaunch = '{Escape(currentExePath)}' }}")
            .AppendLine("if (Test-Path -LiteralPath $relaunch) { Start-Process -FilePath $relaunch }")
            .ToString();
    }

    private static string Escape(string value) => value.Replace("'", "''");

    private static string UpdateErrorMessage(Exception ex) => ex switch
    {
        HttpRequestException => "Could not download the update: " + ex.Message,
        OperationCanceledException => "The update download timed out.",
        InvalidDataException => ex.Message,
        UnauthorizedAccessException or IOException => "Could not save the update installer: " + ex.Message,
        Win32Exception => "The update installer could not start: " + ex.Message,
        _ => "Update failed: " + ex.Message,
    };

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static HttpClient CreateDownloadClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Sift/" + AppVersion.Display);
        return client;
    }
}
