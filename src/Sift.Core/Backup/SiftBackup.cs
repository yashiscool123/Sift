using System.Text.Json;
using System.Text.Json.Serialization;
using Sift.Core.Filters;
using Sift.Core.Models;
using Sift.Core.SystemIntegration;

namespace Sift.Core.Backup;

/// <summary>Settings and data saved by Export and restored by Import.</summary>
public sealed class SiftBackup
{
    public int Version { get; set; } = 2;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public AppSettings Settings { get; set; } = new();
    public List<DomainRule> Rules { get; set; } = [];
    public List<FirewallRule> FirewallRules { get; set; } = [];
    public List<FilterListInfo> FilterLists { get; set; } = [];
    public List<VpnServerBackup> VpnServers { get; set; } = [];
}

/// <summary>Cross-platform VPN server entry shared with Android backups.</summary>
public sealed class VpnServerBackup
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 443;
    public string Protocol { get; set; } = "socks5";
    public string Country { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public string UsernameEnc { get; set; } = "";
    public string PasswordEnc { get; set; } = "";
    public string OpenVpnConfig { get; set; } = "";
    public string WireGuardConfig { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed record BackupImportResult(SiftBackup? Backup, string? Error);

/// <summary>Serializes, encrypts and parses Sift backups. Throws nothing to callers.</summary>
public static class SiftBackupService
{
    private static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static readonly JsonSerializerOptions Lenient = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly string[] KeepLocal =
    [
        nameof(AppSettings.OnboardingCompleted),
        nameof(AppSettings.OnboardingCrashReportsChoice),
        nameof(AppSettings.WindowWidth),
        nameof(AppSettings.WindowHeight),
        nameof(AppSettings.WindowLeft),
        nameof(AppSettings.WindowTop),
        nameof(AppSettings.WindowMaximized),
    ];

    public static bool IsEncrypted(string payload) => BackupCrypto.IsEncrypted(payload);

    public static string Serialize(SiftBackup backup, string? passphrase = null)
    {
        var json = JsonSerializer.Serialize(backup, Pretty);
        return string.IsNullOrWhiteSpace(passphrase) ? json : BackupCrypto.Encrypt(json, passphrase);
    }

    /// <summary>Reads a backup file. Returns an error message when the file or passphrase is not valid.</summary>
    public static BackupImportResult Parse(string payload, string? passphrase = null)
    {
        if (string.IsNullOrWhiteSpace(payload)) return new BackupImportResult(null, "The backup file is empty.");
        try
        {
            var json = payload.TrimStart('\uFEFF').Trim();
            if (BackupCrypto.IsEncrypted(json))
            {
                if (string.IsNullOrWhiteSpace(passphrase))
                    return new BackupImportResult(null, "This backup is encrypted. Enter its passphrase.");
                json = BackupCrypto.Decrypt(json, passphrase);
            }
            var backup = JsonSerializer.Deserialize<SiftBackup>(json, Lenient);
            if (backup is null) return new BackupImportResult(null, "The backup file is not a Sift backup.");
            backup.Settings ??= new AppSettings();
            backup.Rules ??= [];
            backup.FirewallRules ??= [];
            backup.FilterLists ??= [];
            backup.VpnServers ??= [];
            return new BackupImportResult(backup, null);
        }
        catch (InvalidOperationException ex)
        {
            return new BackupImportResult(null, ex.Message);
        }
        catch (JsonException)
        {
            return new BackupImportResult(null, "The backup file is not valid JSON.");
        }
    }

    /// <summary>Copies restored settings into the live settings object, keeping device-only fields.</summary>
    public static void ApplySettings(AppSettings target, AppSettings source)
    {
        foreach (var property in typeof(AppSettings).GetProperties())
        {
            if (!property.CanWrite || KeepLocal.Contains(property.Name)) continue;
            property.SetValue(target, property.GetValue(source));
        }
    }
}
