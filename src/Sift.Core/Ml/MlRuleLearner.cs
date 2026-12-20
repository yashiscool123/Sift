using Sift.Core.Filters;
using Sift.Core.Models;

namespace Sift.Core.Ml;

/// <summary>
/// Builds editable ML dynamic rules from the enabled filter-list domain database.
/// The rules are persisted in settings and applied to the local DNS engine.
/// </summary>
public static class MlRuleLearner
{
    public const int MaxRules = 512;
    private const int MaxNewPerRun = 256;

    private static readonly (string Token, string Category, double Score)[] Signatures =
    [
        ("doubleclick", "Ads", 70),
        ("googlesyndication", "Ads", 70),
        ("googleadservices", "Ads", 70),
        ("adservice", "Ads", 60),
        ("adsystem", "Ads", 65),
        ("adserver", "Ads", 60),
        ("advert", "Ads", 55),
        ("banner", "Ads", 50),
        ("promo", "Ads", 45),
        ("analytics", "Telemetry", 65),
        ("telemetry", "Telemetry", 65),
        ("metrics", "Telemetry", 55),
        ("tracker", "Tracking", 65),
        ("tracking", "Tracking", 60),
        ("pixel", "Tracking", 55),
        ("beacon", "Tracking", 55),
        ("click", "Tracking", 45),
    ];

    public static int Learn(EnabledFilterDomains source, AppSettings settings, int maxNew = MaxNewPerRun)
    {
        if (!settings.MlEnabled || settings.MlPausedUntilUtc is { } until && until > DateTimeOffset.UtcNow)
            return 0;
        if (source.Domains.Count == 0 || settings.MlDynamicRules.Count >= MaxRules) return 0;

        var existing = settings.MlDynamicRules
            .Select(r => r.Domain)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var room = Math.Min(maxNew, MaxRules - settings.MlDynamicRules.Count);
        var added = 0;
        var now = DateTimeOffset.UtcNow;
        foreach (var raw in source.Domains)
        {
            if (added >= room) break;
            var domain = DomainRuleValidator.SanitizeDomain(raw);
            if (domain.Length == 0 || existing.Contains(domain)) continue;
            if (MlExceptionValidator.MatchesException(domain, settings.MlExceptions)) continue;
            var match = Signatures.FirstOrDefault(s =>
                domain.Contains(s.Token, StringComparison.OrdinalIgnoreCase));
            if (match.Token is null) continue;
            settings.MlDynamicRules.Add(new MlDynamicRule
            {
                Domain = domain,
                Category = match.Category,
                Score = match.Score,
                CreatedUtc = now.AddMilliseconds(added),
            });
            existing.Add(domain);
            added++;
        }
        return added;
    }
}

/// <summary>Formats ML dynamic rules for the Go engine rule file.</summary>
public static class MlRuleFile
{
    public static List<string> FormatLines(IEnumerable<MlDynamicRule> rules, IEnumerable<string> exceptions)
    {
        var lines = new List<string>();
        foreach (var rule in rules)
        {
            var domain = DomainRuleValidator.SanitizeDomain(rule.Domain ?? "");
            if (domain.Length == 0) continue;
            if (MlExceptionValidator.MatchesException(domain, exceptions)) continue;
            lines.Add($"HOST,{domain},REJECT");
        }
        return lines;
    }
}
