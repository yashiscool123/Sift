using System.Globalization;
using System.Text;
using Sift.Core.Dns;
using Sift.Core.Models;
using Sift.Core.SystemIntegration;

namespace Sift.Core.Engine;

/// <summary>Start options for the local loopback test engine.</summary>
public sealed record EngineOptions(
    string Host,
    int Port,
    string Upstream,
    string Fallback,
    string ResponseType,
    string? RulesFile,
    bool LogQueries,
    string? TriePaths = null,
    string? BloomPaths = null,
    string Protocol = "PLAIN",
    string DohUrl = "",
    string OdoHRelay = "",
    bool SafeSearch = false,
    bool YouTubeRestricted = false,
    bool ExcludeLan = false,
    string PreferredIpType = "auto",
    bool MlEnabled = false,
    bool MlPaused = false)
{
    public const int DefaultPort = 53053;
    public const string DefaultHost = "127.0.0.1";
    private const string DefaultUpstream = "1.1.1.1";

    public static EngineOptions FromSettings(AppSettings settings, string? rulesFile, int port = DefaultPort,
        IEnumerable<string>? triePaths = null, IEnumerable<string>? bloomPaths = null)
    {
        var provider = DnsProviderCatalog.Get(settings.DnsProviderId);
        var isCustom = string.Equals(provider.Id, "custom", StringComparison.OrdinalIgnoreCase);

        var address = isCustom ? (settings.CustomDnsAddress ?? "").Trim() : provider.Address.Trim();
        var useSystem = string.Equals(provider.Id, "system", StringComparison.OrdinalIgnoreCase) ||
            address.Length == 0 || address == "0.0.0.0";
        ResolvedSystemDns? resolvedSystem = useSystem ? SystemDnsResolver.Resolve() : null;
        var upstream = useSystem ? resolvedSystem!.Primary : address;
        var dohUrl = isCustom ? (settings.DohUrl ?? "").Trim()
            : !string.IsNullOrWhiteSpace(settings.DohUrl) ? settings.DohUrl.Trim()
            : !string.IsNullOrWhiteSpace(provider.DohUrl) ? provider.DohUrl
            : "";
        var relay = isCustom ? (settings.OdoHRelayUrl ?? "").Trim()
            : !string.IsNullOrWhiteSpace(settings.OdoHRelayUrl) ? settings.OdoHRelayUrl.Trim()
            : !string.IsNullOrWhiteSpace(provider.OdoHRelayUrl) ? provider.OdoHRelayUrl
            : "";
        var protocol = NormalizeProtocol(settings.DnsProtocol, dohUrl);
        if (protocol == "PLAIN" && !isCustom && provider.ProtocolArg != "PLAIN" && string.IsNullOrWhiteSpace(settings.DohUrl) &&
            string.Equals(settings.DnsProtocol, "PLAIN", StringComparison.OrdinalIgnoreCase) && provider.SupportsDoh == false && provider.ProtocolArg is "DOQ" or "DOH3")
            protocol = provider.ProtocolArg;
        if (protocol == "PLAIN") dohUrl = "";
        if (protocol != "ODOH") relay = "";
        if (protocol is "DOQ" && !dohUrl.StartsWith("quic://", StringComparison.OrdinalIgnoreCase) && dohUrl.Length > 0)
            dohUrl = "quic://" + dohUrl.Replace("https://", "", StringComparison.OrdinalIgnoreCase);
        if (protocol is "DOH3" && !dohUrl.StartsWith("h3://", StringComparison.OrdinalIgnoreCase) && dohUrl.Length > 0)
            dohUrl = "h3://" + dohUrl.Replace("https://", "", StringComparison.OrdinalIgnoreCase);

        var fallback = (settings.FallbackDnsAddress ?? "").Trim();
        if (useSystem && (fallback.Length == 0 || fallback == "0.0.0.0") && resolvedSystem is not null)
            fallback = resolvedSystem.Secondary;
        if (string.Equals(fallback, upstream, StringComparison.OrdinalIgnoreCase)) fallback = "";
        var tries = triePaths is null ? "" : string.Join(",", triePaths.Where(p => !string.IsNullOrWhiteSpace(p)));
        var blooms = bloomPaths is null ? "" : string.Join(",", bloomPaths.Where(p => !string.IsNullOrWhiteSpace(p)));
        var mlPaused = settings.MlPausedUntilUtc is { } until && until > DateTimeOffset.UtcNow;
        return new EngineOptions(DefaultHost, port, upstream, fallback, FormatResponseType(settings.DnsResponseType),
            rulesFile, settings.RecordDnsLogs, tries.Length == 0 ? null : tries, blooms.Length == 0 ? null : blooms,
            protocol, dohUrl, relay, settings.SafeSearch, settings.YouTubeRestricted, settings.ExcludeLanTraffic,
            string.IsNullOrWhiteSpace(settings.PreferredIpType) ? "auto" : settings.PreferredIpType,
            settings.MlEnabled && !mlPaused, mlPaused);
    }

    public static string NormalizeProtocol(string? value, string? dohUrl = null)
    {
        var raw = (value ?? "PLAIN").Trim().ToUpperInvariant();
        if (raw is "H3") raw = "DOH3";
        if (raw is not ("PLAIN" or "DOH" or "DOT" or "DOQ" or "ODOH" or "DOH3"))
        {
            var url = dohUrl ?? "";
            if (url.StartsWith("quic://", StringComparison.OrdinalIgnoreCase)) return "DOQ";
            if (url.StartsWith("h3://", StringComparison.OrdinalIgnoreCase)) return "DOH3";
            if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return "DOH";
            return "PLAIN";
        }
        return raw;
    }

    public static string FormatResponseType(DnsResponseType type) => type switch
    {
        DnsResponseType.Nxdomain => "NXDOMAIN",
        DnsResponseType.Refused => "REFUSED",
        _ => "CUSTOM_IP",
    };
}

public static class EngineArguments
{
    public static IReadOnlyList<string> Build(EngineOptions options)
    {
        var args = new List<string>
        {
            "-host", options.Host,
            "-port", options.Port.ToString(CultureInfo.InvariantCulture),
            "-upstream", options.Upstream,
            "-response", options.ResponseType,
            "-control-stdin",
            "-log-queries=" + (options.LogQueries ? "true" : "false"),
            "-protocol", options.Protocol,
            "-preferred-ip", options.PreferredIpType,
            "-safe-search=" + (options.SafeSearch ? "true" : "false"),
            "-youtube-restricted=" + (options.YouTubeRestricted ? "true" : "false"),
            "-exclude-lan=" + (options.ExcludeLan ? "true" : "false"),
            "-ml-enabled=" + (options.MlEnabled ? "true" : "false"),
            "-ml-paused=" + (options.MlPaused ? "true" : "false"),
        };
        if (!string.IsNullOrWhiteSpace(options.Fallback))
        {
            args.Add("-fallback");
            args.Add(options.Fallback);
        }
        if (!string.IsNullOrWhiteSpace(options.DohUrl))
        {
            args.Add("-doh-url");
            args.Add(options.DohUrl);
        }
        if (!string.IsNullOrWhiteSpace(options.OdoHRelay))
        {
            args.Add("-odoh-relay");
            args.Add(options.OdoHRelay);
        }
        if (!string.IsNullOrWhiteSpace(options.RulesFile))
        {
            args.Add("-rules");
            args.Add(options.RulesFile);
        }
        if (!string.IsNullOrWhiteSpace(options.TriePaths))
        {
            args.Add("-trie");
            args.Add(options.TriePaths);
        }
        if (!string.IsNullOrWhiteSpace(options.BloomPaths))
        {
            args.Add("-bloom");
            args.Add(options.BloomPaths);
        }
        return args;
    }
}

/// <summary>Writes app Domain Rules into the simple rule line format the Go helper reads.</summary>
public static class EngineRuleFile
{
    private static readonly HashSet<string> BlockPolicies =
        new(["REJECT", "REJECT-DROP"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> AllowPolicies =
        new(["PASS", "PASS-RULE", "DIRECT"], StringComparer.OrdinalIgnoreCase);

    private static string? MapType(string type)
    {
        var upper = (type ?? "").Trim().ToUpperInvariant();
        return upper switch
        {
            "HOST" or "DOMAIN" => "HOST",
            "HOST-SUFFIX" or "DOMAIN-SUFFIX" => "HOST-SUFFIX",
            "HOST-KEYWORD" or "DOMAIN-KEYWORD" => "HOST-KEYWORD",
            "DOMAIN-WILDCARD" or "HOST-WILDCARD" => "DOMAIN-WILDCARD",
            "DOMAIN-REGEX" or "HOST-REGEX" => "DOMAIN-REGEX",
            _ => null,
        };
    }

    /// <summary>Block rules come first, then allow rules, so allow wins on the same domain.</summary>
    public static List<string> FormatLines(IEnumerable<DomainRule> rules)
    {
        var lines = new List<string>();
        var all = rules.Where(r => r is not null).ToList();
        Add(lines, all.Where(r => r.List == RuleListKind.Blocklist), BlockPolicies);
        Add(lines, all.Where(r => r.List == RuleListKind.Whitelist), AllowPolicies);
        return lines;
    }

    private static void Add(List<string> lines, IEnumerable<DomainRule> rules, HashSet<string> policies)
    {
        foreach (var rule in rules)
        {
            if (!rule.Enabled) continue;
            var type = MapType(rule.Type ?? "");
            if (type is null) continue;
            var policy = (rule.Policy ?? "").Trim().ToUpperInvariant();
            if (!policies.Contains(policy)) continue;
            var rawParam = (rule.Param ?? "").Trim();
            if (rawParam.Length == 0 || rawParam.Contains(',') || rawParam.Contains('\n') || rawParam.Contains('\r')) continue;
            string param;
            if (type is "HOST" or "HOST-SUFFIX")
            {
                param = DomainRuleValidator.SanitizeDomain(rawParam);
                if (!DomainRuleValidator.IsValidDomain(param)) continue;
            }
            else if (type is "HOST-KEYWORD" or "DOMAIN-WILDCARD")
            {
                param = rawParam.ToLowerInvariant();
            }
            else
            {
                param = rawParam;
            }
            lines.Add($"{type},{param},{policy}");
        }
    }

    public static int Write(string path, IEnumerable<DomainRule> rules, IEnumerable<string>? extraLines = null)
    {
        var lines = FormatLines(rules);
        if (extraLines is not null) lines.AddRange(extraLines.Where(l => !string.IsNullOrWhiteSpace(l) && !l.Contains('\n') && !l.Contains('\r')));
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var body = new StringBuilder();
        body.Append("# Generated by Sift from Domain Rules. Do not edit.\n");
        foreach (var line in lines) body.Append(line).Append('\n');
        var temp = path + ".tmp";
        File.WriteAllText(temp, body.ToString(), new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
        return lines.Count;
    }
}
