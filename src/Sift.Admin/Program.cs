using System.Diagnostics;
using System.Text.Json;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Core.Vpn;

string? resultPath = null;
var argsList = new List<string>(args);
var resultIndex = argsList.FindIndex(a => string.Equals(a, "--result", StringComparison.OrdinalIgnoreCase));
if (resultIndex >= 0 && resultIndex + 1 < argsList.Count)
{
    resultPath = argsList[resultIndex + 1];
    argsList.RemoveRange(resultIndex, 2);
}

var command = argsList.Count > 0 ? argsList[0].ToLowerInvariant() : "help";
if (command == "local-tunnel" && argsList.Count > 3)
{
    var applyIpv6 = !argsList.Any(a => string.Equals(a, "--no-v6", StringComparison.OrdinalIgnoreCase));
    Environment.ExitCode = await RunLocalTunnelAsync(argsList[1], argsList[2], argsList[3], applyIpv6);
    return;
}
SystemActionResult result;
try
{
    result = command switch
    {
        "system-enable" when argsList.Count > 1 => await EnableSystemAsync(argsList[1]),
        "system-disable" => await DisableSystemAsync(),
        "service-uninstall" => await UninstallServiceAsync(),
        "vpn-catalog-task-uninstall" => await UninstallVpnCatalogTaskAsync(),
        "firewall-sync" when argsList.Count > 1 => await SyncFirewallAsync(argsList[1], argsList.Count > 2 && argsList[2] == "off"),
        "wireguard-install" when argsList.Count > 2 => await RunWireGuardAsync("/installtunnelservice", argsList[1], argsList[2]),
        "wireguard-uninstall" when argsList.Count > 2 => await RunWireGuardAsync("/uninstalltunnelservice", argsList[1], argsList[2]),
        "vpn-install-msi" when argsList.Count > 2 => await InstallMsiAsync(argsList[1], argsList[2], argsList.Count > 3 ? argsList[3] : null),
        "restore-dns" => await DnsManager.RestoreSystemAsync(),
        _ => new SystemActionResult(false, "Usage: system-enable <config.json> | system-disable | service-uninstall | vpn-catalog-task-uninstall | firewall-sync <rules.json> | wireguard-install <wireguard.exe> <config> | wireguard-uninstall <wireguard.exe> <tunnel> | vpn-install-msi <msi> <log> [openvpn|wireguard] | restore-dns"),
    };
}
catch (Exception ex)
{
    result = new SystemActionResult(false, "Admin action failed: " + ex.Message);
}

Console.WriteLine(result.Message);
if (!string.IsNullOrWhiteSpace(resultPath))
{
    try { File.WriteAllText(resultPath, JsonSerializer.Serialize(result)); } catch (Exception) { }
}
Environment.ExitCode = result.Success ? 0 : 1;

static string FindServiceExe()
{
    var local = Path.Combine(AppContext.BaseDirectory, "Sift.Service.exe");
    if (File.Exists(local)) return local;
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    for (var i = 0; i < 7 && dir?.Parent is not null; i++, dir = dir.Parent)
    {
        foreach (var config in new[] { "Debug", "Release" })
        {
            var candidate = Path.Combine(dir.Parent.FullName, "src", "Sift.Service", "bin", config, "net10.0", "Sift.Service.exe");
            if (File.Exists(candidate)) return candidate;
        }
    }
    return local;
}

static async Task<(int ExitCode, string Output)> RunToolAsync(string file, IEnumerable<string> arguments, int timeoutMs = 30000)
{
    var psi = new ProcessStartInfo(file)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        CreateNoWindow = true,
    };
    foreach (var argument in arguments) psi.ArgumentList.Add(argument);
    using var process = new Process { StartInfo = psi };
    try { process.Start(); } catch (Exception ex) { return (-1, ex.Message); }
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    using var cts = new CancellationTokenSource(timeoutMs);
    try { await process.WaitForExitAsync(cts.Token); }
    catch (OperationCanceledException) { try { process.Kill(true); } catch (Exception) { } return (-1, "timed out"); }
    return (process.ExitCode, ((await stdout) + "\n" + (await stderr)).Trim());
}

static async Task<SystemActionResult> EnableSystemAsync(string configFile)
{
    ServiceConfig? config;
    try
    {
        config = JsonSerializer.Deserialize<ServiceConfig>(File.ReadAllText(configFile));
    }
    catch (Exception ex)
    {
        return new SystemActionResult(false, "Cannot read service config: " + ex.Message);
    }
    if (config is null) return new SystemActionResult(false, "Service config is empty.");
    if (!File.Exists(config.EngineExePath)) return new SystemActionResult(false, "DNS engine file not found: " + config.EngineExePath);
    config.ProtectionEnabled = true;
    config.UpdatedUtc = DateTimeOffset.UtcNow;
    Directory.CreateDirectory(MachinePaths.MachineDirectory);
    JsonFileStore.Save(MachinePaths.ServiceConfigFile, config);

    var serviceExe = FindServiceExe();
    if (!File.Exists(serviceExe)) return new SystemActionResult(false, "Sift.Service.exe was not found next to Sift.Admin.exe.");
    var query = await RunToolAsync("sc.exe", ["query", MachinePaths.ServiceName]);
    if (query.ExitCode != 0)
    {
        var create = await RunToolAsync("sc.exe", ["create", MachinePaths.ServiceName, "binPath=", $"\"{serviceExe}\" --service", "start=", "auto", "DisplayName=", MachinePaths.ServiceDisplayName]);
        if (create.ExitCode != 0) return new SystemActionResult(false, "Service install failed: " + create.Output);
        await RunToolAsync("sc.exe", ["description", MachinePaths.ServiceName, "Sift local DNS protection, system DNS and boot recovery."]);
        await RunToolAsync("sc.exe", ["failure", MachinePaths.ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/10000/restart/30000"]);
    }
    await RunToolAsync("sc.exe", ["stop", MachinePaths.ServiceName], 20000);
    await WaitForServiceStateAsync("STOPPED", 15);
    var start = await RunToolAsync("sc.exe", ["start", MachinePaths.ServiceName], 20000);
    if (start.ExitCode != 0) return new SystemActionResult(false, "Service start failed: " + start.Output);
    for (var i = 0; i < 60; i++)
    {
        var status = JsonFileStore.Load(MachinePaths.ServiceStatusFile, () => new ServiceStatus { State = "Missing" });
        if (status.State is "Running" or "Error") return new SystemActionResult(status.State == "Running", status.Message);
        await Task.Delay(250);
    }
    return new SystemActionResult(false, "Service did not report ready within 15 seconds. Check " + MachinePaths.ServiceLogFile);
}

static async Task WaitForServiceStateAsync(string target, int seconds)
{
    for (var i = 0; i < seconds * 4; i++)
    {
        var query = await RunToolAsync("sc.exe", ["query", MachinePaths.ServiceName]);
        if (query.Output.Contains(target, StringComparison.OrdinalIgnoreCase)) return;
        await Task.Delay(250);
    }
}

static async Task<SystemActionResult> DisableSystemAsync()
{
    await RunToolAsync("sc.exe", ["stop", MachinePaths.ServiceName], 20000);
    await WaitForServiceStateAsync("STOPPED", 15);
    var restore = await DnsManager.RestoreSystemAsync();
    var config = JsonFileStore.Load(MachinePaths.ServiceConfigFile, () => new ServiceConfig { ProtectionEnabled = false });
    config.ProtectionEnabled = false;
    try { JsonFileStore.Save(MachinePaths.ServiceConfigFile, config); } catch (Exception) { }
    return new SystemActionResult(restore.Success, restore.Message);
}

static async Task<SystemActionResult> UninstallServiceAsync()
{
    await RunToolAsync("sc.exe", ["stop", MachinePaths.ServiceName], 20000);
    await WaitForServiceStateAsync("STOPPED", 15);
    var delete = await RunToolAsync("sc.exe", ["delete", MachinePaths.ServiceName]);
    var restore = await DnsManager.RestoreSystemAsync();
    if (delete.ExitCode != 0 && !delete.Output.Contains("1060", StringComparison.OrdinalIgnoreCase))
        return new SystemActionResult(false, "Service delete failed: " + delete.Output + " " + restore.Message);
    return new SystemActionResult(restore.Success, "Sift Protection Service removed. " + restore.Message);
}

static async Task<SystemActionResult> UninstallVpnCatalogTaskAsync()
{
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        VpnCatalogRefreshSchedule.TaskNameFor(Environment.UserName),
    };
    var query = await RunToolAsync("schtasks.exe", ["/Query", "/FO", "CSV", "/NH"]);
    foreach (var name in VpnCatalogRefreshSchedule.ParseTaskNamesFromCsv(query.Output))
        names.Add(name);
    foreach (var name in names)
        await RunToolAsync("schtasks.exe", VpnCatalogRefreshSchedule.BuildDeleteArguments(name));
    // Verify instead of parsing schtasks error text, which is localized.
    var verify = await RunToolAsync("schtasks.exe", ["/Query", "/FO", "CSV", "/NH"]);
    var remaining = VpnCatalogRefreshSchedule.ParseTaskNamesFromCsv(verify.Output);
    var failures = remaining.Where(names.Contains).ToList();
    if (failures.Count > 0)
        return new SystemActionResult(false, "Could not remove VPN catalog task: " + string.Join(", ", failures));
    return new SystemActionResult(true, "Sift VPN catalog scheduled task removed.");
}

static async Task<SystemActionResult> RunWireGuardAsync(string mode, string executable, string target)
{
    if (!File.Exists(executable))
        return new SystemActionResult(false, "WireGuard failed: wireguard.exe was not found.");
    var run = await RunToolAsync(executable, [mode, target], 60000);
    var lines = run.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Trim())
        .Where(line => line.Length > 0)
        .ToList();
    var detail = lines.Count > 0 ? lines[^1] : "";
    var hasError = run.Output.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                   run.Output.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
                   run.Output.Contains("could not", StringComparison.OrdinalIgnoreCase);
    if (run.ExitCode != 0 || hasError)
    {
        var message = detail.Length > 0 ? detail : $"exit code {run.ExitCode}";
        return new SystemActionResult(false, "WireGuard failed: " + message);
    }
    return new SystemActionResult(true, "WireGuard tunnel service updated.");
}

static async Task<SystemActionResult> InstallMsiAsync(string msiPath, string logPath, string? protocolArg)
{
    if (!File.Exists(msiPath))
        return new SystemActionResult(false, "Installer file was not found: " + msiPath);
    if (!msiPath.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
        return new SystemActionResult(false, "Only .msi installers are supported.");
    VpnProtocol? protocol = string.IsNullOrWhiteSpace(protocolArg)
        ? null
        : protocolArg.Trim().ToLowerInvariant() switch
        {
            "openvpn" => VpnProtocol.OpenVpn,
            "wireguard" => VpnProtocol.WireGuard,
            _ => null,
        };
    if (!string.IsNullOrWhiteSpace(protocolArg) && protocol is null)
        return new SystemActionResult(false, "Installer verification failed: Unknown installer type: " + protocolArg);
    var verification = InstallerSignatureVerifier.VerifyVpnMsi(msiPath, protocol);
    if (!verification.Success)
        return new SystemActionResult(false, "Installer verification failed: " + verification.Message);
    var run = await RunToolAsync("msiexec.exe", ["/i", msiPath, "/qn", "/norestart", "/L*v", logPath], 240000);
    if (run.ExitCode is 0 or 3010 or 1641)
        return new SystemActionResult(true, "VPN client installed.");
    var detail = "";
    try
    {
        if (File.Exists(logPath))
        {
            detail = File.ReadLines(logPath)
                .Select(line => line.Trim())
                .LastOrDefault(line => line.Length > 0 &&
                    (line.Contains("Error", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("return value 3", StringComparison.OrdinalIgnoreCase))) ?? "";
        }
    }
    catch (Exception) { }
    if (detail.Length > 200) detail = detail[..200];
    var status = run.ExitCode < 0 && run.Output.Length > 0 ? run.Output : $"exit code {run.ExitCode}";
    return new SystemActionResult(false, detail.Length > 0 ? $"Installer failed ({status}): {detail}" : "Installer failed (" + status + ").");
}

static async Task<int> RunLocalTunnelAsync(string pidText, string controlFile, string readyFile, bool applyIpv6)
{
    if (!int.TryParse(pidText, out var pid) || pid <= 0)
    {
        WriteTunnelResult(readyFile, new SystemActionResult(false, "Invalid app process id for the local tunnel."));
        return 2;
    }
    var applied = false;
    try
    {
        await DnsManager.EnsureBackupAndApplyAsync(applyIpv6: applyIpv6).ConfigureAwait(false);
        applied = true;
        WriteTunnelResult(readyFile, new SystemActionResult(true, "System DNS points to 127.0.0.1 through Sift."));
        var driftTicks = 0;
        while (true)
        {
            await Task.Delay(400).ConfigureAwait(false);
            var alive = true;
            try
            {
                using var appProcess = Process.GetProcessById(pid);
                alive = !appProcess.HasExited;
            }
            catch (ArgumentException) { alive = false; }
            catch (InvalidOperationException) { alive = false; }
            if (!alive) break;

            var control = "stop";
            try
            {
                if (File.Exists(controlFile)) control = File.ReadAllText(controlFile).Trim().ToLowerInvariant();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            if (control == "stop") break;
            if (control == "pause" && applied)
            {
                await DnsManager.RestoreSystemAsync().ConfigureAwait(false);
                applied = false;
                driftTicks = 0;
            }
            else if (control == "run" && !applied)
            {
                await DnsManager.EnsureBackupAndApplyAsync(applyIpv6: applyIpv6).ConfigureAwait(false);
                applied = true;
                driftTicks = 0;
                WriteTunnelResult(readyFile, new SystemActionResult(true, "System DNS points to 127.0.0.1 through Sift."));
            }
            else if (control == "apply")
            {
                await DnsManager.EnsureBackupAndApplyAsync(applyIpv6: applyIpv6).ConfigureAwait(false);
                applied = true;
                driftTicks = 0;
                WriteTunnelResult(readyFile, new SystemActionResult(true, "System DNS points to 127.0.0.1 on all active adapters, including VPN adapters."));
                try { File.WriteAllText(controlFile, "run"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            else if (control == "run" && applied && ++driftTicks >= 12)
            {
                driftTicks = 0;
                try { await DnsManager.EnsureLoopbackEnforcedAsync(applyIpv6: applyIpv6).ConfigureAwait(false); } catch (Exception) { }
            }
        }
    }
    catch (Exception ex)
    {
        WriteTunnelResult(readyFile, new SystemActionResult(false, "Local tunnel failed: " + ex.Message));
        return 1;
    }
    finally
    {
        if (applied)
        {
            try { await DnsManager.RestoreSystemAsync().ConfigureAwait(false); } catch (Exception) { }
        }
    }
    return 0;
}

static void WriteTunnelResult(string path, SystemActionResult result)
{
    try
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(result));
        File.Move(temp, path, overwrite: true);
    }
    catch (Exception) { }
}

static async Task<SystemActionResult> SyncFirewallAsync(string rulesFile, bool disabled = false)
{
    List<FirewallRule> rules;
    try
    {
        rules = JsonFileStore.Load(rulesFile, () => new List<FirewallRule>());
    }
    catch (Exception ex)
    {
        return new SystemActionResult(false, "Cannot read firewall rules: " + ex.Message);
    }
    if (disabled) return await FirewallApplier.SyncAsync([]);
    return await FirewallApplier.SyncAsync(rules);
}
