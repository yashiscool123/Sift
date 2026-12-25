namespace Sift.Core.Vpn;

/// <summary>Builds the Windows Task Scheduler command for the background VPN and proxy catalog refresh.</summary>
public static class VpnCatalogRefreshSchedule
{
    public const string RefreshArgument = "--refresh-vpn-catalogs";
    public const string TaskNamePrefix = "SiftVpnCatalogRefresh";

    public static int IntervalHours(string? frequency)
    {
        var interval = VpnAutoUpdate.Interval(frequency);
        if (interval is null) return 0;
        return Math.Clamp((int)Math.Round(interval.Value.TotalHours), 1, 48);
    }

    public static string TaskNameFor(string? userName)
    {
        var safe = new string((userName ?? "").Where(char.IsLetterOrDigit).ToArray());
        return safe.Length == 0 ? TaskNamePrefix : $"{TaskNamePrefix}_{safe}";
    }

    public static IReadOnlyList<string> BuildCreateArguments(string taskName, string exePath, int hours, DateTime now)
    {
        var start = now.AddHours(1).ToString("HH:mm");
        return
        [
            "/Create", "/F",
            "/TN", taskName,
            "/SC", "HOURLY",
            "/MO", Math.Clamp(hours, 1, 48).ToString(),
            "/ST", start,
            "/TR", $"\"{exePath}\" {RefreshArgument}",
        ];
    }

    public static IReadOnlyList<string> BuildDeleteArguments(string taskName) =>
        ["/Delete", "/TN", taskName, "/F"];

    public static bool IsCatalogTaskName(string? taskName)
    {
        var name = NormalizeTaskName(taskName);
        return name.Equals(TaskNamePrefix, StringComparison.OrdinalIgnoreCase)
            || name.StartsWith(TaskNamePrefix + "_", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads task names from <c>schtasks.exe /Query /FO CSV</c> output and keeps Sift catalog tasks.</summary>
    public static IReadOnlyList<string> ParseTaskNamesFromCsv(string? csvOutput)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(csvOutput)) return result;
        foreach (var line in csvOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;
            string field;
            if (trimmed[0] == '"')
            {
                var end = trimmed.IndexOf('"', 1);
                field = end > 0 ? trimmed[1..end] : trimmed.Trim('"');
            }
            else
            {
                var comma = trimmed.IndexOf(',');
                field = comma >= 0 ? trimmed[..comma] : trimmed;
            }
            var name = NormalizeTaskName(field);
            if (IsCatalogTaskName(name) && !result.Contains(name, StringComparer.OrdinalIgnoreCase))
                result.Add(name);
        }
        return result;
    }

    private static string NormalizeTaskName(string? taskName)
    {
        var trimmed = (taskName ?? "").Trim().TrimStart('\\');
        var slash = trimmed.LastIndexOf('\\');
        return (slash >= 0 ? trimmed[(slash + 1)..] : trimmed).Trim();
    }
}
