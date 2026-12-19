namespace Sift.Core.Ml;

/// <summary>Validation for ML classifier exception domains (sanitize, reject invalid or duplicate).</summary>
public static class MlExceptionValidator
{
    public static (bool Ok, string Domain, string? Error) Validate(string input, IEnumerable<string> existing)
    {
        var domain = DomainRuleValidator.SanitizeDomain(input ?? "");
        if (domain.StartsWith("*.", StringComparison.Ordinal)) domain = domain[2..];
        if (domain.Length == 0) return (false, "", "Enter a domain name.");
        if (!DomainRuleValidator.IsValidDomain(domain))
            return (false, "", "Enter a valid domain, for example example.com.");
        if (domain.Contains('*')) return (false, "", "Wildcards are not allowed in an exception.");
        if (existing.Any(e => string.Equals(e, domain, StringComparison.OrdinalIgnoreCase)))
            return (false, "", "This domain is already an exception.");
        return (true, domain, null);
    }

    /// <summary>An exception also covers every subdomain.</summary>
    public static bool MatchesException(string domain, IEnumerable<string> exceptions)
    {
        var d = DomainRuleValidator.SanitizeDomain(domain);
        foreach (var exception in exceptions)
        {
            if (d.Equals(exception, StringComparison.OrdinalIgnoreCase) ||
                d.EndsWith("." + exception, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
