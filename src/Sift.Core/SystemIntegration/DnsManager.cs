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

    /// <summary>Reads the current IPv4 and IPv6 DNS servers of all active adapters, including VPN adapters.</summary>
    public static async Task<IReadOnlyList<DnsAdapter>> CaptureAsync(CancellationToken ct = default)
    {
        const string script = """
            $ErrorActionPreference='Stop'
            $ProgressPreference='SilentlyContinue'
            $WarningPreference='SilentlyContinue'
            $up = @(Get-NetAdapter | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback' })
            $v6ByIndex = @{}
            foreach ($entry in @(Get-DnsClientServerAddress -AddressFamily IPv6 | Where-Object { $up.InterfaceIndex -contains $_.InterfaceIndex })) {
              $v6ByIndex[$entry.InterfaceIndex] = @($entry.ServerAddresses)
            }
            $items = @(Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object { $up.InterfaceIndex -contains $_.InterfaceIndex } | ForEach-Object {
              $v6 = if ($v6ByIndex.ContainsKey($_.InterfaceIndex)) { $v6ByIndex[$_.InterfaceIndex] } else { @() }
              [pscustomobject]@{ InterfaceAlias = $_.InterfaceAlias; InterfaceIndex = $_.InterfaceIndex; ServerAddresses = @($_.ServerAddresses); Ipv6ServerAddresses = @($v6) }
            })
            ConvertTo-Json -InputObject $items -Compress -Depth 5
            """;
        var result = await RunPowerShellAsync(script, 30000, ct).ConfigureAwait(false);
        if (result.ExitCode != 0) throw new InvalidOperationException("DNS backup failed: " + Short(result.Output));
        try
        {
            return ParseCaptureOutput(result.Output);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("DNS backup reply could not be read: " + ex.Message);
        }
    }

    internal static List<DnsAdapter> ParseCaptureOutput(string output)
    {
        return JsonSerializer.Deserialize<List<DnsAdapter>>(ExtractJson(output)) ?? [];
    }

    /// <summary>Reads the JSON line only; PowerShell can append CLIXML or warning lines around it.</summary>
    private static string ExtractJson(string output)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (!trimmed.StartsWith('[') && !trimmed.StartsWith('{')) continue;
            var text = string.Join('\n', lines, i, lines.Length - i).Trim();
            var end = text.LastIndexOfAny([']', '}']);
            return end >= 0 ? text[..(end + 1)] : text;
        }
        return output.Trim();
    }

    /// <summary>Saves a backup of current DNS if none exists, then points all active adapters (including VPN) at loopback.</summary>
    public static async Task<DnsBackup> EnsureBackupAndApplyAsync(
        string? backupPath = null,
        string loopback = MachinePaths.LoopbackDns,
        bool applyIpv6 = false,
        CancellationToken ct = default)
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
            var v6Cmd = applyIpv6
                ? $"Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @('::1'); "
                : "";
            var script = $"$ErrorActionPreference='SilentlyContinue'; Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @('{loopback}'); {v6Cmd}Clear-DnsClientCache";
            await RunPowerShellAsync(script, 20000, ct).ConfigureAwait(false);
        }
        return backup;
    }

    /// <summary>Re-applies loopback DNS if any active adapter lost it (for example after VPN DHCP/PPP DNS push).</summary>
    public static async Task<bool> EnsureLoopbackEnforcedAsync(
        string? backupPath = null,
        string loopback = MachinePaths.LoopbackDns,
        bool applyIpv6 = false,
        CancellationToken ct = default)
    {
        var current = await CaptureAsync(ct).ConfigureAwait(false);
        var drifted = current.Any(a =>
            a.ServerAddresses.Count == 0 ||
            !string.Equals(a.ServerAddresses[0], loopback, StringComparison.OrdinalIgnoreCase) ||
            a.ServerAddresses.Count > 1 ||
            (applyIpv6 && a.Ipv6ServerAddresses is { Count: > 0 } v6 && v6.Any(s => !string.Equals(s, "::1", StringComparison.OrdinalIgnoreCase))));
        if (!drifted) return false;
        await EnsureBackupAndApplyAsync(backupPath, loopback, applyIpv6, ct).ConfigureAwait(false);
        return true;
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
            var sb = new StringBuilder("$ErrorActionPreference='SilentlyContinue'; ");
            if (adapter.ServerAddresses.Count > 0)
            {
                var servers = string.Join(",", adapter.ServerAddresses.Select(s => "'" + s.Replace("'", "''") + "'"));
                sb.Append($"Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @({servers}); ");
            }
            else
            {
                sb.Append($"Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ResetServerAddresses; ");
            }
            if (adapter.Ipv6ServerAddresses is { Count: > 0 } v6 && v6.Any(s => !string.Equals(s, "::1", StringComparison.OrdinalIgnoreCase)))
            {
                var v6Servers = string.Join(",", v6.Select(s => "'" + s.Replace("'", "''") + "'"));
                sb.Append($"Set-DnsClientServerAddress -InterfaceAlias '{safeAlias}' -ServerAddresses @({v6Servers}); ");
            }
            else if (adapter.ServerAddresses.Count > 0)
            {
                // Reset IPv6 DNS back to automatic/DHCP if IPv4 was static and IPv6 had no saved entries.
                sb.Append($"netsh interface ipv6 set dnsservers name=\"{adapter.InterfaceAlias.Replace("\"", "")}\" source=dhcp | Out-Null; ");
            }
            sb.Append("Clear-DnsClientCache");
            await RunPowerShellAsync(sb.ToString(), 20000, ct).ConfigureAwait(false);
        }
        DeleteBackup(backupPath);
    }

    public static async Task<SystemActionResult> ApplyLoopbackAsync(string? backupPath = null, bool applyIpv6 = false, CancellationToken ct = default)
    {
        try
        {
            var backup = await EnsureBackupAndApplyAsync(backupPath, MachinePaths.LoopbackDns, applyIpv6, ct).ConfigureAwait(false);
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
        var outText = await stdout.ConfigureAwait(false);
        var errText = await stderr.ConfigureAwait(false);
        // On success, keep stderr out: PowerShell can write CLIXML there, which breaks JSON parsing.
        var output = process.ExitCode == 0 ? outText.Trim() : (outText + "\n" + errText).Trim();
        return (process.ExitCode, output);
    }

    private static string Short(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "unknown error";
        return line.Length > 160 ? line[..160] : line;
    }
}
