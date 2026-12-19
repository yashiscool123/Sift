using Sift.Core.Models;

namespace Sift.Core.Rules;

/// <summary>Parses one-rule-per-line text for the import flow.</summary>
public static class RuleImportParser
{
    public static ImportResult Parse(
        string text,
        RuleListKind list,
        string type,
        string policy,
        IEnumerable<string>? existingKeys = null)
    {
        var result = new ImportResult();
        var seen = new HashSet<string>(existingKeys ?? [], StringComparer.OrdinalIgnoreCase);
        var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i].Trim();
            if (raw.Length == 0) continue;
            if (raw.StartsWith('#') || raw.StartsWith('!') || raw.StartsWith("//", StringComparison.Ordinal))
            {
                result.SkippedCommentLines++;
                continue;
            }

            var validation = DomainRuleValidator.Validate(type, raw, policy);
            if (!validation.IsValid)
            {
                result.Errors.Add(new ImportLineError(i + 1, raw, validation.Error ?? "Invalid rule."));
                continue;
            }

            var key = $"{list}|{validation.Normalized}";
            if (!seen.Add(key))
            {
                result.DuplicateCount++;
                continue;
            }

            result.Rules.Add(new DomainRule
            {
                List = list,
                Type = type.Trim().ToUpperInvariant(),
                Param = validation.Normalized,
                Policy = policy.Trim().ToUpperInvariant(),
            });
        }

        return result;
    }

    /// <summary>Key used to detect rules that already exist in a list.</summary>
    public static string DuplicateKey(DomainRule rule) =>
        $"{rule.List}|{(rule.Type is "HOST-SUFFIX" or "HOST" or "DOMAIN" or "DOMAIN-SUFFIX" ? DomainRuleValidator.SanitizeDomain(rule.Param) : rule.Param.Trim().ToLowerInvariant())}";
}
