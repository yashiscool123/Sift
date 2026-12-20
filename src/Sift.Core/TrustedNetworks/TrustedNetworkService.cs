using System.Diagnostics;

namespace Sift.Core.TrustedNetworks;

/// <summary>Reads the connected Wi-Fi name on Windows and checks saved trusted networks.</summary>
public static class TrustedNetworkService
{
    public static async Task<string?> CurrentWifiSsidAsync(CancellationToken ct = default)
    {
        try
        {
            var psi = new ProcessStartInfo("netsh.exe", "wlan show interfaces")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var process = Process.Start(psi);
            if (process is null) return null;
            var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(true); } catch (Exception) { }
                return null;
            }
            var output = await stdoutTask.ConfigureAwait(false);
            return ParseSsid(output);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    /// <summary>Reads the SSID line from "netsh wlan show interfaces" output. Returns null when not on Wi-Fi.</summary>
    public static string? ParseSsid(string output)
    {
        foreach (var raw in (output ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var key = line[..colon].Trim();
            if (!key.Equals("SSID", StringComparison.OrdinalIgnoreCase)) continue;
            var value = line[(colon + 1)..].Trim();
            return value.Length > 0 ? value : null;
        }
        return null;
    }

    public static bool IsTrusted(IEnumerable<string>? trusted, string? ssid) =>
        !string.IsNullOrWhiteSpace(ssid) &&
        trusted is not null &&
        trusted.Any(t => string.Equals(t?.Trim(), ssid.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool Add(List<string> trusted, string? ssid)
    {
        var clean = (ssid ?? "").Trim();
        if (clean.Length == 0 || trusted.Any(t => string.Equals(t, clean, StringComparison.OrdinalIgnoreCase)))
            return false;
        trusted.Add(clean);
        return true;
    }

    public static bool Remove(List<string> trusted, string? ssid)
    {
        var clean = (ssid ?? "").Trim();
        if (clean.Length == 0) return false;
        return trusted.RemoveAll(t => string.Equals(t, clean, StringComparison.OrdinalIgnoreCase)) > 0;
    }
}
