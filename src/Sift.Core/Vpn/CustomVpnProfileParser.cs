using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record CustomVpnProfileResult(VpnServer? Profile, string? Error);

/// <summary>Parses self-contained WireGuard .conf and OpenVPN .ovpn files into local profiles.</summary>
public static partial class CustomVpnProfileParser
{
    public const int MaxFileBytes = 512 * 1024;

    [GeneratedRegex(@"(?im)^\s*remote\s+(\S+)(?:\s+(\d+))?")]
    private static partial Regex RemotePattern();

    public static CustomVpnProfileResult ImportFile(string path, string? displayName = null)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return Fail("Profile file was not found.");
            if (info.Length > MaxFileBytes) return Fail("Profile file is too large. Use a profile under 512 KB.");
            var text = File.ReadAllText(path);
            var name = string.IsNullOrWhiteSpace(displayName) ? Path.GetFileNameWithoutExtension(path) : displayName;
            return Parse(text, name, Path.GetExtension(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail("Could not read the profile file: " + ex.Message);
        }
    }

    public static CustomVpnProfileResult Parse(string text, string profileName, string extension = "")
    {
        if (string.IsNullOrWhiteSpace(text)) return Fail("The profile file is empty.");
        if (text.Length * 2 > MaxFileBytes) return Fail("Profile file is too large. Use a profile under 512 KB.");
        var name = SanitizeName(profileName);
        var kind = extension.Trim().TrimStart('.').ToLowerInvariant();
        if (kind.Length > 0 && name.EndsWith("." + kind, StringComparison.OrdinalIgnoreCase))
            name = name[..^(kind.Length + 1)].Trim();
        if (name.Length == 0) name = "Imported VPN";
        if (kind is "conf" or "wg") return ParseWireGuard(text, name);
        if (kind is "ovpn" or "openvpn") return ParseOpenVpn(text, name);
        return text.Contains("[Interface]", StringComparison.OrdinalIgnoreCase)
            ? ParseWireGuard(text, name)
            : ParseOpenVpn(text, name);
    }

    private static CustomVpnProfileResult ParseWireGuard(string text, string name)
    {
        var section = "";
        var privateKey = "";
        var address = "";
        var hasPeer = false;
        var publicKey = "";
        var endpoint = "";
        foreach (var raw in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim().ToLowerInvariant();
                if (section == "peer")
                {
                    if (hasPeer && (publicKey.Length == 0 || endpoint.Length == 0))
                        return Fail("Each WireGuard [Peer] needs PublicKey and Endpoint.");
                    hasPeer = true;
                    publicKey = "";
                    endpoint = "";
                }
                continue;
            }
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim().ToLowerInvariant();
            var value = line[(eq + 1)..].Trim();
            if (section == "interface")
            {
                if (key == "privatekey") privateKey = value;
                else if (key == "address" && address.Length == 0) address = value;
            }
            else if (section == "peer")
            {
                if (key == "publickey") publicKey = value;
                else if (key == "endpoint") endpoint = value;
            }
        }
        if (privateKey.Length == 0) return Fail("WireGuard profile needs PrivateKey in [Interface].");
        if (address.Length == 0) return Fail("WireGuard profile needs Address in [Interface].");
        if (!hasPeer || publicKey.Length == 0 || endpoint.Length == 0)
            return Fail("WireGuard profile needs a [Peer] with PublicKey and Endpoint.");
        var host = EndpointHost(endpoint);
        if (host.Length == 0) return Fail("WireGuard Endpoint must be host:port.");
        var profile = new VpnServer
        {
            Id = "custom-wg-" + StableName(name),
            ProfileName = name,
            CountryLong = "Custom profile",
            CountryShort = "LOCAL",
            HostName = host,
            IP = host,
            Operator = "WireGuard",
            SupportsWireGuard = true,
            WireGuardConfig = text,
            IsCustomProfile = true,
            IsOnline = true,
            ScanNote = "Imported profile",
        };
        return new CustomVpnProfileResult(profile, null);
    }

    private static CustomVpnProfileResult ParseOpenVpn(string text, string name)
    {
        var remote = RemotePattern().Match(text);
        if (!remote.Success)
            return Fail("OpenVPN profile needs a remote server line. Use a self-contained .ovpn file.");
        var host = remote.Groups[1].Value.Trim();
        if (host.Length == 0) return Fail("OpenVPN profile has an invalid remote server.");
        var port = 1194;
        if (remote.Groups[2].Success)
        {
            if (!int.TryParse(remote.Groups[2].Value, out port) || port < 1 || port > 65535)
                return Fail("OpenVPN remote port must be between 1 and 65535.");
        }
        var profile = new VpnServer
        {
            Id = "custom-ovpn-" + StableName(name),
            ProfileName = name,
            CountryLong = "Custom profile",
            CountryShort = "LOCAL",
            HostName = host,
            IP = host,
            Operator = "OpenVPN",
            SupportsOpenVpn = true,
            HasOpenVpnConfig = true,
            OpenVpnConfig = text,
            OpenVpnRemote = host,
            OpenVpnPort = port,
            IsCustomProfile = true,
            IsOnline = true,
            ScanNote = "Imported profile",
        };
        return new CustomVpnProfileResult(profile, null);
    }

    private static string EndpointHost(string endpoint)
    {
        var value = endpoint.Trim();
        if (value.StartsWith('['))
        {
            var close = value.IndexOf(']');
            return close > 1 && HasValidPort(value[(close + 1)..]) ? value[1..close] : "";
        }
        var colon = value.LastIndexOf(':');
        if (colon <= 0 || !HasValidPort(value[colon..])) return "";
        return value[..colon];
    }

    private static bool HasValidPort(string suffix) =>
        suffix.Length > 1 && suffix[0] == ':' &&
        int.TryParse(suffix[1..], out var port) && port is >= 1 and <= 65535;

    private static string SanitizeName(string value)
    {
        var cleaned = new string(value.Trim().Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' ? c : '-').ToArray());
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return cleaned.Length > 60 ? cleaned[..60].Trim() : cleaned;
    }

    private static string StableName(string value)
    {
        var lower = value.ToLowerInvariant();
        var chars = lower.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        return new string(chars);
    }

    private static CustomVpnProfileResult Fail(string error) => new(null, error);
}
