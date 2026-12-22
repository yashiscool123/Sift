using Sift.Core.Filters;
using Sift.Core.Models;

namespace Sift.Core.Ml;

/// <summary>
/// Builds editable ML dynamic rules from the enabled filter-list domain database.
/// The rules are persisted in settings and applied to the local DNS engine.
/// Learning keeps running as filter lists change and replaces old rules when full.
/// </summary>
public static class MlRuleLearner
{
    public const int MaxRules = 1024;
    private const int MaxNewPerRun = 256;

    private static readonly (string Token, string Category, double Score)[] Signatures =
    [
        ("doubleclick", "Ads", 70),
        ("googlesyndication", "Ads", 70),
        ("googleadservices", "Ads", 70),
        ("googletagservices", "Ads", 65),
        ("amazon-adsystem", "Ads", 70),
        ("adservice", "Ads", 60),
        ("adsystem", "Ads", 65),
        ("adserver", "Ads", 60),
        ("adnxs", "Ads", 65),
        ("criteo", "Ads", 65),
        ("taboola", "Ads", 65),
        ("outbrain", "Ads", 65),
        ("pubmatic", "Ads", 65),
        ("rubiconproject", "Ads", 65),
        ("adform", "Ads", 65),
        ("moatads", "Ads", 65),
        ("adsafeprotected", "Ads", 65),
        ("prebid", "Ads", 60),
        ("advert", "Ads", 55),
        ("sponsor", "Ads", 55),
        ("promo", "Ads", 45),
        ("banner", "Ads", 50),
        ("preroll", "Ads", 55),
        ("midroll", "Ads", 55),
        ("postroll", "Ads", 55),
        ("vast", "Ads", 50),
        ("vpaid", "Ads", 50),
        ("applovin", "Ads", 60),
        ("unityads", "Ads", 60),
        ("adcolony", "Ads", 60),
        ("vungle", "Ads", 60),
        ("inmobi", "Ads", 60),
        ("startapp", "Ads", 60),
        ("chartboost", "Ads", 60),
        ("scorecardresearch", "Tracking", 65),
        ("quantserve", "Tracking", 65),
        ("analytics", "Telemetry", 65),
        ("telemetry", "Telemetry", 65),
        ("metrics", "Telemetry", 55),
        ("metric", "Telemetry", 50),
        ("tracker", "Tracking", 65),
        ("tracking", "Tracking", 60),
        ("pixel", "Tracking", 55),
        ("beacon", "Tracking", 55),
        ("clicktrack", "Tracking", 55),
    ];

    private static readonly Dictionary<string, (string Category, double Score)> LabelSignatures =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["ad"] = ("Ads", 45),
            ["ads"] = ("Ads", 60),
            ["adx"] = ("Ads", 60),
            ["adserver"] = ("Ads", 60),
            ["adservice"] = ("Ads", 60),
            ["adsystem"] = ("Ads", 65),
            ["adunit"] = ("Ads", 55),
            ["adeventtracker"] = ("Ads", 60),
            ["advert"] = ("Ads", 55),
            ["adverts"] = ("Ads", 55),
            ["advertise"] = ("Ads", 55),
            ["advertising"] = ("Ads", 60),
            ["advertiser"] = ("Ads", 60),
            ["advertisement"] = ("Ads", 60),
            ["advertisements"] = ("Ads", 60),
            ["analytics"] = ("Telemetry", 60),
            ["analytic"] = ("Telemetry", 55),
            ["telemetry"] = ("Telemetry", 65),
            ["metrics"] = ("Telemetry", 55),
            ["metric"] = ("Telemetry", 50),
            ["tracker"] = ("Tracking", 65),
            ["trackers"] = ("Tracking", 65),
            ["tracking"] = ("Tracking", 60),
            ["pixel"] = ("Tracking", 55),
            ["pixels"] = ("Tracking", 55),
            ["beacon"] = ("Tracking", 55),
            ["beacons"] = ("Tracking", 55),
            ["sponsor"] = ("Ads", 55),
            ["sponsored"] = ("Ads", 55),
            ["sponsors"] = ("Ads", 55),
            ["promo"] = ("Ads", 45),
            ["promos"] = ("Ads", 45),
            ["promotion"] = ("Ads", 45),
            ["promotions"] = ("Ads", 45),
            ["banner"] = ("Ads", 50),
            ["banners"] = ("Ads", 50),
            ["preroll"] = ("Ads", 55),
            ["midroll"] = ("Ads", 55),
            ["postroll"] = ("Ads", 55),
            ["prebid"] = ("Ads", 60),
        };

    public static int Learn(EnabledFilterDomains source, AppSettings settings, int maxNew = MaxNewPerRun)
    {
        if (source.Domains.Count == 0 || maxNew <= 0) return 0;
        var now = DateTimeOffset.UtcNow;

        var dismissed = settings.MlDismissedDomains.ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Keep the ML rule set aligned with the current enabled filter lists.
        settings.MlDynamicRules.RemoveAll(r =>
            !source.Domains.Contains(r.Domain) &&
            !MlExceptionValidator.MatchesException(r.Domain ?? "", settings.MlExceptions));

        var existing = settings.MlDynamicRules
            .Select(r => r.Domain)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<MlDynamicRule>();
        foreach (var raw in source.Domains)
        {
            if (candidates.Count >= maxNew) break;
            var domain = DomainRuleValidator.SanitizeDomain(raw);
            if (domain.Length == 0 || existing.Contains(domain) || dismissed.Contains(domain)) continue;
            if (MlExceptionValidator.MatchesException(domain, settings.MlExceptions)) continue;
            if (!MlDomainScorer.TryClassify(domain, out var categoryKey, out var score)) continue;
            candidates.Add(new MlDynamicRule
            {
                Domain = domain,
                Category = categoryKey,
                Score = score,
                CreatedUtc = now.AddMilliseconds(candidates.Count),
                Source = "filters",
            });
            existing.Add(domain);
        }
        if (candidates.Count == 0) return 0;

        var room = MaxRules - settings.MlDynamicRules.Count;
        if (room < candidates.Count)
        {
            var removeCount = candidates.Count - room;
            var oldest = settings.MlDynamicRules
                .OrderBy(r => r.CreatedUtc)
                .Take(removeCount)
                .Select(r => r.Domain)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            settings.MlDynamicRules.RemoveAll(r => oldest.Contains(r.Domain));
        }

        var added = 0;
        foreach (var rule in candidates)
        {
            if (settings.MlDynamicRules.Count >= MaxRules) break;
            settings.MlDynamicRules.Add(rule);
            added++;
        }
        return added;
    }

    /// <summary>Scores one domain with the shared Android-equivalent lexical scorer.</summary>
    public static bool TryClassify(string domain, out string category, out double score)
    {
        if (MlDomainScorer.TryClassify(domain, out var key, out var value))
        {
            category = MlDomainScorer.CategoryLabel(key);
            score = value;
            return true;
        }
        category = "";
        score = 0;
        return false;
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
            var reason = "ml_" + MlDomainScorer.CodeFromCategory(rule.Category);
            lines.Add($"ML,{domain},{reason}");
        }
        return lines;
    }
}
