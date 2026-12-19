using Sift.Core;

namespace Sift.Core.Tests;

public class DomainRuleValidatorTests
{
    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("  HTTPS://Example.COM/path?q=1 ", "example.com")]
    [InlineData("sub.example.com:8080", "sub.example.com")]
    [InlineData("example.com.", "example.com")]
    public void SanitizeDomain_MatchesAndroidBehavior(string input, string expected)
    {
        Assert.Equal(expected, DomainRuleValidator.SanitizeDomain(input));
    }

    [Theory]
    [InlineData("HOST-SUFFIX", "doubleclick.net", "doubleclick.net", true)]
    [InlineData("HOST", "https://Ads.Example.com/abc", "ads.example.com", true)]
    [InlineData("HOST-SUFFIX", "", "", false)]
    [InlineData("HOST-SUFFIX", "bad domain.com", "", false)]
    [InlineData("HOST-SUFFIX", "-bad.com", "", false)]
    [InlineData("HOST-KEYWORD", "Analytics", "analytics", true)]
    [InlineData("HOST-KEYWORD", "two words", "", false)]
    [InlineData("DOMAIN-WILDCARD", "*.ads.*.example.com", "*.ads.*.example.com", true)]
    [InlineData("DOMAIN-WILDCARD", "***", "***", false)]
    [InlineData("DOMAIN-REGEX", "^ad[0-9]+\\..+\\.com$", "^ad[0-9]+\\..+\\.com$", true)]
    [InlineData("DOMAIN-REGEX", "(unclosed", "(unclosed", false)]
    [InlineData("IP-CIDR", "192.168.1.0/24", "192.168.1.0/24", true)]
    [InlineData("IP-CIDR", "300.1.1.1", "300.1.1.1", false)]
    [InlineData("IP-CIDR6", "2001:db8::/32", "2001:db8::/32", true)]
    [InlineData("IP-CIDR6", "2001:db8::/129", "2001:db8::/129", false)]
    [InlineData("DST-PORT", "443, 8000-9000", "443, 8000-9000", true)]
    [InlineData("DST-PORT", "70000", "70000", false)]
    [InlineData("DST-PORT", "9000-8000", "9000-8000", false)]
    [InlineData("FINAL", "", "", true)]
    [InlineData("NOT-A-TYPE", "x", "x", false)]
    public void Validate_RuleTypes(string type, string param, string normalized, bool valid)
    {
        var result = DomainRuleValidator.Validate(type, param, "REJECT");
        Assert.Equal(valid, result.IsValid);
        if (valid) Assert.Equal(normalized, result.Normalized);
        else Assert.NotNull(result.Error);
    }

    [Fact]
    public void BuildPreview_UsesAndroidFormat()
    {
        Assert.Equal("HOST-SUFFIX,<param>,REJECT", DomainRuleValidator.BuildPreview("HOST-SUFFIX", " ", "REJECT"));
        Assert.Equal("HOST-SUFFIX,example.com,DIRECT", DomainRuleValidator.BuildPreview("host-suffix", "example.com", "direct"));
        Assert.Equal("FINAL,REJECT", DomainRuleValidator.BuildPreview("FINAL", "", "REJECT"));
    }

    [Fact]
    public void FormatRuleLine_MatchesAndroidFormat()
    {
        Assert.Equal("HOST-SUFFIX,example.com,REJECT", DomainRuleValidator.FormatRuleLine("host-suffix", "example.com", "reject"));
        Assert.Equal("FINAL,DIRECT", DomainRuleValidator.FormatRuleLine("final", "", "direct"));
    }

    [Fact]
    public void Validate_UnknownPolicy_IsRejected()
    {
        var result = DomainRuleValidator.Validate("HOST-SUFFIX", "example.com", "ALLOW-ALL");
        Assert.False(result.IsValid);
        Assert.Contains("policy", result.Error, StringComparison.OrdinalIgnoreCase);
    }
}
