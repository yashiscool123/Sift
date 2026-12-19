using Sift.Core.Ml;

namespace Sift.Core.Tests;

public class MlExceptionValidatorTests
{
    [Theory]
    [InlineData("Example.com", "example.com")]
    [InlineData("https://www.example.com/path", "www.example.com")]
    [InlineData("*.example.com", "example.com")]
    public void Validate_SanitizesInput(string input, string expected)
    {
        var result = MlExceptionValidator.Validate(input, []);
        Assert.True(result.Ok);
        Assert.Equal(expected, result.Domain);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a domain")]
    [InlineData("foo.*.example.com")]
    public void Validate_RejectsInvalidInput(string input)
    {
        var result = MlExceptionValidator.Validate(input, []);
        Assert.False(result.Ok);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Validate_RejectsDuplicate()
    {
        var result = MlExceptionValidator.Validate("EXAMPLE.com", ["example.com"]);
        Assert.False(result.Ok);
        Assert.Contains("already", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MatchesException_CoversDomainAndSubdomains()
    {
        string[] exceptions = ["example.com"];
        Assert.True(MlExceptionValidator.MatchesException("example.com", exceptions));
        Assert.True(MlExceptionValidator.MatchesException("ads.example.com", exceptions));
        Assert.False(MlExceptionValidator.MatchesException("badexample.com", exceptions));
    }
}
