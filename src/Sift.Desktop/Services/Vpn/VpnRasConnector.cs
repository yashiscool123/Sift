using System.Text.RegularExpressions;
using Sift.Core.Vpn;

namespace Sift.Desktop.Services;

/// <summary>Connects VPN Gate servers through the built-in Windows RAS client (SSTP and L2TP/IPsec).</summary>
internal static class VpnRasConnector
{
    internal const string ProfileName = VpnConnectionService.ProfileName;
    private const string UserName = "vpn";
    private const string Password = "vpn";
    private const string Psk = "vpn";

    private static readonly Regex RasErrorRegex = new(@"Remote Access error (\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static async Task<string?> ConnectAsync(VpnServer server, VpnProtocol protocol, CancellationToken ct)
    {
        var address = protocol == VpnProtocol.Sstp ? VpnProtocolPlanner.SstpHost(server) : server.IP;
        if (string.IsNullOrWhiteSpace(address))
            return "This server has no usable host name for SSTP.";

        var add = await VpnProcessRunner.RunPowerShellAsync(BuildAddProfileCommand(address, protocol), 30000, ct).ConfigureAwait(false);
        if (add.ExitCode != 0)
            return $"Could not create the {VpnProtocolPlanner.DisplayName(protocol)} VPN profile: " + Shorten(add.Output);

        var dial = await DialAsync(ct).ConfigureAwait(false);
        return IsRasFailure(dial) ? FriendlyRasError(dial.Output, protocol) : null;
    }

    private static async Task<VpnProcessResult> DialAsync(CancellationToken ct)
    {
        using var process = VpnProcessRunner.StartHidden("rasdial.exe", [ProfileName, UserName, Password], redirectOutput: true);
        if (process is null) return new VpnProcessResult(-1, "rasdial.exe could not start.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(50000);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await Task.Run(() => VpnProcessRunner.RunSync("rasdial.exe", [ProfileName, "/disconnect"], 5000), CancellationToken.None).ConfigureAwait(false);
            VpnProcessRunner.TryKill(process);
            return new VpnProcessResult(-1, "rasdial.exe timed out.");
        }
        var output = ((await stdoutTask.ConfigureAwait(false)) + "\n" + (await stderrTask.ConfigureAwait(false))).Trim();
        return new VpnProcessResult(process.ExitCode, output);
    }

    public static async Task DisconnectAsync(CancellationToken ct)
    {
        try
        {
            await VpnProcessRunner.RunAsync("rasdial.exe", [ProfileName, "/disconnect"], 8000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No active connection is fine.
        }
        try
        {
            await VpnProcessRunner.RunPowerShellAsync(BuildRemoveProfileCommand(), 12000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Missing profile is fine.
        }
    }

    public static void StopOnExit()
    {
        try
        {
            VpnProcessRunner.RunSync("rasdial.exe", [ProfileName, "/disconnect"], 4000);
            VpnProcessRunner.RunPowerShellSync(BuildRemoveProfileCommand(), 5000);
        }
        catch (Exception)
        {
            // App exit must not throw.
        }
    }

    internal static string BuildAddProfileCommand(string address, VpnProtocol protocol)
    {
        var safeAddress = address.Replace("'", "", StringComparison.Ordinal);
        var tunnelType = protocol == VpnProtocol.Sstp ? "Sstp" : "L2tp";
        var pskArg = protocol == VpnProtocol.L2tp ? $" -L2tpPsk '{Psk}'" : "";
        return "$ErrorActionPreference='Stop'; try { " +
               $"if (Get-VpnConnection -Name '{ProfileName}' -ErrorAction SilentlyContinue) {{ Remove-VpnConnection -Name '{ProfileName}' -Force -ErrorAction SilentlyContinue }}; " +
               $"Add-VpnConnection -Name '{ProfileName}' -ServerAddress '{safeAddress}' -TunnelType {tunnelType}{pskArg} " +
               "-AuthenticationMethod MSChapv2 -EncryptionLevel Required -RememberCredential -Force; exit 0 } " +
               "catch { Write-Output $_.Exception.Message; exit 1 }";
    }

    private static string BuildRemoveProfileCommand() =>
        "$ErrorActionPreference='Stop'; try { " +
        $"if (Get-VpnConnection -Name '{ProfileName}' -ErrorAction SilentlyContinue) {{ Remove-VpnConnection -Name '{ProfileName}' -Force -ErrorAction Stop }}; exit 0 }} " +
        "catch { Write-Output $_.Exception.Message; exit 1 }";

    private static bool IsRasFailure(VpnProcessResult result) =>
        result.ExitCode != 0 || RasErrorRegex.IsMatch(result.Output) || result.Output.Contains("error ", StringComparison.OrdinalIgnoreCase);

    private static string FriendlyRasError(string output, VpnProtocol protocol)
    {
        var name = VpnProtocolPlanner.DisplayName(protocol);
        var match = RasErrorRegex.Match(output);
        if (!match.Success) return $"Windows could not connect the {name} VPN: " + Shorten(output);
        return match.Groups[1].Value switch
        {
            "691" => "The VPN server rejected the username or password (error 691).",
            "720" => "Windows could not set up VPN network settings (error 720). The WAN Miniport networking binding may be broken.",
            "789" => $"The {name} security negotiation failed (error 789). The server may not accept {name} right now.",
            "809" => $"The VPN server did not reply in time (error 809). The network or firewall may block {name}.",
            "868" => $"The {name} server address could not be resolved (error 868).",
            _ => $"Windows VPN connection failed (Remote Access error {match.Groups[1].Value}).",
        };
    }

    private static string Shorten(string text)
    {
        var line = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())
            .FirstOrDefault(l => l.Length > 0) ?? "unknown error";
        return line.Length > 160 ? line[..160] : line;
    }
}
