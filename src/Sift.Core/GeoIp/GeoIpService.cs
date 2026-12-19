using System.Net.Http.Headers;
using Sift.Core.Storage;

namespace Sift.Core.GeoIp;

public sealed record GeoIpStatus(bool Available, int RecordCount, long FileSizeBytes, DateTimeOffset? UpdatedUtc, string ActiveSource, string Attribution);

public sealed record GeoIpUpdateResult(bool Success, int RecordCount, string Message);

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

    public async Task<GeoIpUpdateResult> UpdateAsync(CancellationToken ct = default)
    {
        var tempCsv = _dbPath + ".download.csv";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(180));
            using var response = await Client.GetAsync(SourceUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new GeoIpUpdateResult(false, 0, $"GeoIP download failed: HTTP {(int)response.StatusCode}.");
            await using (var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false))
            await using (var output = File.Create(tempCsv))
            {
                await input.CopyToAsync(output, timeout.Token).ConfigureAwait(false);
            }
            GeoIpDatabase db;
            await using (var stream = File.OpenRead(tempCsv))
                db = GeoIpDatabase.ParseCsv(stream);
            if (db.Count < 100)
                return new GeoIpUpdateResult(false, 0, "GeoIP download was empty or invalid. The old database was kept.");
            db.Save(_dbPath);
            File.WriteAllText(_markerPath, "sapics\n" + SourceUrl + "\n");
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

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift", "0.1"));
        return client;
    }
}
