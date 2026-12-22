using System.Text.RegularExpressions;
using Sift.Core.Models;

namespace Sift.Core.Rules;

/// <summary>Matches Domain Rules (HOST, HOST-SUFFIX, keywords, wildcards, regex) with whitelist precedence.</summary>
public sealed class DomainRuleMatcher
{
    private static readonly HashSet<string> AllowPolicies =
        new(["PASS", "PASS-RULE", "DIRECT"], StringComparer.OrdinalIgnoreCase);

    private sealed record Compiled(string Type, string Param, Regex? Regex, string Label);

    private readonly List<Compiled> _allow = [];
    private readonly List<Compiled> _block = [];

    public DomainRuleMatcher(IEnumerable<DomainRule>? rules = null)
    {
        if (rules is null) return;
        foreach (var rule in rules)
        {
            if (rule is null || !rule.Enabled) continue;
            var compiled = Compile(rule);
            if (compiled is null) continue;
            var policy = (rule.Policy ?? "").Trim();
            var isAllow = rule.List == RuleListKind.Whitelist || AllowPolicies.Contains(policy);
            var isBlock = rule.List == RuleListKind.Blocklist && !isAllow &&
                (policy.Equals("REJECT", StringComparison.OrdinalIgnoreCase) || policy.Equals("REJECT-DROP", StringComparison.OrdinalIgnoreCase));
            if (isAllow) _allow.Add(compiled);
            else if (isBlock) _block.Add(compiled);
        }
    }

    public int AllowCount => _allow.Count;
    public int BlockCount => _block.Count;
    public int Count => _allow.Count + _block.Count;
    public bool HasRules => Count > 0;

    /// <summary>Returns true when any whitelist rule matches the host.</summary>
    public bool IsAllowed(string host)
    {
        var h = NormalizeHost(host);
        if (h.Length == 0) return false;
        return _allow.Any(rule => Matches(rule, h));
    }

    /// <summary>Checks whitelist first, then block rules.</summary>
    public bool IsBlocked(string host, out string reason)
    {
        reason = "";
        var h = NormalizeHost(host);
        if (h.Length == 0) return false;
        if (IsAllowed(h)) return false;
        foreach (var rule in _block)
        {
            if (!Matches(rule, h)) continue;
            reason = rule.Label;
            return true;
        }
        return false;
    }

    public static string NormalizeHost(string? raw)
    {
        var host = (raw ?? "").Trim().ToLowerInvariant().TrimEnd('.');
        if (host.StartsWith("http://", StringComparison.Ordinal)) host = host[7..];
        else if (host.StartsWith("https://", StringComparison.Ordinal)) host = host[8..];
        var slash = host.IndexOf('/');
        if (slash >= 0) host = host[..slash];
        var colon = host.IndexOf(':');
        if (colon >= 0 && host.IndexOf(':') == host.LastIndexOf(':')) host = host[..colon];
        return host;
    }

    private static Compiled? Compile(DomainRule rule)
    {
        var type = (rule.Type ?? "").Trim().ToUpperInvariant();
        var raw = (rule.Param ?? "").Trim();
        if (raw.Length == 0) return null;
        try
        {
            switch (type)
            {
                case "HOST":
                case "DOMAIN":
                {
                    var domain = NormalizeHost(DomainRuleValidator.SanitizeDomain(raw));
                    if (domain.Length == 0) return null;
                    return new Compiled("HOST", domain, null, $"Domain rule: {domain}");
                }
                case "HOST-SUFFIX":
                case "DOMAIN-SUFFIX":
                {
                    var domain = NormalizeHost(DomainRuleValidator.SanitizeDomain(raw));
                    if (domain.Length == 0) return null;
                    return new Compiled("HOST-SUFFIX", domain, null, $"Domain rule: {domain}");
                }
                case "HOST-KEYWORD":
                case "DOMAIN-KEYWORD":
                {
                    var keyword = raw.ToLowerInvariant();
                    return new Compiled("HOST-KEYWORD", keyword, null, $"Domain keyword: {keyword}");
                }
                case "DOMAIN-WILDCARD":
                case "HOST-WILDCARD":
                {
                    var pattern = raw.ToLowerInvariant();
                    var regexText = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                    var regex = new Regex(regexText, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
                    return new Compiled("DOMAIN-WILDCARD", pattern, regex, $"Domain wildcard: {pattern}");
                }
                case "DOMAIN-REGEX":
                case "HOST-REGEX":
                {
                    var regex = new Regex(raw, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
                    return new Compiled("DOMAIN-REGEX", raw, regex, $"Domain regex: {raw}");
                }
                default:
                    return null;
            }
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static bool Matches(Compiled rule, string host)
    {
        switch (rule.Type)
        {
            case "HOST":
                return host.Equals(rule.Param, StringComparison.OrdinalIgnoreCase);
            case "HOST-SUFFIX":
                return host.Equals(rule.Param, StringComparison.OrdinalIgnoreCase) ||
                       host.EndsWith("." + rule.Param, StringComparison.OrdinalIgnoreCase);
            case "HOST-KEYWORD":
                return host.Contains(rule.Param, StringComparison.OrdinalIgnoreCase);
            default:
                if (rule.Regex is null) return false;
                try { return rule.Regex.IsMatch(host); }
                catch (RegexMatchTimeoutException) { return false; }
        }
    }
}
