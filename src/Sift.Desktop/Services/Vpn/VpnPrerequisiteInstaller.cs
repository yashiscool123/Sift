using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

internal sealed record VpnPrerequisiteInstallResult(bool Success, string Message);

internal sealed record VpnInstallProgress(string Message, int? Percent);

/// <summary>Downloads and installs the official OpenVPN or WireGuard client when a server needs it.</summary>
internal static class VpnPrerequisiteInstaller
{
    private const long MaxInstallerBytes = 200L * 1024 * 1024;
    private static readonly HttpClient Client = CreateClient();

    public static async Task<VpnPrerequisiteInstallResult> EnsureInstalledAsync(
        VpnProtocol prerequisite, IProgress<VpnInstallProgress>? progress = null, CancellationToken ct = default)
    {
        var name = VpnProtocolPlanner.DisplayName(prerequisite);
        if (!VpnProtocolPlanner.CanAutoInstall(prerequisite))
            return new(false, $"{name} has no silent installer. Install it manually, then try again.");

        VpnClientTools.InvalidateCache();
        if (VpnClientTools.IsAvailable(prerequisite))
            return new(true, $"{name} is already installed.");

        var arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => "amd64",
        };
        var dir = Path.Combine(Path.GetTempPath(), "Sift", "prereq-" + Guid.NewGuid().ToString("N"));
        var logPath = Path.Combine(dir, "install.log");
        var installerPath = Path.Combine(dir, name.Replace(' ', '-') + ".msi");
        try
        {
            Directory.CreateDirectory(dir);
            progress?.Report(new($"Finding the official {name} installer for this PC…", null));
            var url = await FindInstallerUrlAsync(prerequisite, arch, ct).ConfigureAwait(false);
            await DownloadAsync(url, installerPath, name, progress, ct).ConfigureAwait(false);

            progress?.Report(new($"Downloaded {name} MSI. Checking the Authenticode signature and publisher…", null));
            var verification = InstallerSignatureVerifier.VerifyVpnMsi(installerPath, prerequisite);
            if (!verification.Success)
            {
                progress?.Report(new($"{name} MSI verification failed: {verification.Message}", null));
                return new(false, $"Could not install {name}: {verification.Message}");
            }

            var vendor = prerequisite == VpnProtocol.OpenVpn ? "openvpn" : "wireguard";
            progress?.Report(new($"Signature verified ({verification.Publisher}). Installing {name}. Approve the Windows prompt if asked…", null));
            var result = await AdminLauncher.RunAsync(
                $"vpn-install-msi \"{installerPath}\" \"{logPath}\" {vendor}", 300000).ConfigureAwait(false);
            if (!result.Success)
                return new(false, $"Could not install {name}: {result.Message}");

            progress?.Report(new($"{name} installer finished. Waiting for the {name} client to appear…", null));
            for (var attempt = 0; attempt < 20; attempt++)
            {
                VpnClientTools.InvalidateCache();
                if (VpnClientTools.IsAvailable(prerequisite))
                    return new(true, $"{name} installed.");
                await Task.Delay(500, ct).ConfigureAwait(false);
            }
            return new(false, $"{name} finished installing, but its executable was still not found. Restart Sift and try again.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new(false, $"{name} installation was cancelled.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            var detail = ex is TaskCanceledException ? "The download timed out." : ex.Message;
            return new(false, $"Could not install {name}: {detail}");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch (Exception) { }
        }
    }

    private static async Task<string> FindInstallerUrlAsync(VpnProtocol prerequisite, string arch, CancellationToken ct)
    {
        var page = prerequisite == VpnProtocol.OpenVpn
            ? VpnInstallerCatalog.OpenVpnDownloadsPage
            : VpnInstallerCatalog.WireGuardDownloadsPage;
        try
        {
            var html = await Client.GetStringAsync(page, ct).ConfigureAwait(false);
            var parsed = prerequisite == VpnProtocol.OpenVpn
                ? VpnInstallerCatalog.ParseOpenVpnInstallerUrl(html, arch)
                : VpnInstallerCatalog.ParseWireGuardInstallerUrl(html, arch);
            if (parsed is not null) return parsed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // Use the pinned official link when the download page cannot be read.
        }
        return prerequisite == VpnProtocol.OpenVpn
            ? VpnInstallerCatalog.OpenVpnFallbackUrl(arch)
            : VpnInstallerCatalog.WireGuardFallbackUrl(arch);
    }

    private static async Task DownloadAsync(
        string url, string destination, string name, IProgress<VpnInstallProgress>? progress, CancellationToken ct)
    {
        progress?.Report(new($"Downloading {name} from the official site…", null));
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var contentLength = response.Content.Headers.ContentLength;
        if (contentLength is { } length && length > MaxInstallerBytes)
            throw new InvalidOperationException("The installer download is too large.");
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var target = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        var buffer = new byte[81920];
        long total = 0;
        long lastMegabyte = 0;
        var lastBucket = 0;
        if (contentLength is > 0)
            progress?.Report(new($"Downloading {name}… 0% (0.0 MB of {FormatSize(contentLength.Value)})", 0));
        int read;
        while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > MaxInstallerBytes)
                throw new InvalidOperationException("The installer download is too large.");
            await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            if (contentLength is > 0)
            {
                var percent = (int)Math.Min(100, total * 100 / contentLength.Value);
                var bucket = percent / 5;
                if (bucket != lastBucket)
                {
                    lastBucket = bucket;
                    progress?.Report(new($"Downloading {name}… {percent}% ({FormatSize(total)} of {FormatSize(contentLength.Value)})", percent));
                }
            }
            else if (total - lastMegabyte >= 1024L * 1024)
            {
                lastMegabyte = total;
                progress?.Report(new($"Downloading {name}… {FormatSize(total)}", null));
            }
        }
        if (total < 1024)
            throw new InvalidOperationException("The installer download was empty or incomplete.");
        progress?.Report(new($"Downloaded {name} MSI ({FormatSize(total)}).", 100));
    }

    private static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
            return FormattableString.Invariant($"{bytes / (1024.0 * 1024.0 * 1024.0):0.0} GB");
        if (bytes >= 1024L * 1024)
            return FormattableString.Invariant($"{bytes / (1024.0 * 1024.0):0.0} MB");
        if (bytes >= 1024)
            return FormattableString.Invariant($"{bytes / 1024.0:0.0} KB");
        return bytes + " bytes";
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Sift/0.3");
        return client;
    }
}
