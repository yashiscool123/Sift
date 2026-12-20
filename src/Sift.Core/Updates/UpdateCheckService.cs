using System.Net.Http.Headers;
using System.Text.Json;

namespace Sift.Core.Updates;

public sealed record UpdateRelease(string Tag, string Name, string PageUrl, string Version, string AssetName, bool IsPrerelease);

public sealed record UpdateCheckResult(bool UpdateAvailable, string Message, UpdateRelease? Release);

/// <summary>Checks public GitHub releases for a Windows installer asset in the selected channel.</summary>
public static class UpdateCheckService
{
    public const string ReleasesUrl = "https://api.github.com/repos/pass-with-high-score/blockads-android/releases?per_page=30";
    private static readonly HttpClient Client = CreateClient();

    public static IReadOnlyList<string> Channels { get; } = ["Stable", "Beta", "Nightly"];

    public static async Task<UpdateCheckResult> CheckAsync(string channel, Version current, CancellationToken ct = default)
    {
        try
        {
            using var response = await Client.GetAsync(ReleasesUrl, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(false, $"Update check failed: the server returned HTTP {(int)response.StatusCode}.", null);
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var releases = ParseReleases(json);
            return Evaluate(releases, channel, current);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
        {
            return new UpdateCheckResult(false, "Update check failed: " + ex.Message, null);
        }
    }

    public static IReadOnlyList<UpdateRelease> ParseReleases(string json)
    {
        var list = new List<UpdateRelease>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var tag = Text(item, "tag_name");
            var name = Text(item, "name");
            var page = Text(item, "html_url");
            var prerelease = item.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True;
            var asset = "";
            if (item.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var file in assets.EnumerateArray())
                {
                    var fileName = Text(file, "name");
                    if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                        fileName.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                    {
                        asset = fileName;
                        break;
                    }
                }
            }
            list.Add(new UpdateRelease(tag, name, page, VersionFromTag(tag), asset, prerelease));
        }
        return list;
    }

    public static UpdateCheckResult Evaluate(IReadOnlyList<UpdateRelease> releases, string channel, Version current)
    {
        var wanted = NormalizeChannel(channel);
        var matching = releases.Where(r => MatchesChannel(r, wanted)).ToList();
        if (matching.Count == 0)
            return new UpdateCheckResult(false, $"No {wanted.ToLowerInvariant()} release was found.", null);

        var windows = matching.Where(r => r.AssetName.Length > 0).ToList();
        if (windows.Count == 0)
        {
            var first = matching[0];
            return new UpdateCheckResult(false,
                $"The latest {wanted.ToLowerInvariant()} release ({first.Tag}) has no Windows installer file. Open the release page: {first.PageUrl}", null);
        }

        var latest = windows
            .Select(r => (Release: r, Version: TryVersion(r.Version)))
            .Where(x => x.Version is not null)
            .OrderByDescending(x => x.Version)
            .FirstOrDefault();
        if (latest.Release is null)
            return new UpdateCheckResult(false, "No Windows release with a readable version number was found.", null);

        if (latest.Version! > current)
            return new UpdateCheckResult(true,
                $"Update {latest.Release.Tag} is available (this build is {current}). Download: {latest.Release.PageUrl}", latest.Release);
        return new UpdateCheckResult(false, $"Sift {current} is up to date for the {wanted.ToLowerInvariant()} channel.", windows[0]);
    }

    private static bool MatchesChannel(UpdateRelease release, string channel)
    {
        var tag = release.Tag.ToLowerInvariant();
        var prerelease = tag.Contains("beta") || tag.Contains("pre") || tag.Contains("rc") || tag.Contains("alpha") || release.IsPrerelease;
        var nightly = tag.Contains("nightly");
        return channel switch
        {
            "Nightly" => nightly,
            "Beta" => prerelease && !nightly,
            _ => !prerelease && !nightly,
        };
    }

    private static string NormalizeChannel(string channel) =>
        Channels.FirstOrDefault(c => string.Equals(c, channel?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Stable";

    private static string Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static string VersionFromTag(string tag)
    {
        var match = System.Text.RegularExpressions.Regex.Match(tag ?? "", @"\d+(\.\d+)+");
        return match.Success ? match.Value : "";
    }

    private static Version? TryVersion(string text) => Version.TryParse(text, out var version) ? version : null;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
