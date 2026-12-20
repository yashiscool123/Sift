using System.Diagnostics;
using System.Text.Json;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;

string? resultPath = null;
var argsList = new List<string>(args);
var resultIndex = argsList.FindIndex(a => string.Equals(a, "--result", StringComparison.OrdinalIgnoreCase));
if (resultIndex >= 0 && resultIndex + 1 < argsList.Count)
{
    resultPath = argsList[resultIndex + 1];
    argsList.RemoveRange(resultIndex, 2);
}

var command = argsList.Count > 0 ? argsList[0].ToLowerInvariant() : "help";
SystemActionResult result;
try
{
    result = command switch
    {
        "system-enable" when argsList.Count > 1 => await EnableSystemAsync(argsList[1]),
        "system-disable" => await DisableSystemAsync(),
        "service-uninstall" => await UninstallServiceAsync(),
        "firewall-sync" when argsList.Count > 1 => await SyncFirewallAsync(argsList[1]),
        "wireguard-install" when argsList.Count > 2 => await RunWireGuardAsync("/installtunnelservice", argsList[1], argsList[2]),
        "wireguard-uninstall" when argsList.Count > 2 => await RunWireGuardAsync("/uninstalltunnelservice", argsList[1], argsList[2]),
        "restore-dns" => await DnsManager.RestoreSystemAsync(),
        _ => new SystemActionResult(false, "Usage: system-enable <config.json> | system-disable | service-uninstall | firewall-sync <rules.json> | wireguard-install <wireguard.exe> <config> | wireguard-uninstall <wireguard.exe> <tunnel> | restore-dns"),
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

static async Task<SystemActionResult> SyncFirewallAsync(string rulesFile)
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
    return await FirewallApplier.SyncAsync(rules);
}
