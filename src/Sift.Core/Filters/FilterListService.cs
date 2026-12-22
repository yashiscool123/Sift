using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Sift.Core.Engine;
using Sift.Core.Storage;

namespace Sift.Core.Filters;

public sealed record FilterUpdateProgress(string ListName, double? Percent, string Detail);

/// <summary>Downloads raw filter lists and compiles them into engine .trie and .bloom files.</summary>
public sealed class FilterListService
{
    private static readonly Regex CompileCountRegex = new(@"COMPILED rules=(\d+)", RegexOptions.Compiled);
    private static readonly HttpClient Client = CreateClient();
    private readonly string _dir;
    private readonly string _filtersDir;
    private readonly string _storePath;
    private readonly string? _enginePath;
    private readonly object _domainCacheLock = new();
    private readonly Dictionary<string, CachedDomains> _domainCache = new(StringComparer.OrdinalIgnoreCase);

    public FilterListService(string? rootDir = null, string? enginePath = null)
    {
        _dir = rootDir ?? AppPaths.DataDirectory;
        _filtersDir = Path.Combine(_dir, "filters");
        _storePath = Path.Combine(_dir, "filters.json");
        _enginePath = enginePath;
    }

    public static IReadOnlyList<RecommendedFilter> Recommended =>
        FilterCatalog.Recommended
            .Select(e => new RecommendedFilter(e.Id, e.Name, e.PrimaryUrl, e.Description, e.Category))
            .ToList();

    public List<FilterListInfo> Load() => JsonFileStore.Load(_storePath, () => new List<FilterListInfo>());

    /// <summary>Adds every shared catalog list that is not saved yet, without changing existing state.</summary>
    public int EnsureCatalogSeeded()
    {
        var lists = Load();
        var existingIds = new HashSet<string>(lists.Select(l => l.Id), StringComparer.OrdinalIgnoreCase);
        var existingUrls = new HashSet<string>(lists.Select(l => l.Url), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var entry in FilterCatalog.All)
        {
            var id = CatalogId(entry.Id);
            if (existingIds.Contains(id) || existingUrls.Contains(entry.PrimaryUrl)) continue;
            lists.Add(new FilterListInfo
            {
                Id = id,
                Name = entry.Name,
                Url = entry.PrimaryUrl,
                Description = entry.Description,
                Category = string.IsNullOrWhiteSpace(entry.Category) ? "Other" : entry.Category,
                Source = entry.Source,
                Enabled = false,
                IsBuiltIn = true,
            });
            existingIds.Add(id);
            existingUrls.Add(entry.PrimaryUrl);
            added++;
        }
        if (added > 0 || !File.Exists(_storePath)) Save(lists);
        return added;
    }

    private static string CatalogId(string raw)
    {
        var safe = new string(raw.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return safe.Length == 0 ? "filter" : safe;
    }

    public void Save(IEnumerable<FilterListInfo> lists) => JsonFileStore.Save(_storePath, lists.ToList());

    public string TriePath(string id) => Path.Combine(_filtersDir, SafeId(id) + ".trie");
    public string BloomPath(string id) => Path.Combine(_filtersDir, SafeId(id) + ".bloom");
    public string RawPath(string id) => Path.Combine(_filtersDir, SafeId(id) + ".raw.txt");

    public IReadOnlyList<(string Trie, string Bloom)> EnabledArtifacts(IEnumerable<FilterListInfo>? lists = null)
    {
        var result = new List<(string, string)>();
        foreach (var list in lists ?? Load())
        {
            if (!IsEnabledCompiled(list)) continue;
            result.Add((TriePath(list.Id), BloomPath(list.Id)));
        }
        return result;
    }

    public EnabledFilterDomains EnabledDomains(IEnumerable<FilterListInfo>? lists = null)
    {
        var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var listCount = 0;
        foreach (var list in lists ?? Load())
        {
            if (!IsEnabledCompiled(list)) continue;
            var rawPath = RawPath(list.Id);
            if (!File.Exists(rawPath)) continue;
            var parsed = LoadRawDomains(rawPath);
            if (parsed.Count == 0) continue;
            domains.UnionWith(parsed);
            listCount++;
        }
        return new EnabledFilterDomains(listCount, domains);
    }

    private bool IsEnabledCompiled(FilterListInfo list) =>
        list.Enabled &&
        !string.IsNullOrWhiteSpace(list.Id) &&
        list.RuleCount > 0 &&
        File.Exists(TriePath(list.Id)) &&
        File.Exists(BloomPath(list.Id));

    private HashSet<string> LoadRawDomains(string rawPath)
    {
        var info = new FileInfo(rawPath);
        lock (_domainCacheLock)
        {
            if (_domainCache.TryGetValue(rawPath, out var cached) &&
                cached.LastWriteUtc == info.LastWriteTimeUtc &&
                cached.Length == info.Length)
                return cached.Domains;
        }
        var parsed = FilterListDomainParser.ParseFile(rawPath);
        lock (_domainCacheLock)
        {
            _domainCache[rawPath] = new CachedDomains(info.LastWriteTimeUtc, info.Length, parsed);
        }
        return parsed;
    }

    public FilterListInfo CreateRecommended(RecommendedFilter recommended) => new()
    {
        Id = recommended.Id,
        Name = recommended.Name,
        Url = recommended.Url,
        Category = recommended.Category,
        Enabled = true,
        IsBuiltIn = true,
    };

    public FilterListInfo CreateCustom(string name, string url, string category = "Ad Blocking") => new()
    {
        Id = "custom-" + Guid.NewGuid().ToString("N")[..10],
        Name = string.IsNullOrWhiteSpace(name) ? DeriveName(url) : name.Trim(),
        Url = url.Trim(),
        Category = string.IsNullOrWhiteSpace(category) ? "Ad Blocking" : category.Trim(),
        Enabled = true,
        IsBuiltIn = false,
    };

    /// <summary>Downloads the list, compiles it, and swaps in the new artifacts only on success.</summary>
    public async Task<FilterListInfo> AddOrUpdateAsync(
        FilterListInfo info, CancellationToken ct = default, IProgress<FilterUpdateProgress>? progress = null)
    {
        if (!Uri.TryCreate(info.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            info.Error = "Enter a valid http:// or https:// filter list URL.";
            return info;
        }

        Directory.CreateDirectory(_filtersDir);
        var tempBase = Path.Combine(_filtersDir, "tmp-" + Guid.NewGuid().ToString("N"));
        var tempRaw = tempBase + ".txt";
        var tempTrie = tempBase + ".trie";
        var tempBloom = tempBase + ".bloom";
        try
        {
            progress?.Report(new FilterUpdateProgress(info.Name, null, "Starting download…"));
            await DownloadAsync(uri, tempRaw, info.Name, progress, ct).ConfigureAwait(false);
            progress?.Report(new FilterUpdateProgress(info.Name, null, "Compiling rules with the local engine…"));
            var compile = await CompileAsync(tempRaw, tempTrie, tempBloom, ct).ConfigureAwait(false);
            if (compile.Error is not null)
            {
                info.Error = compile.Error;
                return info;
            }
            File.Move(tempRaw, RawPath(info.Id), overwrite: true);
            File.Copy(tempTrie, TriePath(info.Id), overwrite: true);
            File.Copy(tempBloom, BloomPath(info.Id), overwrite: true);
            info.RuleCount = compile.RuleCount;
            info.LastUpdatedUtc = DateTimeOffset.UtcNow;
            info.Error = "";
            progress?.Report(new FilterUpdateProgress(info.Name, 100, $"Compiled {compile.RuleCount:N0} rules."));
            return info;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException or OperationCanceledException)
        {
            var message = "Filter update failed: " + ex.Message;
            if (ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.NotFound })
            {
                info.Enabled = false;
                info.RuleCount = 0;
                info.LastUpdatedUtc = null;
                Delete(info.Id);
                message += " The list was disabled.";
            }
            info.Error = message;
            return info;
        }
        finally
        {
            TryDelete(tempRaw);
            TryDelete(tempTrie);
            TryDelete(tempBloom);
            TryDelete(tempBase + ".css");
            TryDelete(tempBase + ".scriptlets");
            TryDelete(tempBase + ".modules.json");
            TryDelete(tempBase + ".ips");
        }
    }

    /// <summary>Downloads and compiles several lists in parallel while keeping each result isolated.</summary>
    public async Task<IReadOnlyList<FilterListInfo>> UpdateManyAsync(
        IEnumerable<FilterListInfo> lists,
        int maxParallel = 4,
        CancellationToken ct = default,
        IProgress<int>? progress = null)
    {
        var items = lists.ToList();
        var completed = 0;
        using var gate = new SemaphoreSlim(Math.Max(1, maxParallel));
        var tasks = items.Select(async info =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var result = await AddOrUpdateAsync(info, ct).ConfigureAwait(false);
                progress?.Report(Interlocked.Increment(ref completed));
                return result;
            }
            finally
            {
                gate.Release();
            }
        });
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>Compiles a raw filter file with the Go helper (sift-engine.exe -compile-input).</summary>
    public async Task<FilterCompileResult> CompileAsync(string rawPath, string triePath, string bloomPath, CancellationToken ct = default)
    {
        var engine = _enginePath ?? EngineProcessHost.FindEngine();
        if (engine is null || !File.Exists(engine))
            return new FilterCompileResult(0, "Filter compiler not found. Build native/sift-engine first.");

        var psi = new ProcessStartInfo(engine)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-compile-input");
        psi.ArgumentList.Add(rawPath);
        psi.ArgumentList.Add("-compile-trie");
        psi.ArgumentList.Add(triePath);
        psi.ArgumentList.Add("-compile-bloom");
        psi.ArgumentList.Add(bloomPath);

        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            return new FilterCompileResult(0, "Filter compiler could not start: " + ex.Message);
        }
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch (Exception) { /* best effort */ }
            return new FilterCompileResult(0, "Filter compile timed out.");
        }
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            var detail = stderr.Trim().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "unknown error";
            return new FilterCompileResult(0, "Filter compile failed: " + detail);
        }
        var match = CompileCountRegex.Match(stdout);
        return match.Success && int.TryParse(match.Groups[1].Value, out var count)
            ? new FilterCompileResult(count, null)
            : new FilterCompileResult(0, "Filter compiler returned an unexpected reply.");
    }

    public void Delete(string id)
    {
        TryDelete(TriePath(id));
        TryDelete(BloomPath(id));
        TryDelete(RawPath(id));
    }

    private static async Task DownloadAsync(
        Uri uri, string destination, string name, IProgress<FilterUpdateProgress>? progress, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"The server returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);
        var contentLength = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        await using var output = File.Create(destination);
        var buffer = new byte[81920];
        long total = 0;
        long lastMegabyte = 0;
        var lastBucket = -1;
        if (contentLength is > 0)
            progress?.Report(new FilterUpdateProgress(name, 0, $"Downloading… 0% (0 of {FormatSize(contentLength.Value)})"));
        int read;
        while ((read = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > 64L * 1024 * 1024) throw new IOException("The filter list is larger than 64 MB.");
            await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
            if (contentLength is > 0)
            {
                var percent = (int)Math.Min(100, total * 100 / contentLength.Value);
                var bucket = percent / 5;
                if (bucket != lastBucket)
                {
                    lastBucket = bucket;
                    progress?.Report(new FilterUpdateProgress(name, percent,
                        $"Downloading… {percent}% ({FormatSize(total)} of {FormatSize(contentLength.Value)})"));
                }
            }
            else if (total - lastMegabyte >= 1024L * 1024)
            {
                lastMegabyte = total;
                progress?.Report(new FilterUpdateProgress(name, null, $"Downloading… {FormatSize(total)} received"));
            }
        }
        if (total == 0) throw new IOException("The server sent an empty filter list.");
        if (contentLength is > 0)
            progress?.Report(new FilterUpdateProgress(name, 100, $"Downloaded {FormatSize(total)}."));
        else
            progress?.Report(new FilterUpdateProgress(name, 100, $"Downloaded {FormatSize(total)}."));
    }

    private static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024)
            return FormattableString.Invariant($"{bytes / (1024.0 * 1024.0):0.0} MB");
        if (bytes >= 1024)
            return FormattableString.Invariant($"{bytes / 1024.0:0.0} KB");
        return bytes + " bytes";
    }

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        return client;
    }

    private static string SafeId(string id)
    {
        var safe = new string(id.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return safe.Length == 0 ? "filter" : safe;
    }

    private static string DeriveName(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var last = uri.AbsolutePath.Split('/').LastOrDefault(p => p.Length > 0);
            return last is { Length: > 0 }
                ? Path.GetFileNameWithoutExtension(last).Replace('-', ' ').Replace('_', ' ')
                : uri.Host;
        }
        return "Custom filter";
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private sealed record CachedDomains(DateTime LastWriteUtc, long Length, HashSet<string> Domains);
}
