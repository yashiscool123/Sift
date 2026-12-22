using System.Diagnostics;
using System.Text.Json;

namespace Sift.Core.Tailscale;

public sealed class TailscalePeer
{
    public string Name { get; init; } = "";
    public string Ip { get; init; } = "";
    public bool Online { get; init; }
    public bool ExitNodeOption { get; init; }
    public bool ActiveExitNode { get; init; }
    public string Os { get; init; } = "";
    public string Line => $"{Name} · {(Online ? "online" : "offline")}{(ExitNodeOption ? " · exit node" : "")}{(!string.IsNullOrEmpty(Ip) ? " · " + Ip : "")}";
}

public sealed class TailscaleStatus
{
    public bool Installed { get; init; }
    public bool CliAvailable { get; init; }
    public string BackendState { get; init; } = "NotInstalled";
    public string SelfName { get; init; } = "";
    public string SelfIp { get; init; } = "";
    public bool UsingExitNode { get; init; }
    public string Error { get; init; } = "";
    public List<TailscalePeer> Peers { get; init; } = [];
    public bool IsConnected => BackendState == "Running";
    public string Summary
    {
        get
        {
            if (!Installed) return "Tailscale is not installed on this PC.";
            if (!CliAvailable) return "Tailscale is installed, but tailscale.exe was not found.";
            return BackendState switch
            {
                "Running" => $"Connected as {SelfName} ({SelfIp})" + (UsingExitNode ? " · using an exit node" : ""),
                "Stopped" => "Tailscale is stopped.",
                "NeedsLogin" => "Tailscale needs sign-in in the Tailscale app.",
                "Starting" => "Tailscale is starting.",
                "NoState" => "Tailscale has no saved state.",
                _ => "Tailscale state: " + BackendState,
            };
        }
    }
}

/// <summary>Real Tailscale CLI integration. Read-only status parsing is testable without Tailscale installed.</summary>
public sealed class TailscaleClient
{
    private readonly string? _exePath;

    public TailscaleClient(string? exePath = null) =>
        _exePath = exePath is null ? FindExe() : (File.Exists(exePath) ? exePath : null);

    public string? ExePath => _exePath;
    public bool Installed => _exePath is not null;

    public static string? FindExe()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Tailscale", "tailscale.exe"),
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate)) return candidate;
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "tailscale.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException)
            {
                // Ignore invalid PATH entries.
            }
        }
        return null;
    }

    public async Task<TailscaleStatus> GetStatusAsync()
    {
        if (_exePath is null) return new TailscaleStatus();
        var result = await RunAsync("status --json").ConfigureAwait(false);
        if (!result.Success)
            return new TailscaleStatus { Installed = true, CliAvailable = true, BackendState = "Error", Error = result.Output };
        return ParseStatusJson(result.Output, installed: true, cliAvailable: true);
    }

    public Task<(bool Success, string Output)> UpAsync() => RunAsync("up");
    public Task<(bool Success, string Output)> DownAsync() => RunAsync("down");
    public Task<(bool Success, string Output)> LogoutAsync() => RunAsync("logout");
    public Task<(bool Success, string Output)> SetExitNodeAsync(string? ip) =>
        RunAsync(string.IsNullOrWhiteSpace(ip) ? "set --exit-node=" : $"set --exit-node={ip}");
    public Task<(bool Success, string Output)> SetAdvertiseExitNodeAsync(bool advertise) =>
        RunAsync("set --advertise-exit-node=" + (advertise ? "true" : "false"));
    public Task<(bool Success, string Output)> PingAsync(string target) =>
        RunAsync($"ping -c 3 {Quote(target)}");
    public Task<(bool Success, string Output)> SendFileAsync(string target, string filePath) =>
        RunAsync($"file cp {Quote(filePath)} {Quote(target.EndsWith(':') ? target : target + ":")}");

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    public async Task<(bool Success, string Output)> RunAsync(string arguments)
    {
        if (_exePath is null) return (false, "Tailscale is not installed.");
        var psi = new ProcessStartInfo(_exePath)
        {
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var process = new Process { StartInfo = psi };
        try { process.Start(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return (false, ex.Message);
        }
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(cts.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch (Exception) { }
            return (false, "Tailscale command timed out.");
        }
        var output = ((await stdout).Trim() + " " + (await stderr).Trim()).Trim();
        return (process.ExitCode == 0, output);
    }

    public static TailscaleStatus ParseStatusJson(string json, bool installed = true, bool cliAvailable = true)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var state = root.TryGetProperty("BackendState", out var stateEl) ? stateEl.GetString() ?? "" : "";
            var peers = new List<TailscalePeer>();
            var selfName = "";
            var selfIp = "";
            if (root.TryGetProperty("Self", out var self) && self.ValueKind == JsonValueKind.Object)
            {
                selfName = self.TryGetProperty("HostName", out var hn) ? hn.GetString() ?? "" : "";
                if (self.TryGetProperty("DNSName", out var dn) && string.IsNullOrEmpty(selfName)) selfName = (dn.GetString() ?? "").TrimEnd('.');
                if (self.TryGetProperty("TailscaleIPs", out var selfIps) && selfIps.ValueKind == JsonValueKind.Array)
                    selfIp = selfIps.EnumerateArray().Select(x => x.GetString() ?? "").FirstOrDefault(x => x.Length > 0) ?? "";
            }
            var usingExit = false;
            if (root.TryGetProperty("Peer", out var peerMap) && peerMap.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in peerMap.EnumerateObject())
                {
                    var p = prop.Value;
                    if (p.ValueKind != JsonValueKind.Object) continue;
                    var name = p.TryGetProperty("HostName", out var ph) ? ph.GetString() ?? "" : prop.Name;
                    var dns = p.TryGetProperty("DNSName", out var pd) ? (pd.GetString() ?? "").TrimEnd('.') : "";
                    var ip = p.TryGetProperty("TailscaleIPs", out var ips) && ips.ValueKind == JsonValueKind.Array
                        ? ips.EnumerateArray().Select(x => x.GetString() ?? "").FirstOrDefault(x => x.Length > 0) ?? ""
                        : "";
                    var online = p.TryGetProperty("Online", out var on) && on.ValueKind == JsonValueKind.True;
                    var exitOption = p.TryGetProperty("ExitNodeOption", out var eo) && eo.ValueKind == JsonValueKind.True;
                    var active = p.TryGetProperty("ExitNode", out var en) && en.ValueKind == JsonValueKind.True;
                    if (active) usingExit = true;
                    peers.Add(new TailscalePeer
                    {
                        Name = string.IsNullOrEmpty(dns) ? name : dns,
                        Ip = ip,
                        Online = online,
                        ExitNodeOption = exitOption,
                        ActiveExitNode = active,
                        Os = p.TryGetProperty("OS", out var os) ? os.GetString() ?? "" : "",
                    });
                }
            }
            return new TailscaleStatus
            {
                Installed = installed,
                CliAvailable = cliAvailable,
                BackendState = state,
                SelfName = selfName,
                SelfIp = selfIp,
                UsingExitNode = usingExit,
                Peers = peers.OrderByDescending(p => p.ActiveExitNode).ThenByDescending(p => p.Online).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            };
        }
        catch (JsonException ex)
        {
            return new TailscaleStatus { Installed = installed, CliAvailable = cliAvailable, BackendState = "Error", Error = "Cannot parse Tailscale status: " + ex.Message };
        }
    }
}
