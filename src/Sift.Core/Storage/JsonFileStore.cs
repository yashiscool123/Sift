using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sift.Core.Storage;

/// <summary>App data folder. Default: %LOCALAPPDATA%\Sift. Override with SIFT_DATA_DIR (used by tests).</summary>
public static class AppPaths
{
    public static string DataDirectory
    {
        get
        {
            var overrideDir = Environment.GetEnvironmentVariable("SIFT_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir)) return overrideDir;
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "Sift");
        }
    }

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string RulesFile => Path.Combine(DataDirectory, "rules.json");
    public static string EngineRulesFile => Path.Combine(DataDirectory, "engine-rules.txt");
    public static string VpnServersFile => Path.Combine(DataDirectory, "vpn-servers.json");
    public static string FirewallRulesFile => Path.Combine(DataDirectory, "firewall-rules.json");
    public static string HttpsFilteringFile => Path.Combine(DataDirectory, "https-filtering.json");
    public static string ProxyBackupFile => Path.Combine(DataDirectory, "proxy-backup.json");
    public static string HttpsCaFile => Path.Combine(DataDirectory, "https-ca.pfx");
    public static string QueryLogFile => Path.Combine(DataDirectory, "query-logs.jsonl");
    public static string DebugLogFile => Path.Combine(DataDirectory, "sift-debug.log");
    public static string ElementRulesFile => Path.Combine(DataDirectory, "element-rules.json");
}

public static class JsonFileStore
{
    private static readonly object SaveGate = new();
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>Load a JSON file. Returns fallback when the file is missing or cannot be parsed.</summary>
    public static T Load<T>(string path, Func<T> fallback)
    {
        try
        {
            if (!File.Exists(path)) return fallback();
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, Options) ?? fallback();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return fallback();
        }
    }

    /// <summary>Write atomically: write a temp file, then replace the target.</summary>
    public static void Save<T>(string path, T value)
    {
        lock (SaveGate)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
            File.Move(temp, path, overwrite: true);
        }
    }
}
