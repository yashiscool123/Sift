using Sift.Core.Models;
using Sift.Core.Rules;

namespace Sift.Core.Tests;

public class RuleImportParserTests
{
    [Fact]
    public void Parse_ReportsErrorsDuplicatesAndComments()
    {
        var text = """
            # comment
            ads.example.com
            ADS.example.com
            https://tracker.example.org/path

            bad domain
            ! another comment
            """;

        var result = RuleImportParser.Parse(text, RuleListKind.Blocklist, "HOST-SUFFIX", "REJECT");

        Assert.Equal(2, result.Rules.Count);
        Assert.Equal("ads.example.com", result.Rules[0].Param);
        Assert.Equal("tracker.example.org", result.Rules[1].Param);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal(2, result.SkippedCommentLines);
        var error = Assert.Single(result.Errors);
        Assert.Equal(6, error.LineNumber);
        Assert.Equal("bad domain", error.Text);
    }

    [Fact]
    public void Parse_SkipsRulesAlreadyInTheList()
    {
        var existing = new[] { "Blocklist|ads.example.com" };
        var result = RuleImportParser.Parse("ads.example.com\nnew.example.com", RuleListKind.Blocklist, "HOST-SUFFIX", "REJECT", existing);

        var rule = Assert.Single(result.Rules);
        Assert.Equal("new.example.com", rule.Param);
        Assert.Equal(1, result.DuplicateCount);
    }

    [Fact]
    public void Parse_EmptyText_ReturnsEmptyResult()
    {
        var result = RuleImportParser.Parse("   \r\n\r\n", RuleListKind.Whitelist, "HOST", "DIRECT");
        Assert.Empty(result.Rules);
        Assert.Empty(result.Errors);
    }
}
