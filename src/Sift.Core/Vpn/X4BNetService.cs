using System.Globalization;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Sift.Core.Storage;

namespace Sift.Core.Vpn;

public sealed record X4BNetFetchResult(int RangeCount, string? Error);

/// <summary>Parses IPv4 CIDR ranges from the X4BNet/lists_vpn repository.</summary>
public static class X4BNetParser
{
    public const string RepoUrl = "https://github.com/X4BNet/lists_vpn";
    public const string VpnIpv4Url = "https://raw.githubusercontent.com/X4BNet/lists_vpn/main/output/vpn/ipv4.txt";
    public const string DatacenterIpv4Url = "https://raw.githubusercontent.com/X4BNet/lists_vpn/main/output/datacenter/ipv4.txt";
    public const string LegacyIpv4Url = "https://raw.githubusercontent.com/X4BNet/lists_vpn/main/ipv4.txt";

    private static readonly Regex CidrRegex = new(@"^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})/(\d{1,2})$", RegexOptions.Compiled);

    public static IReadOnlyList<string> Parse(string text)
    {
        var ranges = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Split('#', 2)[0].Split(';', 2)[0].Trim();
            if (line.Length == 0 || !IsValid(line) || !seen.Add(line)) continue;
            ranges.Add(line);
        }
        return ranges;
    }

    public static bool IsValid(string value)
    {
        var match = CidrRegex.Match(value.Trim());
        if (!match.Success) return false;
        for (var i = 1; i <= 4; i++)
        {
            if (!int.TryParse(match.Groups[i].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var octet) ||
                octet is < 0 or > 255) return false;
        }
        return int.TryParse(match.Groups[5].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var prefix) &&
               prefix is >= 0 and <= 32;
    }
}

/// <summary>Downloads X4BNet VPN/datacenter IPv4 ranges and stores them for local use.</summary>
public sealed class X4BNetService
{
    public const string FileName = "x4bnet-vpn-ranges.txt";
    private static readonly HttpClient Client = CreateClient();
    private readonly string _outputPath;

    public X4BNetService(string? outputPath = null) =>
        _outputPath = outputPath ?? Path.Combine(AppPaths.DataDirectory, FileName);

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.3"));
        return client;
    }

    public async Task<X4BNetFetchResult> FetchAndSaveAsync(CancellationToken ct = default)
    {
        var ranges = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        await TryFetchAsync("vpn", [X4BNetParser.VpnIpv4Url], ranges, seen, errors, ct).ConfigureAwait(false);
        await TryFetchAsync("datacenter", [X4BNetParser.DatacenterIpv4Url, X4BNetParser.LegacyIpv4Url], ranges, seen, errors, ct).ConfigureAwait(false);
        if (ranges.Count == 0)
            return new X4BNetFetchResult(0, "Could not download X4BNet ranges: " + string.Join("; ", errors));
        try
        {
            var dir = Path.GetDirectoryName(_outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            await File.WriteAllLinesAsync(_outputPath, ranges, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return new X4BNetFetchResult(0, "Could not save X4BNet ranges: " + ex.Message);
        }
        return new X4BNetFetchResult(ranges.Count, errors.Count == 0 ? null : string.Join("; ", errors));
    }

    private static async Task TryFetchAsync(
        string label,
        string[] urls,
        List<string> ranges,
        HashSet<string> seen,
        List<string> errors,
        CancellationToken ct)
    {
        string? lastError = null;
        foreach (var url in urls)
        {
            try
            {
                var text = await Client.GetStringAsync(url, ct).ConfigureAwait(false);
                var parsed = X4BNetParser.Parse(text);
                if (parsed.Count == 0)
                {
                    lastError = $"{url}: no valid IPv4 ranges";
                    continue;
                }
                foreach (var range in parsed)
                {
                    if (seen.Add(range)) ranges.Add(range);
                }
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                lastError = $"{url}: {ex.Message}";
                if (ex is OperationCanceledException && ct.IsCancellationRequested) throw;
            }
        }
        errors.Add($"{label}: {lastError ?? "failed"}");
    }
}
