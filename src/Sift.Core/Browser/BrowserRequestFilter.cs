using System.Text.Json;

namespace Sift.Core.Browser;

/// <summary>Browser rule data compiled from the Android browser_rules.json format.</summary>
public sealed class BrowserRuleSet
{
    public List<string> AdDomains { get; init; } = [];
    public List<string> AdPathPatterns { get; init; } = [];
    public List<string> GamblingKeywords { get; init; } = [];

    public static BrowserRuleSet LoadFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return new BrowserRuleSet();
            return Parse(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new BrowserRuleSet();
        }
    }

    public static BrowserRuleSet Parse(string json)
    {
        try
        {
            var raw = JsonSerializer.Deserialize<RawRules>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (raw is null) return new BrowserRuleSet();
            return new BrowserRuleSet
            {
                AdDomains = raw.AdDomains ?? [],
                AdPathPatterns = raw.AdPathPatterns ?? [],
                GamblingKeywords = raw.GamblingKeywords ?? [],
            };
        }
        catch (JsonException)
        {
            return new BrowserRuleSet();
        }
    }

    private sealed class RawRules
    {
        public List<string>? AdDomains { get; set; }
        public List<string>? AdPathPatterns { get; set; }
        public List<string>? GamblingKeywords { get; set; }
    }
}

/// <summary>Decides if an in-app WebView2 request must be blocked using browser rules and Domain Rules.</summary>
public sealed class BrowserRequestFilter
{
    private readonly HashSet<string> _domains;
    private readonly string[] _pathPatterns;

    public BrowserRequestFilter(BrowserRuleSet rules, IEnumerable<string> blockedDomains)
    {
        _domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in rules.AdDomains.Concat(blockedDomains))
        {
            var normalized = Normalize(domain);
            if (normalized.Length > 0) _domains.Add(normalized);
        }
        _pathPatterns = rules.AdPathPatterns
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .ToArray();
    }

    public int RuleCount => _domains.Count + _pathPatterns.Length;

    public bool IsBlocked(Uri uri, out string reason)
    {
        reason = "";
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https")) return false;
        var host = Normalize(uri.Host);
        foreach (var domain in _domains)
        {
            if (host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Domain rule: " + domain;
                return true;
            }
        }
        var pathAndQuery = uri.PathAndQuery;
        foreach (var pattern in _pathPatterns)
        {
            if (pathAndQuery.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Ad path rule: " + pattern;
                return true;
            }
        }
        return false;
    }

    public static string Normalize(string domain)
    {
        var text = domain.Trim().ToLowerInvariant();
        if (text.StartsWith("||", StringComparison.Ordinal)) text = text[2..];
        if (text.StartsWith("*", StringComparison.Ordinal)) text = text[1..];
        var cut = text.IndexOfAny(['^', '/', '$', '|']);
        if (cut >= 0) text = text[..cut];
        return text.Trim('.', ' ');
    }
}
