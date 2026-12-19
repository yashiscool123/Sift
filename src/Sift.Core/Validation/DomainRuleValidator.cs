using System.Net;
using System.Text.RegularExpressions;
using Sift.Core.Models;

namespace Sift.Core;

/// <summary>Port of the Android rule sanitize/validate/preview helpers.</summary>
public static partial class DomainRuleValidator
{
    [GeneratedRegex(@"^[a-z0-9_]([a-z0-9_-]{0,61}[a-z0-9_])?$")]
    private static partial Regex LabelRegex();

    [GeneratedRegex(@"^((25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)\.){3}(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)(/(3[0-2]|[12]?\d))?$")]
    private static partial Regex Ipv4CidrRegex();

    [GeneratedRegex(@"^[a-z0-9\-.*?]+$")]
    private static partial Regex WildcardRegex();

    public static string SanitizeDomain(string input)
    {
        var d = input.Trim().ToLowerInvariant();
        if (d.StartsWith("http://", StringComparison.Ordinal)) d = d[7..];
        if (d.StartsWith("https://", StringComparison.Ordinal)) d = d[8..];
        var slash = d.IndexOf('/');
        if (slash >= 0) d = d[..slash];
        var colon = d.IndexOf(':');
        if (colon >= 0) d = d[..colon];
        return d.Trim().TrimEnd('.');
    }

    public static bool IsValidDomain(string domain)
    {
        if (string.IsNullOrEmpty(domain) || domain.Length > 253) return false;
        foreach (var label in domain.Split('.'))
        {
            if (!LabelRegex().IsMatch(label)) return false;
        }
        return true;
    }

    public static string FormatRuleLine(string type, string param, string policy)
    {
        var upperType = type.Trim().ToUpperInvariant();
        var upperPolicy = policy.Trim().ToUpperInvariant();
        if (upperType == "FINAL" || upperType == "MATCH") return $"{upperType},{upperPolicy}";
        return $"{upperType},{param.Trim()},{upperPolicy}";
    }

    public static string BuildPreview(string type, string param, string policy)
    {
        var cleanType = type.Trim().ToUpperInvariant();
        var cleanPolicy = policy.Trim().ToUpperInvariant();
        if (cleanType == "FINAL") return $"{cleanType},{cleanPolicy}";
        var shown = param.Trim().Length == 0 ? "<param>" : param.Trim();
        return $"{cleanType},{shown},{cleanPolicy}";
    }

    /// <summary>Validate a rule. Empty param returns a validation error (Save is blocked).</summary>
    public static ValidationResult Validate(string type, string param, string policy)
    {
        var upperType = type.Trim().ToUpperInvariant();
        var upperPolicy = policy.Trim().ToUpperInvariant();
        var trimmed = param.Trim();
        string normalized;
        string? error = null;

        if (!RuleTypes.Policies.Contains(upperPolicy))
        {
            return new ValidationResult(false, "Choose a valid policy.", trimmed, BuildPreview(upperType, trimmed, upperPolicy));
        }

        switch (upperType)
        {
            case "FINAL":
            case "MATCH":
                normalized = "";
                break;

            case "HOST":
            case "HOST-SUFFIX":
            case "DOMAIN":
            case "DOMAIN-SUFFIX":
                normalized = SanitizeDomain(trimmed);
                if (normalized.Length == 0) error = "Enter a domain name.";
                else if (!IsValidDomain(normalized)) error = "Enter a valid domain, for example example.com.";
                break;

            case "HOST-KEYWORD":
            case "DOMAIN-KEYWORD":
                normalized = trimmed.ToLowerInvariant();
                if (normalized.Length == 0) error = "Enter a keyword.";
                else if (normalized.Any(c => char.IsWhiteSpace(c) || c == ',')) error = "A keyword cannot contain spaces or commas.";
                break;

            case "DOMAIN-WILDCARD":
            case "HOST-WILDCARD":
                normalized = trimmed.ToLowerInvariant();
                if (normalized.Length == 0) error = "Enter a wildcard pattern.";
                else if (!WildcardRegex().IsMatch(normalized) || !normalized.Any(char.IsLetterOrDigit))
                    error = "Use letters, digits, '-', '.', '*' and '?' only.";
                break;

            case "DOMAIN-REGEX":
            case "HOST-REGEX":
                normalized = trimmed;
                if (normalized.Length == 0) error = "Enter a regular expression.";
                else
                {
                    try { _ = new Regex(normalized); }
                    catch (ArgumentException) { error = "Invalid regular expression syntax."; }
                }
                break;

            case "IP-CIDR":
                normalized = trimmed;
                if (normalized.Length == 0) error = "Enter an IPv4 address or CIDR subnet.";
                else if (!Ipv4CidrRegex().IsMatch(normalized)) error = "Expected IPv4 or IPv4/CIDR, for example 192.168.1.0/24.";
                break;

            case "IP-CIDR6":
                normalized = trimmed;
                if (normalized.Length == 0) error = "Enter an IPv6 address or CIDR subnet.";
                else if (!IsValidIpv6Cidr(normalized)) error = "Expected IPv6 or IPv6/CIDR, for example 2001:db8::/32.";
                break;

            case "DST-PORT":
            case "SRC-PORT":
                normalized = trimmed;
                if (normalized.Length == 0) error = "Enter a port or port range.";
                else if (!AreValidPorts(normalized)) error = "Use ports 1-65535, for example 443 or 8000-9000.";
                break;

            default:
                return new ValidationResult(false, $"Rule type {upperType} is not supported yet.", trimmed, BuildPreview(upperType, trimmed, upperPolicy));
        }

        return new ValidationResult(error is null, error, normalized, BuildPreview(upperType, normalized, upperPolicy));
    }

    private static bool IsValidIpv6Cidr(string value)
    {
        var parts = value.Split('/');
        if (parts.Length > 2) return false;
        if (!IPAddress.TryParse(parts[0], out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
            return false;
        if (parts.Length == 1) return true;
        return int.TryParse(parts[1], out var prefix) && prefix is >= 0 and <= 128;
    }

    private static bool AreValidPorts(string value)
    {
        foreach (var part in value.Split(','))
        {
            var item = part.Trim();
            if (item.Length == 0) return false;
            var range = item.Split('-');
            if (range.Length > 2) return false;
            if (!int.TryParse(range[0], out var start) || start is < 1 or > 65535) return false;
            if (range.Length == 2 && (!int.TryParse(range[1], out var end) || end is < 1 or > 65535 || end < start)) return false;
        }
        return true;
    }
}
