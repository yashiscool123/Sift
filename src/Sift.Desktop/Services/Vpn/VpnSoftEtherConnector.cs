using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Uses the installed SoftEther VPN Client command-line tool (vpncmd) to reach VPN Gate SSL-VPN servers.</summary>
internal sealed class VpnSoftEtherConnector
{
    private const string AccountName = "sift-vpngate";
    private string? _vpncmdPath;

    public async Task<string?> ConnectAsync(VpnServer server, string vpncmdPath, CancellationToken ct)
    {
        _vpncmdPath = vpncmdPath;
        var host = VpnProtocolPlanner.SstpHost(server);
        if (host.Length == 0) host = server.IP;
        if (string.IsNullOrWhiteSpace(host)) return "This server has no usable host name for SoftEther.";

        await CleanupAccountAsync(vpncmdPath, ct).ConfigureAwait(false);
        var nic = await FindNicAsync(vpncmdPath, ct).ConfigureAwait(false) ?? "VPN";
        var create = await RunCommandAsync(vpncmdPath,
            ["AccountCreate", AccountName, $"/SERVER:{host}:443", "/HUB:VPNGATE", "/USERNAME:vpn", $"/NICNAME:{nic}"],
            20000, ct).ConfigureAwait(false);
        if (HasError(create)) return "SoftEther could not create the VPN account: " + Summary(create.Output);

        var password = await RunCommandAsync(vpncmdPath,
            ["AccountPassword", AccountName, "/PASSWORD:vpn", "/TYPE:standard"], 15000, ct).ConfigureAwait(false);
        if (HasError(password))
        {
            await CleanupAccountAsync(vpncmdPath, CancellationToken.None).ConfigureAwait(false);
            return "SoftEther could not set the VPN password: " + Summary(password.Output);
        }

        var connect = await RunCommandAsync(vpncmdPath, ["AccountConnect", AccountName], 45000, ct).ConfigureAwait(false);
        if (HasError(connect))
        {
            await CleanupAccountAsync(vpncmdPath, CancellationToken.None).ConfigureAwait(false);
            return "SoftEther could not connect: " + Summary(connect.Output);
        }
        return null;
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        if (_vpncmdPath is null) return;
        await CleanupAccountAsync(_vpncmdPath, ct).ConfigureAwait(false);
    }

    public void StopOnExit()
    {
        if (_vpncmdPath is null) return;
        try
        {
            VpnProcessRunner.RunSync(_vpncmdPath, BuildArgs(["AccountDisconnect", AccountName]), 8000);
            VpnProcessRunner.RunSync(_vpncmdPath, BuildArgs(["AccountDelete", AccountName]), 8000);
        }
        catch (Exception)
        {
            // App exit must not throw.
        }
    }

    private static async Task CleanupAccountAsync(string vpncmdPath, CancellationToken ct)
    {
        try
        {
            await RunCommandAsync(vpncmdPath, ["AccountDisconnect", AccountName], 8000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No active account is fine.
        }
        try
        {
            await RunCommandAsync(vpncmdPath, ["AccountDelete", AccountName], 8000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Missing account is fine.
        }
    }

    private static async Task<string?> FindNicAsync(string vpncmdPath, CancellationToken ct)
    {
        VpnProcessResult result;
        try
        {
            result = await RunCommandAsync(vpncmdPath, ["NicList"], 10000, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
        if (HasError(result)) return null;
        foreach (var raw in result.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (!line.Contains('|')) continue;
            var name = line.Split('|')[0].Trim();
            if (name.Length == 0 || name.StartsWith('-') || name.StartsWith("Virtual Network", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Name", StringComparison.OrdinalIgnoreCase)) continue;
            return name;
        }
        return null;
    }

    private static Task<VpnProcessResult> RunCommandAsync(string vpncmdPath, IReadOnlyList<string> command, int timeoutMs, CancellationToken ct) =>
        VpnProcessRunner.RunAsync(vpncmdPath, BuildArgs(command), timeoutMs, ct);

    private static IReadOnlyList<string> BuildArgs(IReadOnlyList<string> command)
    {
        var args = new List<string> { "localhost", "/CLIENT", "/CMD" };
        args.AddRange(command);
        return args;
    }

    private static bool HasError(VpnProcessResult result) =>
        result.ExitCode != 0 ||
        result.Output.Contains("Error occurred", StringComparison.OrdinalIgnoreCase) ||
        result.Output.Contains("The command failed", StringComparison.OrdinalIgnoreCase) ||
        result.Output.Contains("could not start", StringComparison.OrdinalIgnoreCase);

    private static string Summary(string output)
    {
        var line = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .LastOrDefault(l => l.Length > 0 && !l.StartsWith('-')) ?? "unknown error";
        return line.Length > 180 ? line[..180] : line;
    }
}
