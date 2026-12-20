namespace Sift.Core.Filters;

/// <summary>One downloaded and compiled filter list stored in the Sift data folder.</summary>
public sealed class FilterListInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Ad Blocking";
    public string Source { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool Starred { get; set; }
    public bool IsBuiltIn { get; set; }
    public int RuleCount { get; set; }
    public DateTimeOffset? LastUpdatedUtc { get; set; }
    public string Error { get; set; } = "";
}

public sealed record RecommendedFilter(string Id, string Name, string Url, string Description, string Category);

public sealed record FilterCompileResult(int RuleCount, string? Error);

public sealed record EnabledFilterDomains(int CompiledListCount, IReadOnlySet<string> Domains);
