using System.IO;
using System.Text;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Runs the installed WireGuard for Windows tunnel service with a local profile through the admin helper.</summary>
internal sealed class VpnWireGuardConnector
{
    internal const string TunnelName = "SiftWireGuard";
    private string? _executable;
    private string? _tempDir;

    public async Task<string?> ConnectAsync(VpnServer server, string executable, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(server.WireGuardConfig))
            return "This profile has no WireGuard configuration.";

        await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        var dir = Path.Combine(Path.GetTempPath(), "Sift", "wireguard-" + Guid.NewGuid().ToString("N"));
        var configPath = Path.Combine(dir, TunnelName + ".conf");
        try
        {
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(configPath, server.WireGuardConfig, new UTF8Encoding(false), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDeleteDirectory(dir);
            return "Could not write the WireGuard profile: " + ex.Message;
        }

        var result = await AdminLauncher.RunAsync(
            $"wireguard-install {Quote(executable)} {Quote(configPath)}", 60000).ConfigureAwait(false);
        if (ct.IsCancellationRequested)
        {
            TryDeleteDirectory(dir);
            return "WireGuard connection was cancelled.";
        }
        if (!result.Success)
        {
            TryDeleteDirectory(dir);
            return result.Message;
        }

        _executable = executable;
        _tempDir = dir;
        return null;
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        var executable = _executable;
        var dir = _tempDir;
        _executable = null;
        _tempDir = null;
        if (executable is not null)
        {
            try
            {
                await AdminLauncher.RunAsync(
                    $"wireguard-uninstall {Quote(executable)} {Quote(TunnelName)}", 30000).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The tunnel service may already be removed.
            }
        }
        if (dir is not null) TryDeleteDirectory(dir);
    }

    public void StopOnExit()
    {
        var executable = _executable;
        var dir = _tempDir;
        _executable = null;
        _tempDir = null;
        if (executable is not null)
        {
            try
            {
                AdminLauncher.RunAsync(
                    $"wireguard-uninstall {Quote(executable)} {Quote(TunnelName)}", 15000).GetAwaiter().GetResult();
            }
            catch (Exception) { /* best effort */ }
        }
        if (dir is not null) TryDeleteDirectory(dir);
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static void TryDeleteDirectory(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch (Exception) { /* best effort */ }
    }
}
