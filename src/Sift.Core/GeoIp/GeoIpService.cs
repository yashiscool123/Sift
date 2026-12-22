using System.Net.Http.Headers;
using Sift.Core.Storage;

namespace Sift.Core.GeoIp;

public sealed record GeoIpStatus(bool Available, int RecordCount, long FileSizeBytes, DateTimeOffset? UpdatedUtc, string ActiveSource, string Attribution);

public sealed record GeoIpUpdateResult(bool Success, int RecordCount, string Message);

public sealed record GeoIpUpdateProgress(string Stage, string Detail, double? Percent);

/// <summary>Downloads the IPv4 country CSV and caches a compact binary database.</summary>
public sealed class GeoIpService
{
    public const string SourceUrl = "https://github.com/sapics/ip-location-db/releases/download/latest/user-country-ipv4-num.csv";
    public const string SourceLicense = "PDDL 1.0";
    public const string SourceAttribution = "IP Geolocation by sapics/ip-location-db";
    private static readonly HttpClient Client = CreateClient();
    private readonly string _dbPath;
    private readonly string _markerPath;
    private GeoIpDatabase? _cached;
    private DateTime _cachedStamp;

    public GeoIpService(string? rootDir = null)
    {
        var dir = rootDir ?? AppPaths.DataDirectory;
        _dbPath = Path.Combine(dir, "geoip_ipv4.bin");
        _markerPath = Path.Combine(dir, "geoip_ipv4.source");
    }

    public event EventHandler? Changed;

    public string DatabasePath => _dbPath;

    public GeoIpStatus GetStatus()
    {
        var info = new FileInfo(_dbPath);
        if (!info.Exists || info.Length == 0) return new GeoIpStatus(false, 0, 0, null, "", SourceAttribution);
        var db = GetDatabase();
        return new GeoIpStatus(true, db?.Count ?? 0, info.Length, info.LastWriteTimeUtc, "sapics", SourceAttribution);
    }

    public GeoIpDatabase? GetDatabase()
    {
        var stamp = File.Exists(_dbPath) ? File.GetLastWriteTimeUtc(_dbPath) : DateTime.MinValue;
        if (_cached is not null && _cachedStamp == stamp) return _cached;
        _cached = GeoIpDatabase.TryLoad(_dbPath);
        _cachedStamp = stamp;
        return _cached;
    }

    public string? Lookup(string ip) => GetDatabase()?.Lookup(ip);

    public async Task<GeoIpUpdateResult> UpdateAsync(
        CancellationToken ct = default, IProgress<GeoIpUpdateProgress>? progress = null)
    {
        var tempCsv = _dbPath + ".download.csv";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(180));
            progress?.Report(new GeoIpUpdateProgress("download", "Connecting to sapics/ip-location-db…", null));
            using var response = await Client.GetAsync(SourceUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new GeoIpUpdateResult(false, 0, $"GeoIP download failed: HTTP {(int)response.StatusCode}.");
            var contentLength = response.Content.Headers.ContentLength;
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using (var output = File.Create(tempCsv))
            {
                var buffer = new byte[81920];
                long total = 0;
                long lastMegabyte = 0;
                var lastBucket = -1;
                int read;
                while ((read = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > 256L * 1024 * 1024)
                        return new GeoIpUpdateResult(false, 0, "GeoIP download was larger than 256 MB. The old database was kept.");
                    await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                    if (contentLength is > 0)
                    {
                        var percent = (int)Math.Min(100, total * 100 / contentLength.Value);
                        var bucket = percent / 5;
                        if (bucket != lastBucket)
                        {
                            lastBucket = bucket;
                            progress?.Report(new GeoIpUpdateProgress("download",
                                $"Downloading GeoIP database… {percent}% ({FormatSize(total)} of {FormatSize(contentLength.Value)})", percent));
                        }
                    }
                    else if (total - lastMegabyte >= 1024L * 1024)
                    {
                        lastMegabyte = total;
                        progress?.Report(new GeoIpUpdateProgress("download", $"Downloading GeoIP database… {FormatSize(total)} received", null));
                    }
                }
                if (contentLength is > 0)
                    progress?.Report(new GeoIpUpdateProgress("download", $"Downloaded {FormatSize(total)}.", 100));
            }
            progress?.Report(new GeoIpUpdateProgress("processing", "Converting the downloaded CSV into the local database…", null));
            var db = await Task.Run(() =>
            {
                using var stream = File.OpenRead(tempCsv);
                return GeoIpDatabase.ParseCsv(stream);
            }, timeout.Token).ConfigureAwait(false);
            if (db.Count < 100)
                return new GeoIpUpdateResult(false, 0, "GeoIP download was empty or invalid. The old database was kept.");
            progress?.Report(new GeoIpUpdateProgress("processing", "Saving the local GeoIP database…", null));
            await Task.Run(() =>
            {
                db.Save(_dbPath);
                File.WriteAllText(_markerPath, "sapics\n" + SourceUrl + "\n");
            }, timeout.Token).ConfigureAwait(false);
            _cached = null;
            Changed?.Invoke(this, EventArgs.Empty);
            return new GeoIpUpdateResult(true, db.Count, $"GeoIP database updated: {db.Count:N0} IPv4 ranges.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException or OperationCanceledException)
        {
            return new GeoIpUpdateResult(false, 0, "GeoIP download failed: " + ex.Message);
        }
        finally
        {
            try { if (File.Exists(tempCsv)) File.Delete(tempCsv); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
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
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        return client;
    }
}
