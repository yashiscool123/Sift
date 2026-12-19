using System.Diagnostics;
using System.Text.Json;
using Sift.Core.Models;
using Sift.Core.Storage;

namespace Sift.Core.SystemIntegration;

public static class FirewallActions
{
    public const string Block = "Block";
    public const string Allow = "Allow";
    public const string App = "App";
    public const string Port = "Port";
}

/// <summary>One per-app or port rule applied with Windows Firewall (WFP) outbound/inbound filters.</summary>
public sealed class FirewallRule
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = FirewallActions.App;
    public string Name { get; set; } = "";
    public string ProgramPath { get; set; } = "";
    public string Direction { get; set; } = "Outbound";
    public string Protocol { get; set; } = "TCP";
    public int Port { get; set; }
    public string Action { get; set; } = FirewallActions.Block;
    public bool Enabled { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Stores desired firewall rules in the user data folder.</summary>
public sealed class FirewallRulesStore
{
    private readonly string _path;

    public FirewallRulesStore(string? path = null) => _path = path ?? AppPaths.FirewallRulesFile;

    public List<FirewallRule> Load() => JsonFileStore.Load(_path, () => new List<FirewallRule>());
    public void Save(IEnumerable<FirewallRule> rules) => JsonFileStore.Save(_path, rules.ToList());
}

/// <summary>Applies desired firewall rules with netsh advfirewall and keeps a machine-wide applied snapshot.</summary>
public static class FirewallApplier
{
    public static string RuleName(FirewallRule rule) => MachinePaths.RulePrefix + rule.Id;

    public static string BuildAddArguments(FirewallRule rule)
    {
        var name = RuleName(rule).Replace("\"", "");
        var action = string.Equals(rule.Action, FirewallActions.Allow, StringComparison.OrdinalIgnoreCase) ? "allow" : "block";
        var dir = string.Equals(rule.Direction, "Inbound", StringComparison.OrdinalIgnoreCase) ? "in" : "out";
        var head = $"advfirewall firewall add rule name=\"{name}\" dir={dir} action={action} enable=yes profile=any";
        if (string.Equals(rule.Kind, FirewallActions.Port, StringComparison.OrdinalIgnoreCase))
        {
            var protocol = string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase) ? "UDP" : "TCP";
            if (rule.Port is < 1 or > 65535) throw new ArgumentException("Port must be between 1 and 65535.");
            var portArg = dir == "in" ? $"localport={rule.Port}" : $"remoteport={rule.Port}";
            return $"{head} protocol={protocol} {portArg}";
        }
        if (string.IsNullOrWhiteSpace(rule.ProgramPath))
            throw new ArgumentException("App rule needs a program path.");
        return $"{head} program=\"{rule.ProgramPath.Replace("\"", "")}\"";
    }

    public static async Task<SystemActionResult> SyncAsync(IReadOnlyList<FirewallRule> desired, string? appliedPath = null, CancellationToken ct = default)
    {
        var appliedFile = appliedPath ?? MachinePaths.FirewallAppliedFile;
        var previous = JsonFileStore.Load(appliedFile, () => new List<FirewallRule>());
        var oldById = previous.ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);
        var newById = desired.Where(r => r.Enabled).ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);
        var failures = 0;
        var messages = new List<string>();

        foreach (var old in previous)
        {
            if (newById.TryGetValue(old.Id, out var next) && JsonSerializer.Serialize(old) == JsonSerializer.Serialize(next)) continue;
            var (code, output) = await RunNetshAsync($"advfirewall firewall delete rule name=\"{RuleName(old).Replace("\"", "")}\"", ct).ConfigureAwait(false);
            if (code != 0 && !output.Contains("No rules match", StringComparison.OrdinalIgnoreCase))
            {
                failures++;
                messages.Add($"Delete {old.Name}: {Short(output)}");
            }
        }

        var applied = new List<FirewallRule>();
        foreach (var rule in desired.Where(r => r.Enabled))
        {
            if (oldById.TryGetValue(rule.Id, out var old) && JsonSerializer.Serialize(old) == JsonSerializer.Serialize(rule))
            {
                applied.Add(rule);
                continue;
            }
            try
            {
                var (code, output) = await RunNetshAsync(BuildAddArguments(rule), ct).ConfigureAwait(false);
                if (code == 0)
                {
                    applied.Add(rule);
                }
                else
                {
                    failures++;
                    messages.Add($"Add {rule.Name}: {Short(output)}");
                }
            }
            catch (ArgumentException ex)
            {
                failures++;
                messages.Add($"{rule.Name}: {ex.Message}");
            }
        }

        JsonFileStore.Save(appliedFile, applied);
        return failures == 0
            ? new SystemActionResult(true, $"Applied {applied.Count} firewall rule(s).")
            : new SystemActionResult(false, $"Applied {applied.Count} rule(s); {failures} failed. " + string.Join(" | ", messages.Take(3)));
    }

    public static async Task<(int ExitCode, string Output)> RunNetshAsync(string arguments, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo("netsh.exe", arguments)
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
        timeout.CancelAfter(20000);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch (Exception) { }
            return (-1, "netsh timed out.");
        }
        return (process.ExitCode, ((await stdout.ConfigureAwait(false)) + "\n" + (await stderr.ConfigureAwait(false))).Trim());
    }

    private static string Short(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "error";
        return line.Length > 120 ? line[..120] : line;
    }
}
