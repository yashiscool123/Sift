namespace Sift.Core.Models;

public enum RuleListKind
{
    Whitelist,
    Blocklist,
}

public sealed class DomainRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public RuleListKind List { get; set; } = RuleListKind.Blocklist;
    public string Type { get; set; } = "HOST-SUFFIX";
    public string Param { get; set; } = "";
    public string Policy { get; set; } = "REJECT";
    /// <summary>Empty means all apps (global). Windows per-app targeting arrives later.</summary>
    public string TargetApp { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public string RuleLine => DomainRuleValidator.FormatRuleLine(Type, Param, Policy);
}

public sealed record RuleTypeInfo(string Type, string Summary, string Example, string Group)
{
    public override string ToString() => Type;
}

public static class RuleTypes
{
    public static readonly IReadOnlyList<RuleTypeInfo> All =
    [
        new("HOST-SUFFIX", "Match a domain and all of its subdomains", "doubleclick.net", "Domain"),
        new("HOST", "Match one exact domain", "ads.example.com", "Domain"),
        new("HOST-KEYWORD", "Match any domain that contains a keyword", "analytics", "Domain"),
        new("DOMAIN-WILDCARD", "Match a domain with * and ? wildcards", "*.ads.*.example.com", "Domain"),
        new("DOMAIN-REGEX", "Match a domain with a regular expression", "^ad[0-9]+\\..+\\.com$", "Advanced"),
        new("IP-CIDR", "Match an IPv4 address or subnet", "203.0.113.0/24", "Network"),
        new("IP-CIDR6", "Match an IPv6 address or subnet", "2001:db8::/32", "Network"),
        new("DST-PORT", "Match a destination port or port range", "443, 8000-9000", "Network"),
        new("FINAL", "Fallback rule when no other rule matches", "(no parameter)", "Advanced"),
    ];

    public static readonly IReadOnlyList<string> Policies =
        ["REJECT", "REJECT-DROP", "DIRECT", "PASS", "PASS-RULE", "PROXY"];
}

public sealed record ValidationResult(bool IsValid, string? Error, string Normalized, string Preview);

public sealed record ImportLineError(int LineNumber, string Text, string Error);

public sealed class ImportResult
{
    public List<DomainRule> Rules { get; } = [];
    public List<ImportLineError> Errors { get; } = [];
    public int DuplicateCount { get; set; }
    public int SkippedCommentLines { get; set; }
}
