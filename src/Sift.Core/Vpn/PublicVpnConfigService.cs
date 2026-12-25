using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

public sealed record PublicVpnConfigFile(string Name, string DownloadUrl);

public sealed record PublicVpnConfigProgress(string Stage, int Done, int Total);

public sealed record PublicVpnConfigFetchResult(
    IReadOnlyList<VpnServer> Servers,
    string? Error,
    int SourcesOk,
    int SourcesFailed,
    int UnreachableCount = 0);

/// <summary>Parses public .ovpn and WireGuard .conf text into VPN database entries.</summary>
public static partial class PublicVpnConfigParser
{
    public const int MaxConfigChars = 512 * 1024;

    [GeneratedRegex(@"(?im)^\s*remote\s+(\S+)(?:\s+(\d+))?")]
    private static partial Regex RemotePattern();

    [GeneratedRegex(@"(?m)^\s*Endpoint\s*=\s*(\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex WireGuardEndpointPattern();

    [GeneratedRegex(@"(?im)^\s*PrivateKey\s*=")]
    private static partial Regex WireGuardPrivateKeyPattern();

    [GeneratedRegex(@"_([A-Za-z]{2})(?:\.[^.]+)?$")]
    private static partial Regex CountrySuffixPattern();

    public static IReadOnlyList<string> ParseGitHubTreePaths(string json)
    {
        var paths = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("tree", out var tree) || tree.ValueKind != JsonValueKind.Array)
                return paths;
            foreach (var item in tree.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var path = item.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
                var type = item.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
                if (type == "blob" && path.EndsWith(".ovpn", StringComparison.OrdinalIgnoreCase)) paths.Add(path);
            }
        }
        catch (JsonException)
        {
            // Malformed tree: return what was read so far.
        }
        return paths;
    }

    public static IReadOnlyList<PublicVpnConfigFile> ParseGitHubContents(string json)
    {
        var files = new List<PublicVpnConfigFile>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return files;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var name = item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
                var url = item.TryGetProperty("download_url", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() ?? "" : "";
                if (name.Length > 0 && url.Length > 0) files.Add(new PublicVpnConfigFile(name, url));
            }
        }
        catch (JsonException)
        {
            // Malformed listing: return what was read so far.
        }
        return files;
    }

    public static VpnServer? ParseOpenVpn(string text, string profileName, string source, string fileName = "")
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxConfigChars) return null;
        var remote = RemotePattern().Match(text);
        if (!remote.Success) return null;
        var host = remote.Groups[1].Value.Trim();
        if (host.Length == 0) return null;
        var port = 1194;
        if (remote.Groups[2].Success)
        {
            if (!int.TryParse(remote.Groups[2].Value, out port) || port < 1 || port > 65535) return null;
        }
        var file = fileName.Length > 0 ? fileName : profileName;
        var name = CleanName(Path.GetFileNameWithoutExtension(file));
        if (name.Length == 0) name = CleanName(profileName);
        if (name.Length == 0) name = "Public OpenVPN";
        var country = CountrySuffixPattern().Match(file) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : "";
        return new VpnServer
        {
            Id = "public-ovpn-" + Slug(source + "-" + file),
            ProfileName = name,
            CountryLong = "Public list",
            CountryShort = country,
            HostName = host,
            IP = host,
            Operator = source,
            SupportsOpenVpn = true,
            HasOpenVpnConfig = true,
            OpenVpnConfig = text,
            OpenVpnRemote = host,
            OpenVpnPort = port,
            IsPublicConfig = true,
            IsOnline = true,
            ScanNote = "Imported public .ovpn from " + source,
            Message = "Public .ovpn from " + source + ". Traffic is shared with this VPN server when connected.",
        };
    }

    public static VpnServer? ParseWireGuard(string text, string profileName, string source, string fileName = "")
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxConfigChars) return null;
        if (!text.Contains("[Interface]", StringComparison.OrdinalIgnoreCase)) return null;
        if (!text.Contains("[Peer]", StringComparison.OrdinalIgnoreCase)) return null;
        if (!WireGuardPrivateKeyPattern().IsMatch(text)) return null;
        var endpoint = WireGuardEndpointPattern().Match(text);
        if (!endpoint.Success) return null;
        var (host, port) = SplitEndpoint(endpoint.Groups[1].Value);
        if (host.Length == 0) return null;
        var file = fileName.Length > 0 ? fileName : profileName;
        var name = CleanName(Path.GetFileNameWithoutExtension(file));
        if (name.Length == 0) name = CleanName(profileName);
        if (name.Length == 0) name = "Public WireGuard";
        return new VpnServer
        {
            Id = "public-wg-" + Slug(source + "-" + file),
            ProfileName = name,
            CountryLong = "Public list",
            CountryShort = "",
            HostName = port <= 0 ? host : host.Contains(':') ? $"[{host}]:{port}" : $"{host}:{port}",
            IP = host,
            Operator = source,
            SupportsWireGuard = true,
            WireGuardConfig = text,
            IsPublicConfig = true,
            IsOnline = true,
            ScanNote = "Imported public .conf from " + source,
            Message = "Public WireGuard .conf from " + source + ". Traffic is shared with this VPN server when connected.",
        };
    }

    private static (string Host, int Port) SplitEndpoint(string value)
    {
        var endpoint = value.Trim();
        if (endpoint.StartsWith('['))
        {
            var close = endpoint.IndexOf(']');
            if (close <= 1) return ("", 0);
            var host = endpoint[1..close];
            var port = close + 1 < endpoint.Length && endpoint[close + 1] == ':' &&
                       int.TryParse(endpoint[(close + 2)..], out var p) ? p : 0;
            return (host, port);
        }
        var colon = endpoint.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(endpoint[(colon + 1)..], out var portValue) || portValue < 1 || portValue > 65535)
            return (endpoint, 0);
        return (endpoint[..colon], portValue);
    }

    private static string CleanName(string value)
    {
        var cleaned = new string(value.Trim().Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' ? c : '-').ToArray());
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return cleaned.Length > 60 ? cleaned[..60].Trim() : cleaned;
    }

    private static string Slug(string value)
    {
        var chars = value.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        return Regex.Replace(new string(chars), "-+", "-").Trim('-');
    }
}

/// <summary>Downloads public .ovpn files from the verified 9xN/auto-ovpn list.</summary>
public sealed class PublicVpnConfigService
{
    public const string AutoOvpnContentsUrl = "https://api.github.com/repos/9xN/auto-ovpn/contents/configs";
    public const string AutoOvpnSource = "9xN/auto-ovpn";
    public const string FetchOvpnTreeUrl = "https://api.github.com/repos/onfarooq0008-eng/FetchOvpn/git/trees/main?recursive=1";
    public const string FetchOvpnRawBase = "https://raw.githubusercontent.com/onfarooq0008-eng/FetchOvpn/main/";
    public const string FetchOvpnSource = "onfarooq0008-eng/FetchOvpn";
    public const int MaxOpenVpnFiles = 30;

    private static readonly HttpClient Client = CreateClient();

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.2"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<PublicVpnConfigFetchResult> FetchAsync(
        CancellationToken ct = default, IProgress<PublicVpnConfigProgress>? progress = null)
    {
        var servers = new List<VpnServer>();
        var errors = new List<string>();
        var ok = 0;
        var sourceTotal = 0;

        progress?.Report(new PublicVpnConfigProgress("listing", 0, 1));
        sourceTotal++;
        var openVpn = await FetchAutoOvpnAsync(ct, progress).ConfigureAwait(false);
        if (openVpn.Servers.Count > 0)
        {
            servers.AddRange(openVpn.Servers);
            ok++;
        }
        if (openVpn.Error is not null) errors.Add(openVpn.Error);

        sourceTotal++;
        var fetchOvpn = await FetchFetchOvpnAsync(ct, progress).ConfigureAwait(false);
        if (fetchOvpn.Servers.Count > 0)
        {
            servers.AddRange(fetchOvpn.Servers);
            ok++;
        }
        if (fetchOvpn.Error is not null) errors.Add(fetchOvpn.Error);

        var reachable = new List<VpnServer>();
        var unreachable = 0;
        if (servers.Count > 0)
        {
            var totalProbe = servers.Count;
            var probeDone = 0;
            progress?.Report(new PublicVpnConfigProgress("probe", 0, totalProbe));
            using var gate = new SemaphoreSlim(8);
            var probed = await Task.WhenAll(servers.Select(async server =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    return await VpnServerScanner.ProbePublicConfigAsync(server, 3000, ct).ConfigureAwait(false);
                }
                finally
                {
                    gate.Release();
                    progress?.Report(new PublicVpnConfigProgress("probe", Interlocked.Increment(ref probeDone), totalProbe));
                }
            })).ConfigureAwait(false);
            foreach (var server in probed)
            {
                if (server.IsOnline == true) reachable.Add(server);
                else unreachable++;
            }
        }

        var failed = Math.Max(0, sourceTotal - ok);
        var error = reachable.Count == 0
            ? (errors.Count > 0
                ? "Could not import public VPN configs: " + string.Join("; ", errors)
                : unreachable > 0
                    ? "All downloaded public VPN configs were unreachable."
                    : "No public VPN configs were found.")
            : null;
        return new PublicVpnConfigFetchResult(reachable, error, ok, failed, unreachable);
    }

    private static async Task<(List<VpnServer> Servers, string? Error)> FetchFetchOvpnAsync(
        CancellationToken ct, IProgress<PublicVpnConfigProgress>? progress)
    {
        var servers = new List<VpnServer>();
        try
        {
            var tree = await Client.GetStringAsync(FetchOvpnTreeUrl, ct).ConfigureAwait(false);
            var paths = PublicVpnConfigParser.ParseGitHubTreePaths(tree)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Take(MaxOpenVpnFiles)
                .ToList();
            if (paths.Count == 0) return ([], FetchOvpnSource + ": no .ovpn files listed.");
            var downloaded = new VpnServer?[paths.Count];
            var done = 0;
            using var gate = new SemaphoreSlim(4);
            progress?.Report(new PublicVpnConfigProgress("download", 0, paths.Count));
            await Task.WhenAll(paths.Select(async (path, index) =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    if (ct.IsCancellationRequested) return;
                    var encoded = string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
                    var text = await Client.GetStringAsync(FetchOvpnRawBase + encoded, ct).ConfigureAwait(false);
                    var name = Path.GetFileName(path);
                    downloaded[index] = PublicVpnConfigParser.ParseOpenVpn(text, name, FetchOvpnSource, name);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
                {
                    // Skip one bad file and keep importing the rest.
                }
                finally
                {
                    gate.Release();
                    progress?.Report(new PublicVpnConfigProgress("download", Interlocked.Increment(ref done), paths.Count));
                }
            })).ConfigureAwait(false);
            servers.AddRange(downloaded.Where(s => s is not null).Select(s => s!));
            return servers.Count > 0
                ? (servers, null)
                : ([], FetchOvpnSource + ": downloaded files had no usable .ovpn content.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return ([], FetchOvpnSource + ": " + ex.Message);
        }
    }

    private static async Task<(List<VpnServer> Servers, string? Error)> FetchAutoOvpnAsync(
        CancellationToken ct, IProgress<PublicVpnConfigProgress>? progress)
    {
        var servers = new List<VpnServer>();
        try
        {
            var listing = await Client.GetStringAsync(AutoOvpnContentsUrl, ct).ConfigureAwait(false);
            var files = PublicVpnConfigParser.ParseGitHubContents(listing)
                .Where(f => f.Name.EndsWith(".ovpn", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Take(MaxOpenVpnFiles)
                .ToList();
            if (files.Count == 0) return ([], AutoOvpnSource + ": no .ovpn files listed.");
            var downloaded = new VpnServer?[files.Count];
            var done = 0;
            using var gate = new SemaphoreSlim(4);
            progress?.Report(new PublicVpnConfigProgress("download", 0, files.Count));
            await Task.WhenAll(files.Select(async (file, index) =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    if (ct.IsCancellationRequested) return;
                    var text = await Client.GetStringAsync(file.DownloadUrl, ct).ConfigureAwait(false);
                    downloaded[index] = PublicVpnConfigParser.ParseOpenVpn(text, file.Name, AutoOvpnSource, file.Name);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
                {
                    // Skip one bad file and keep importing the rest.
                }
                finally
                {
                    gate.Release();
                    progress?.Report(new PublicVpnConfigProgress("download", Interlocked.Increment(ref done), files.Count));
                }
            })).ConfigureAwait(false);
            servers.AddRange(downloaded.Where(s => s is not null).Select(s => s!));
            return servers.Count > 0
                ? (servers, null)
                : ([], AutoOvpnSource + ": downloaded files had no usable .ovpn content.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return ([], AutoOvpnSource + ": " + ex.Message);
        }
    }

}
