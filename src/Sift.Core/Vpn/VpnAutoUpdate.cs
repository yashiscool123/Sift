using Sift.Core.Filters;

namespace Sift.Core.Vpn;

/// <summary>Decides when the saved VPN server catalog updates in the background.</summary>
public static class VpnAutoUpdate
{
    public static IReadOnlyList<string> Frequencies => FilterAutoUpdate.Frequencies;

    public static bool IsManual(string? frequency) => FilterAutoUpdate.IsManual(frequency);

    public static TimeSpan? Interval(string? frequency) => FilterAutoUpdate.Interval(frequency);

    public static bool ShouldRun(bool enabled, string? frequency) =>
        enabled && !IsManual(frequency);

    public static bool IsRunDue(bool enabled, string? frequency, DateTimeOffset? lastAttemptUtc, DateTimeOffset now)
    {
        if (!ShouldRun(enabled, frequency)) return false;
        var interval = Interval(frequency);
        if (interval is null) return false;
        return lastAttemptUtc is null || now - lastAttemptUtc.Value >= interval.Value;
    }
}
