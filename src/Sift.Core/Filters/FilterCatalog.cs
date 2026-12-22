using System.Reflection;
using System.Text.Json;

namespace Sift.Core.Filters;

/// <summary>One entry in the shared filter catalog built from filterslist.com and the Android presets.</summary>
public sealed record FilterCatalogEntry(
    string Id,
    string Name,
    string Description,
    string Category,
    IReadOnlyList<string> Urls,
    string HomeUrl,
    string Source)
{
    public string PrimaryUrl => Urls.Count == 0 ? "" : Urls[0];
}

/// <summary>Loads the shared catalog embedded from shared-data/filter_catalog.json.</summary>
public static class FilterCatalog
{
    private const string ResourceName = "Sift.Core.filter_catalog.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly Lazy<IReadOnlyList<FilterCatalogEntry>> Loaded = new(Load);

    public static IReadOnlyList<FilterCatalogEntry> All => Loaded.Value;

    // Curated subset shown in the Recommended card. Every entry stays in the full list.
    private static readonly string[] Featured =
    [
        "AdGuard DNS filter",
        "AdGuard Tracking Protection filter",
        "AdGuard Mobile Ads filter",
        "StevenBlack Unified hosts",
        "EasyList",
        "EasyPrivacy",
        "OISD",
        "HaGeZi",
        "1Hosts",
        "GoodbyeAds",
        "Dan Pollock",
        "uBlock filters",
        "Anudeep Youtube (Domains)",
        "Adblock YouTube Ads",
        "Spotify Ad Domains",
        "Twitch: Pure Viewing Experience",
    ];

    public static IReadOnlyList<FilterCatalogEntry> Recommended
    {
        get
        {
            var picks = new List<FilterCatalogEntry>();
            foreach (var term in Featured)
            {
                var match = All.FirstOrDefault(e =>
                    e.PrimaryUrl.Length > 0 &&
                    e.Name.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                    !picks.Any(p => p.Id == e.Id));
                if (match is not null) picks.Add(match);
            }
            return picks.Take(16).ToList();
        }
    }

    private static IReadOnlyList<FilterCatalogEntry> Load()
    {
        try
        {
            var assembly = typeof(FilterCatalog).Assembly;
            using var stream = assembly.GetManifestResourceStream(ResourceName);
            if (stream is null) return [];
            var entries = JsonSerializer.Deserialize<List<FilterCatalogEntry>>(stream, Options) ?? [];
            return entries.Where(e => !string.IsNullOrWhiteSpace(e.Name) && e.PrimaryUrl.Length > 0).ToList();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return [];
        }
    }
}
