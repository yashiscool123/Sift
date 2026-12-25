using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record VpnProxyConfigResult(
    bool Success, string Protocol, string Server, int Port, string ConfigJson, string DisplayName, string Error)
{
    public static VpnProxyConfigResult Failed(string error) => new(false, "", "", 0, "", "", error);

    public static VpnProxyConfigResult Ok(string protocol, string server, int port, object config, string displayName) =>
        new(true, protocol, server, port, JsonSerializer.Serialize(config), displayName, "");
}

/// <summary>Reads PublicVPNList proxy download links and converts proxy URIs to sift-engine proxy JSON.</summary>
public static class VpnProxyConfigParser
{
    public const string PublicVpnListBase = "https://publicvpnlist.com";

    private static readonly Regex ConfigLinkPattern = new(
        "href\\s*=\\s*[\"']([^\"']*(?:protocols|vless)/download\\.php\\?[^\"']+)[\"']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ProxyUriPattern = new(
        "(?:vless|vmess|trojan|ss|hysteria2|hy2|tuic|masque)://[^\\s\"'<>]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? ExtractConfigLink(string html)
    {
        var match = ConfigLinkPattern.Match(html ?? "");
        if (!match.Success) return null;
        var raw = WebUtility.HtmlDecode(match.Groups[1].Value).Trim();
        if (raw.Length == 0) return null;
        if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return raw;
        return PublicVpnListBase + "/" + raw.TrimStart('/');
    }

    public static string? ExtractProxyUri(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0) return null;
        var line = trimmed.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)[0].Trim();
        if (line.Contains("://", StringComparison.Ordinal))
        {
            var schemeEnd = line.IndexOf("://", StringComparison.Ordinal);
            if (schemeEnd > 0 && ProxyUriPattern.IsMatch(line)) return line.TrimEnd('#');
        }
        var match = ProxyUriPattern.Match(trimmed);
        return match.Success ? match.Value.TrimEnd('#') : null;
    }

    public static string ProtocolKey(string? catalogProtocol) =>
        (catalogProtocol ?? "").Trim().ToLowerInvariant() switch
        {
            "ss" => "shadowsocks",
            "hy2" => "hysteria2",
            var other => other,
        };

    public static bool IsSupportedProtocol(string? key) =>
        key is "vless" or "vmess" or "trojan" or "shadowsocks" or "hysteria2" or "tuic";

    public static VpnProxyConfigResult Parse(string? rawUri)
    {
        var trimmed = (rawUri ?? "").Trim();
        if (trimmed.Length == 0) return VpnProxyConfigResult.Failed("The proxy config is empty.");
        var schemeEnd = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd <= 0) return VpnProxyConfigResult.Failed("The proxy config is not a valid URI.");
        var scheme = trimmed[..schemeEnd].ToLowerInvariant();
        return scheme switch
        {
            "vless" => ParseStandard(trimmed, "vless", "VLESS"),
            "trojan" => ParseStandard(trimmed, "trojan", "Trojan"),
            "hysteria2" or "hy2" => ParseStandard(trimmed, "hysteria2", "Hysteria2"),
            "tuic" => ParseStandard(trimmed, "tuic", "TUIC"),
            "ss" => ParseShadowsocks(trimmed),
            "vmess" => ParseVmess(trimmed),
            _ => VpnProxyConfigResult.Failed("Unsupported proxy protocol: " + scheme),
        };
    }

    private static VpnProxyConfigResult ParseStandard(string raw, string protocol, string displayName)
    {
        var (withoutFragment, tag) = SplitFragment(raw);
        if (!Uri.TryCreate(withoutFragment, UriKind.Absolute, out var uri))
            return VpnProxyConfigResult.Failed($"The {displayName} URI is not valid.");
        var host = uri.Host.Trim('[', ']');
        if (host.Length == 0) return VpnProxyConfigResult.Failed($"The {displayName} URI is missing a server address.");
        var defaultPort = 443;
        var port = uri.Port > 0 ? uri.Port : defaultPort;
        var query = ParseQuery(RawQuery(withoutFragment));
        var userInfo = Unescape(uri.UserInfo);
        var map = new Dictionary<string, object?>
        {
            ["server"] = host,
            ["port"] = port,
        };
        AddIf(map, "tag", tag);
        switch (protocol)
        {
            case "vless":
            {
                if (userInfo.Length == 0) return VpnProxyConfigResult.Failed("The VLESS URI is missing a UUID.");
                var security = Value(query, "security").ToLowerInvariant();
                if (security.Length == 0) security = port == 443 ? "tls" : "none";
                var network = Value(query, "type").ToLowerInvariant();
                if (network.Length == 0) network = "tcp";
                map["uuid"] = userInfo;
                map["security"] = security;
                map["network"] = network;
                AddIf(map, "sni", Value(query, "sni"));
                AddIf(map, "wsPath", Value(query, "path"));
                AddIf(map, "wsHost", Value(query, "host"));
                AddIf(map, "publicKey", Value(query, "pbk"));
                AddIf(map, "shortId", Value(query, "sid"));
                AddIf(map, "spiderX", Value(query, "spx"));
                AddIf(map, "fingerprint", Value(query, "fp"));
                AddIf(map, "flow", Value(query, "flow"));
                AddIf(map, "alpn", Value(query, "alpn"));
                AddBool(map, "allowInsecure", IsTrue(Value(query, "allowinsecure")) || IsTrue(Value(query, "allow_insecure")));
                break;
            }
            case "trojan":
            {
                if (userInfo.Length == 0 || userInfo == ":") return VpnProxyConfigResult.Failed("The Trojan URI is missing a password.");
                var password = userInfo.StartsWith(':') ? userInfo[1..] : userInfo;
                var network = Value(query, "type").ToLowerInvariant();
                if (network.Length == 0) network = "tcp";
                map["password"] = password;
                map["network"] = network;
                AddIf(map, "sni", Value(query, "sni"));
                AddIf(map, "wsPath", Value(query, "path"));
                AddIf(map, "wsHost", Value(query, "host"));
                AddIf(map, "alpn", Value(query, "alpn"));
                AddBool(map, "allowInsecure", IsTrue(Value(query, "allowinsecure")) || IsTrue(Value(query, "allow_insecure")));
                break;
            }
            case "hysteria2":
            {
                if (userInfo.Length == 0) return VpnProxyConfigResult.Failed("The Hysteria2 URI is missing a password.");
                map["password"] = userInfo;
                AddIf(map, "sni", Value(query, "sni"));
                AddIf(map, "obfs", Value(query, "obfs"));
                AddIf(map, "obfsPassword", Value(query, "obfs-password"));
                AddIf(map, "alpn", Value(query, "alpn"));
                AddBool(map, "allowInsecure", IsTrue(Value(query, "insecure")) || IsTrue(Value(query, "allow_insecure")) ||
                                             IsTrue(Value(query, "allowinsecure")));
                break;
            }
            case "tuic":
            {
                var colon = userInfo.IndexOf(':');
                var uuid = colon > 0 ? userInfo[..colon] : userInfo;
                var password = colon > 0 ? userInfo[(colon + 1)..] : "";
                if (uuid.Length == 0) return VpnProxyConfigResult.Failed("The TUIC URI is missing a UUID.");
                map["uuid"] = uuid;
                map["password"] = password;
                var congestion = Value(query, "congestion_control");
                map["congestionControl"] = congestion.Length > 0 ? congestion : "bbr";
                var relay = Value(query, "udp_relay_mode");
                map["udpRelayMode"] = relay.Length > 0 ? relay : "native";
                AddIf(map, "sni", Value(query, "sni"));
                AddIf(map, "alpn", Value(query, "alpn"));
                AddBool(map, "allowInsecure", IsTrue(Value(query, "allow_insecure")) || IsTrue(Value(query, "allowinsecure")));
                break;
            }
        }
        return VpnProxyConfigResult.Ok(protocol, host, port, map, displayName);
    }

    private static VpnProxyConfigResult ParseShadowsocks(string raw)
    {
        var body = raw["ss://".Length..];
        var (bodyNoFragment, tag) = SplitFragment(body);
        var question = bodyNoFragment.IndexOf('?');
        var query = question >= 0 ? ParseQuery(bodyNoFragment[(question + 1)..]) : new Dictionary<string, string>();
        bodyNoFragment = (question >= 0 ? bodyNoFragment[..question] : bodyNoFragment).Trim().TrimEnd('/');
        string method;
        string password;
        string hostPort;
        var at = bodyNoFragment.LastIndexOf('@');
        if (at > 0)
        {
            hostPort = bodyNoFragment[(at + 1)..];
            var userInfo = bodyNoFragment[..at];
            var decoded = TryDecodeBase64(userInfo) ?? Unescape(userInfo);
            if (!decoded.Contains(':') && decoded == userInfo)
                return VpnProxyConfigResult.Failed("The Shadowsocks URI is missing a method and password.");
            decoded = Unescape(decoded);
            var colon = decoded.IndexOf(':');
            if (colon <= 0) return VpnProxyConfigResult.Failed("The Shadowsocks URI is missing a method and password.");
            method = decoded[..colon];
            password = decoded[(colon + 1)..];
        }
        else
        {
            var decoded = TryDecodeBase64(bodyNoFragment);
            if (decoded is null) return VpnProxyConfigResult.Failed("The Shadowsocks URI is not valid.");
            var innerAt = decoded.LastIndexOf('@');
            if (innerAt <= 0) return VpnProxyConfigResult.Failed("The Shadowsocks URI is not valid.");
            var credentials = decoded[..innerAt];
            hostPort = decoded[(innerAt + 1)..];
            var colon = credentials.IndexOf(':');
            if (colon <= 0) return VpnProxyConfigResult.Failed("The Shadowsocks URI is missing a method and password.");
            method = credentials[..colon];
            password = credentials[(colon + 1)..];
        }
        var split = SplitHostPort(hostPort, 8388);
        if (split is null) return VpnProxyConfigResult.Failed("The Shadowsocks URI has an invalid server address.");
        var map = new Dictionary<string, object?>
        {
            ["method"] = method,
            ["password"] = password,
            ["server"] = split.Value.Host,
            ["port"] = split.Value.Port,
        };
        AddIf(map, "tag", tag);
        var security = Value(query, "security").ToLowerInvariant();
        if (security.Length > 0) map["security"] = security;
        AddIf(map, "sni", Value(query, "sni"));
        AddBool(map, "allowInsecure", IsTrue(Value(query, "insecure")) || IsTrue(Value(query, "allowinsecure")) ||
                                       IsTrue(Value(query, "allow_insecure")));
        return VpnProxyConfigResult.Ok("shadowsocks", split.Value.Host, split.Value.Port, map, "Shadowsocks");
    }

    private static VpnProxyConfigResult ParseVmess(string raw)
    {
        var encoded = raw["vmess://".Length..].Trim();
        var hash = encoded.IndexOf('#');
        if (hash >= 0) encoded = encoded[..hash];
        if (encoded.Contains('?')) encoded = encoded[..encoded.IndexOf('?')];
        var decoded = TryDecodeBase64(encoded);
        if (decoded is null) return VpnProxyConfigResult.Failed("The VMess config is not valid base64.");
        try
        {
            using var document = JsonDocument.Parse(decoded);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return VpnProxyConfigResult.Failed("The VMess config is not a JSON object.");
            var server = StringValue(root, "add");
            var uuid = StringValue(root, "id");
            var port = IntValue(root, "port", 443);
            if (server.Length == 0 || uuid.Length == 0 || port is < 1 or > 65535)
                return VpnProxyConfigResult.Failed("The VMess config is missing server, port or id.");
            var network = StringValue(root, "net");
            if (network.Length == 0) network = "tcp";
            var tls = StringValue(root, "tls").Equals("tls", StringComparison.OrdinalIgnoreCase) ? "tls" : "none";
            var sni = StringValue(root, "sni");
            if (sni.Length == 0) sni = StringValue(root, "host");
            var map = new Dictionary<string, object?>
            {
                ["server"] = server,
                ["port"] = port,
                ["uuid"] = uuid,
                ["alterId"] = IntValue(root, "aid", 0),
                ["security"] = "auto",
                ["network"] = network,
                ["tls"] = tls,
            };
            AddIf(map, "sni", sni);
            AddIf(map, "wsPath", StringValue(root, "path"));
            AddIf(map, "wsHost", StringValue(root, "host"));
            AddIf(map, "tag", StringValue(root, "ps"));
            return VpnProxyConfigResult.Ok("vmess", server, port, map, "VMess");
        }
        catch (JsonException)
        {
            return VpnProxyConfigResult.Failed("The VMess config is not valid JSON.");
        }
    }

    private static (string Text, string Tag) SplitFragment(string raw)
    {
        var hash = raw.IndexOf('#');
        if (hash < 0) return (raw, "");
        return (raw[..hash], Unescape(raw[(hash + 1)..]));
    }

    private static string RawQuery(string raw)
    {
        var question = raw.IndexOf('?');
        return question >= 0 ? raw[(question + 1)..] : "";
    }

    private static Dictionary<string, string> ParseQuery(string rawQuery)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(rawQuery)) return map;
        foreach (var part in rawQuery.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = part.IndexOf('=');
            var key = Unescape(equals >= 0 ? part[..equals] : part).ToLowerInvariant();
            var value = equals >= 0 ? Unescape(part[(equals + 1)..]) : "";
            if (key.Length > 0) map[key] = value;
        }
        return map;
    }

    private static string Value(Dictionary<string, string> query, string key) =>
        query.TryGetValue(key, out var value) ? value : "";

    private static bool IsTrue(string value) => value is "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);

    private static string Unescape(string? value) =>
        string.IsNullOrEmpty(value) ? "" : Uri.UnescapeDataString(value.Replace("+", "%20"));

    private static void AddIf(Dictionary<string, object?> map, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) map[key] = value;
    }

    private static void AddBool(Dictionary<string, object?> map, string key, bool value)
    {
        if (value) map[key] = true;
    }

    private static (string Host, int Port)? SplitHostPort(string value, int defaultPort)
    {
        var trimmed = value.Trim().TrimEnd('/');
        if (trimmed.Length == 0) return null;
        string host;
        var port = defaultPort;
        if (trimmed.StartsWith('['))
        {
            var close = trimmed.IndexOf(']');
            if (close <= 1) return null;
            host = trimmed[1..close];
            if (close + 1 < trimmed.Length && trimmed[close + 1] == ':')
                int.TryParse(trimmed[(close + 2)..], NumberStyles.None, CultureInfo.InvariantCulture, out port);
        }
        else
        {
            var colon = trimmed.LastIndexOf(':');
            if (colon > 0 && trimmed.IndexOf(':') == colon)
            {
                host = trimmed[..colon];
                if (!int.TryParse(trimmed[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port)) return null;
            }
            else
            {
                host = trimmed;
            }
        }
        if (host.Length == 0 || port is < 1 or > 65535) return null;
        return (host, port);
    }

    private static string? TryDecodeBase64(string input)
    {
        var clean = input.Trim().Replace('-', '+').Replace('_', '/');
        var padding = clean.Length % 4;
        if (padding is 2 or 3) clean += new string('=', 4 - padding);
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(clean));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string StringValue(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)) return "";
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.GetRawText(),
            _ => "",
        };
    }

    private static int IntValue(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out var value)) return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String &&
            int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        return fallback;
    }
}
