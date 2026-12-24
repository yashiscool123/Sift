using Sift.Core.Filters;

namespace Sift.Core.Tests;

public class FilterListDomainParserTests
{
    [Fact]
    public void ParseLines_ReadsHostsSinkVariantsAndMultipleHosts()
    {
        string[] lines =
        [
            "0.0.0.1 ads.example.com tracker.example.com # note ignored.example.com",
            "::1 ipv6.example.com",
            ":: zero.example.com",
            "127.0.0.1\tTabbed.Example.com # comment",
        ];

        var domains = FilterListDomainParser.ParseLines(lines);

        Assert.Contains("ads.example.com", domains);
        Assert.Contains("tracker.example.com", domains);
        Assert.Contains("ipv6.example.com", domains);
        Assert.Contains("zero.example.com", domains);
        Assert.Contains("tabbed.example.com", domains);
        Assert.DoesNotContain("ignored.example.com", domains);
        Assert.DoesNotContain("localhost", domains);
    }
}
