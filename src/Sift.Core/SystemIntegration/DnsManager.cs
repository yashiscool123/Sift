using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Sift.Core.Storage;

namespace Sift.Core.SystemIntegration;

/// <summary>Backs up, applies and restores per-adapter IPv4 DNS with PowerShell network cmdlets.</summary>
public static class DnsManager
{
    public static DnsBackup? TryLoadBackup(string? path = null)
    {
        var file = path ?? MachinePaths.DnsBackupFile;
        try
        {
            if (!File.Exists(file)) return null;
            return JsonSerializer.Deserialize<DnsBackup>(File.ReadAllText(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static void SaveBackup(DnsBackup backup, string? path = null)
    {
        var file = path ?? MachinePaths.DnsBackupFile;
        var dir = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(backup, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, file, overwrite: true);
    }

    public static void DeleteBackup(string? path = null)
    {
        var file = path ?? MachinePaths.DnsBackupFile;
        try { if (File.Exists(file)) File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Reads the current IPv4 DNS servers of physical adapters that are up.</summary>
    public static async Task<IReadOnlyList<DnsAdapter>> CaptureAsync(CancellationToken ct = default)
    {
        const string script = """
            $ErrorActionPreference='Stop'
            $up = @(Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' })
            $items = @(Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $up.InterfaceIndex -contains $_.InterfaceIndex } | ForEach-Object {
              [pscustomobject]@{ InterfaceAlias = $_.InterfaceAlias; InterfaceIndex = $_.InterfaceIndex; ServerAddresses = @($_.ServerAddresses) }
            })
            ConvertTo-Json -InputObject $items -Compress
            """;
        var result = await RunPowerShellAsync(script, 30000, ct).ConfigureAwait(false);
        if (result.ExitCode != 0) throw new InvalidOperationException("DNS backup failed: " + Short(result.Output));
        try
        {
            var adapters = JsonSerializer.Deserialize<List<DnsAdapter>>(result.Output) ?? [];
            return adapters;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("DNS backup reply could not be read: " + ex.Message);
        }
    }

    /// <summary>Saves a backup of current DNS if none exists, then points active physical adapters at loopback.</summary>
    public static async Task<DnsBackup> EnsureBackupAndApplyAsync(string? backupPath = null, string loopback = MachinePaths.LoopbackDns, CancellationToken ct = default)
    {
        var backup = TryLoadBackup(backupPath);
        var current = await CaptureAsync(ct).ConfigureAwait(false);
        if (backup is null)
        {
            backup = new DnsBackup { Adapters = current.ToList(), CapturedUtc = DateTimeOffset.UtcNow };
        }
        else
        {
            foreach (var adapter in current)
            {
                if (!backup.Adapters.Any(a => string.Equals(a.InterfaceAlias, adapter.InterfaceAlias, StringComparison.OrdinalIgnoreCase)))
                    backup.Adapters.Add(adapter);
            }
            backup.CapturedUtc = DateTimeOffset.UtcNow;
        }
        SaveBackup(backup, backupPath);

        var aliases = backup.Adapters.Select(a => a.InterfaceAlias).Concat(current.Select(a => a.InterfaceAlias))
            .Where(a => !string.IsNullOrWhiteSpace(a)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var alias in aliases)
        {
            var safeAlias = alias.Replace("'", "''");
            var script = $"$ErrorActionPreference='SilentlyContinue'; Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @('{loopback}'); Clear-DnsClientCache";
            await RunPowerShellAsync(script, 20000, ct).ConfigureAwait(false);
        }
        return backup;
    }

    /// <summary>Restores the DNS servers saved in the backup. Empty original values reset to DHCP.</summary>
    public static async Task RestoreAsync(DnsBackup? backup = null, string? backupPath = null, CancellationToken ct = default)
    {
        backup ??= TryLoadBackup(backupPath);
        if (backup is null) return;
        foreach (var adapter in backup.Adapters)
        {
            if (string.IsNullOrWhiteSpace(adapter.InterfaceAlias)) continue;
            var safeAlias = adapter.InterfaceAlias.Replace("'", "''");
            string script;
            if (adapter.ServerAddresses.Count > 0)
            {
                var servers = string.Join(",", adapter.ServerAddresses.Select(s => "'" + s.Replace("'", "''") + "'"));
                script = $"$ErrorActionPreference='SilentlyContinue'; Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @({servers})";
            }
            else
            {
                script = $"$ErrorActionPreference='SilentlyContinue'; Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ResetServerAddresses";
            }
            await RunPowerShellAsync(script + "; Clear-DnsClientCache", 20000, ct).ConfigureAwait(false);
        }
        DeleteBackup(backupPath);
    }

    public static async Task<SystemActionResult> ApplyLoopbackAsync(string? backupPath = null, CancellationToken ct = default)
    {
        try
        {
            var backup = await EnsureBackupAndApplyAsync(backupPath, MachinePaths.LoopbackDns, ct).ConfigureAwait(false);
            return new SystemActionResult(true, $"System DNS points to {MachinePaths.LoopbackDns} on {backup.Adapters.Count} adapter(s).");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return new SystemActionResult(false, ex.Message);
        }
    }

    public static async Task<SystemActionResult> RestoreSystemAsync(string? backupPath = null, CancellationToken ct = default)
    {
        try
        {
            await RestoreAsync(null, backupPath, ct).ConfigureAwait(false);
            return new SystemActionResult(true, "System DNS restored to the saved values.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return new SystemActionResult(false, ex.Message);
        }
    }

    public static async Task<(int ExitCode, string Output)> RunPowerShellAsync(string script, int timeoutMs, CancellationToken ct = default)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var process = new Process { StartInfo = psi };
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timeoutMs);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch (Exception) { }
            return (-1, "PowerShell command timed out.");
        }
        return (process.ExitCode, ((await stdout.ConfigureAwait(false)) + "\n" + (await stderr.ConfigureAwait(false))).Trim());
    }

    private static string Short(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "unknown error";
        return line.Length > 160 ? line[..160] : line;
    }
}
