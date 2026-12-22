using System.Text.Json;
using Sift.Core.Models;
using Sift.Core.Rules;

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

/// <summary>Decides if an in-app WebView2 request must be blocked using browser rules, enabled compiled filter lists and Domain Rules.</summary>
public sealed class BrowserRequestFilter
{
    private readonly HashSet<string> _domains;
    private readonly HashSet<string> _coreDomains;
    private readonly HashSet<string> _filterListDomains;
    private readonly string[] _pathPatterns;
    private readonly DomainRuleMatcher _customRules;

    public BrowserRequestFilter(
        BrowserRuleSet rules,
        IEnumerable<string> blockedDomains,
        IEnumerable<string>? compiledFilterDomains = null,
        int compiledFilterListCount = 0,
        IEnumerable<DomainRule>? domainRules = null)
    {
        _domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _coreDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _filterListDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _customRules = new DomainRuleMatcher(domainRules);

        var browserDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in rules.AdDomains)
        {
            var normalized = Normalize(domain);
            if (normalized.Length == 0) continue;
            browserDomains.Add(normalized);
            _domains.Add(normalized);
            _coreDomains.Add(normalized);
        }
        _pathPatterns = rules.AdPathPatterns
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .ToArray();
        BrowserRuleCount = browserDomains.Count + _pathPatterns.Length;

        var domainRuleDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in blockedDomains)
        {
            var normalized = Normalize(domain);
            if (normalized.Length == 0) continue;
            domainRuleDomains.Add(normalized);
            _domains.Add(normalized);
            _coreDomains.Add(normalized);
        }
        DomainRuleCount = domainRuleDomains.Count;

        foreach (var domain in compiledFilterDomains ?? [])
        {
            var normalized = Normalize(domain);
            if (normalized.Length == 0) continue;
            _filterListDomains.Add(normalized);
            _domains.Add(normalized);
        }
        CompiledFilterListCount = Math.Max(0, compiledFilterListCount);
    }

    public int RuleCount => _domains.Count + _pathPatterns.Length + _customRules.Count;
    public int BrowserRuleCount { get; }
    public int DomainRuleCount { get; }
    public int CustomDomainRuleCount => _customRules.Count;
    public int CompiledFilterListCount { get; }
    public int CompiledFilterDomainCount => _filterListDomains.Count;
    public string EnforcementSummary =>
        $"{BrowserRuleCount} browser rules + {DomainRuleCount} Domain Rules + {CompiledFilterListCount} compiled filter list(s) ({CompiledFilterDomainCount:N0} domains)";

    public bool IsWhitelisted(string host) => _customRules.IsAllowed(Normalize(host));

    public bool IsBlocked(Uri uri, out string reason)
    {
        reason = "";
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https")) return false;
        var host = Normalize(uri.Host);
        if (_customRules.IsBlocked(host, out var customReason))
        {
            reason = customReason;
            return true;
        }
        // Whitelist applies to browser rules and filter lists too.
        if (_customRules.IsAllowed(host)) return false;
        foreach (var domain in _domains)
        {
            if (host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
            {
                reason = _coreDomains.Contains(domain) ? "Domain rule: " + domain : "Filter list: " + domain;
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
