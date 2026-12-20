namespace Sift.Core.Filters;

/// <summary>Decides which saved filter lists are due for automatic update.</summary>
public static class FilterAutoUpdate
{
    public static IReadOnlyList<string> Frequencies { get; } =
        ["6 hours", "12 hours", "24 hours", "48 hours", "Manual"];

    public static bool IsManual(string? frequency) =>
        string.Equals((frequency ?? "").Trim(), "Manual", StringComparison.OrdinalIgnoreCase);

    public static bool ShouldRun(bool enabled, string? frequency) =>
        enabled && !IsManual(frequency);

    public static TimeSpan? Interval(string? frequency) => (frequency ?? "").Trim().ToLowerInvariant() switch
    {
        "6 hours" or "6h" => TimeSpan.FromHours(6),
        "12 hours" or "12h" => TimeSpan.FromHours(12),
        "24 hours" or "24h" or "daily" => TimeSpan.FromHours(24),
        "48 hours" or "48h" => TimeSpan.FromHours(48),
        "manual" => null,
        _ => TimeSpan.FromHours(24),
    };

    public static bool IsDue(FilterListInfo list, string? frequency, DateTimeOffset now)
    {
        var interval = Interval(frequency);
        if (interval is null) return false;
        if (list.LastUpdatedUtc is null) return true;
        return now - list.LastUpdatedUtc.Value >= interval.Value;
    }

    public static List<FilterListInfo> DueLists(IEnumerable<FilterListInfo> lists, string? frequency, DateTimeOffset now) =>
        lists.Where(l => IsDue(l, frequency, now)).ToList();
}
