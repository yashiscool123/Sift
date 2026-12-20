using System.Net.Http.Headers;
using System.Text.Json;

namespace Sift.Core.Updates;

public sealed record UpdateRelease(
    string Tag,
    string Name,
    string PageUrl,
    string Version,
    string AssetName,
    bool IsPrerelease,
    string InstallerUrl = "",
    string Sha256 = "",
    string Channel = "");

public sealed record UpdateCheckResult(bool UpdateAvailable, string Message, UpdateRelease? Release);

/// <summary>Checks the Windows installer feed first, then falls back to public GitHub releases.</summary>
public static class UpdateCheckService
{
    public const string DefaultFeedUrl = "https://raw.githubusercontent.com/yashiscool123/Sift/main/windows-update.json";
    public const string ReleasesUrl = "https://api.github.com/repos/yashiscool123/Sift/releases?per_page=30";
    private static readonly HttpClient Client = CreateClient();

    public static IReadOnlyList<string> Channels { get; } = ["Stable", "Beta", "Nightly"];

    public static string FeedUrl
    {
        get
        {
            var overrideUrl = Environment.GetEnvironmentVariable("SIFT_UPDATE_FEED_URL");
            return string.IsNullOrWhiteSpace(overrideUrl) ? DefaultFeedUrl : overrideUrl.Trim();
        }
    }

    public static async Task<UpdateCheckResult> CheckAsync(string channel, Version current, CancellationToken ct = default)
    {
        var wanted = NormalizeChannel(channel);
        try
        {
            using var response = await Client.GetAsync(FeedUrl, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var feedJson = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var feed = ParseFeed(feedJson);
                if (feed.TryGetValue(wanted, out var feedRelease))
                    return EvaluateFeedRelease(feedRelease, wanted, current);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
        {
            // Feed unavailable or malformed: try the public GitHub releases API below.
        }

        try
        {
            using var response = await Client.GetAsync(ReleasesUrl, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(false, $"Update check failed: the server returned HTTP {(int)response.StatusCode}.", null);
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var releases = ParseReleases(json);
            return Evaluate(releases, wanted, current);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
        {
            return new UpdateCheckResult(false, "Update check failed: " + ex.Message, null);
        }
    }

    public static IReadOnlyDictionary<string, UpdateRelease> ParseFeed(string json)
    {
        var map = new Dictionary<string, UpdateRelease>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return map;

        if (root.TryGetProperty("channels", out var channels) && channels.ValueKind == JsonValueKind.Object)
        {
            foreach (var item in channels.EnumerateObject())
            {
                var channel = Channels.FirstOrDefault(c => string.Equals(c, item.Name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (channel is null || item.Value.ValueKind != JsonValueKind.Object) continue;
                var release = ParseFeedRelease(item.Value, channel);
                if (release is not null) map[channel] = release;
            }
            return map;
        }

        if (Text(root, "version").Length > 0)
        {
            var requested = Text(root, "channel");
            var channel = Channels.FirstOrDefault(c => string.Equals(c, requested.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Stable";
            var release = ParseFeedRelease(root, channel);
            if (release is not null) map[channel] = release;
        }
        return map;
    }

    public static UpdateCheckResult EvaluateFeed(string json, string channel, Version current)
    {
        var wanted = NormalizeChannel(channel);
        var feed = ParseFeed(json);
        if (!feed.TryGetValue(wanted, out var release))
            return new UpdateCheckResult(false, $"No {wanted.ToLowerInvariant()} release was found in the Windows update feed.", null);
        return EvaluateFeedRelease(release, wanted, current);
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
            var assetUrl = "";
            if (item.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var file in assets.EnumerateArray())
                {
                    var fileName = Text(file, "name");
                    if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                        fileName.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                    {
                        asset = fileName;
                        assetUrl = Text(file, "browser_download_url");
                        break;
                    }
                }
            }
            list.Add(new UpdateRelease(tag, name, page, VersionFromTag(tag), asset, prerelease, assetUrl));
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
            return BuildUpdateResult(latest.Release, current);
        return new UpdateCheckResult(false, $"Sift {current} is up to date for the {wanted.ToLowerInvariant()} channel.", windows[0]);
    }

    private static UpdateRelease? ParseFeedRelease(JsonElement item, string channel)
    {
        var version = Text(item, "version");
        var tag = Text(item, "tag");
        if (tag.Length == 0 && version.Length > 0)
            tag = (channel == "Stable" ? "v" : channel.ToLowerInvariant() + "-") + version;
        if (version.Length == 0) version = VersionFromTag(tag);
        if (version.Length == 0) return null;

        var installerUrl = Text(item, "installerUrl");
        var installerName = Text(item, "installerName");
        if (installerName.Length == 0 && Uri.TryCreate(installerUrl, UriKind.Absolute, out var uri))
            installerName = Uri.UnescapeDataString(uri.Segments[^1]);
        var name = Text(item, "name");
        if (name.Length == 0) name = "Sift " + version;
        var page = Text(item, "pageUrl");
        if (page.Length == 0) page = Text(item, "htmlUrl");
        return new UpdateRelease(
            tag, name, page, version, installerName, channel != "Stable", installerUrl, Text(item, "sha256"), channel);
    }

    private static UpdateCheckResult EvaluateFeedRelease(UpdateRelease release, string wanted, Version current)
    {
        if (release.AssetName.Length == 0 && release.InstallerUrl.Length == 0)
            return new UpdateCheckResult(false,
                $"The latest {wanted.ToLowerInvariant()} release ({release.Tag}) has no Windows installer file. Open the release page: {release.PageUrl}", null);
        var latest = TryVersion(release.Version);
        if (latest is null)
            return new UpdateCheckResult(false, "The Windows update feed has no readable version number for the " + wanted.ToLowerInvariant() + " channel.", null);
        if (latest > current)
            return BuildUpdateResult(release, current);
        return new UpdateCheckResult(false, $"Sift {current} is up to date for the {wanted.ToLowerInvariant()} channel.", release);
    }

    private static UpdateCheckResult BuildUpdateResult(UpdateRelease release, Version current)
    {
        var download = release.InstallerUrl.Length > 0 ? release.InstallerUrl : release.PageUrl;
        var checksum = release.Sha256.Length > 0 ? $" SHA256: {release.Sha256}" : "";
        return new UpdateCheckResult(true,
            $"Update {release.Tag} is available (this build is {current}). Download: {download}{checksum}", release);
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
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.2"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
