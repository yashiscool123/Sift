using Sift.Core.Backup;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.Logs;
using Sift.Core.Models;
using Sift.Core.Rules;
using Sift.Core.SystemIntegration;
using Sift.Core.TrustedNetworks;
using Sift.Core.Updates;

namespace Sift.Core.Tests;

public class RemainderFeatureTests
{
    private static QueryRecord Rec(string domain, bool blocked, long ms = 12, string ip = "", int qtype = 1, string blockedBy = "custom_block") =>
        new(new DateTimeOffset(2026, 12, 20, 10, 30, 0, TimeSpan.Zero), domain, blocked, qtype, ms, ip, blockedBy);

    [Fact]
    public void Backup_Plain_RoundTripsSettingsRulesAndLists()
    {
        var backup = new SiftBackup
        {
            Settings = new AppSettings { ThemeMode = ThemeMode.Dark, TrustedSsids = ["HomeWiFi"], UpdateChannel = "Beta" },
            Rules = [new DomainRule { List = RuleListKind.Blocklist, Type = "HOST-SUFFIX", Param = "ads.test", Policy = "REJECT" }],
            FirewallRules = [new FirewallRule { Id = "fw1", Kind = FirewallActions.App, Name = "Test", ProgramPath = @"C:\x.exe" }],
            FilterLists = [new FilterListInfo { Id = "stevenblack", Name = "StevenBlack", Url = "https://example.test/hosts", Starred = true }],
        };

        var payload = SiftBackupService.Serialize(backup);
        Assert.False(SiftBackupService.IsEncrypted(payload));
        var parsed = SiftBackupService.Parse(payload);
        Assert.Null(parsed.Error);
        Assert.NotNull(parsed.Backup);
        Assert.Equal(ThemeMode.Dark, parsed.Backup!.Settings.ThemeMode);
        Assert.Equal(["HomeWiFi"], parsed.Backup.Settings.TrustedSsids);
        Assert.Equal("ads.test", Assert.Single(parsed.Backup.Rules).Param);
        Assert.Single(parsed.Backup.FirewallRules);
        Assert.True(Assert.Single(parsed.Backup.FilterLists).Starred);
    }

    [Fact]
    public void Backup_Encrypted_NeedsCorrectPassphrase()
    {
        var backup = new SiftBackup { Settings = new AppSettings { UpdateChannel = "Nightly" } };
        var payload = SiftBackupService.Serialize(backup, "secret-pass");
        Assert.True(SiftBackupService.IsEncrypted(payload));
        Assert.StartsWith(BackupCrypto.MagicPrefix, payload);

        var missing = SiftBackupService.Parse(payload);
        Assert.Null(missing.Backup);
        Assert.Contains("passphrase", missing.Error, StringComparison.OrdinalIgnoreCase);

        var wrong = SiftBackupService.Parse(payload, "wrong-pass");
        Assert.Null(wrong.Backup);
        Assert.NotNull(wrong.Error);

        var ok = SiftBackupService.Parse(payload, "secret-pass");
        Assert.NotNull(ok.Backup);
        Assert.Equal("Nightly", ok.Backup!.Settings.UpdateChannel);
    }

    [Fact]
    public void Backup_InvalidJson_ReturnsError()
    {
        var result = SiftBackupService.Parse("{ not json");
        Assert.Null(result.Backup);
        Assert.NotNull(result.Error);
        Assert.Null(SiftBackupService.Parse("").Backup);
    }

    [Fact]
    public void Backup_ApplySettings_KeepsDeviceFields()
    {
        var target = new AppSettings { OnboardingCompleted = true, WindowWidth = 1400, ThemeMode = ThemeMode.Light };
        var source = new AppSettings { OnboardingCompleted = false, WindowWidth = 800, ThemeMode = ThemeMode.Oled, SafeSearch = true };
        SiftBackupService.ApplySettings(target, source);
        Assert.True(target.OnboardingCompleted);
        Assert.Equal(1400, target.WindowWidth);
        Assert.Equal(ThemeMode.Oled, target.ThemeMode);
        Assert.True(target.SafeSearch);
    }

    [Fact]
    public void LogExport_ProducesCsvWithHeadersAndEscaping()
    {
        var csv = LogExportService.ToCsv(
            [Rec("ads.test", true), Rec("ok.test", false, ip: "93.184.216.34", qtype: 28)],
            _ => "US");
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
        Assert.Equal("Time,Domain,Status,Block Reason,App,Package Name,Query Type,Response Time (ms),Resolved IP,Country", lines[0]);
        Assert.Contains("ads.test,Blocked,Custom rule", lines[1]);
        Assert.Contains("AAAA,12,93.184.216.34,US", lines[2]);
        Assert.Equal("'=cmd", LogExportService.EscapeCsv("=cmd"));
        Assert.Equal("\"a,b\"", LogExportService.EscapeCsv("a,b"));
        Assert.Equal("\"a\"\"b\"", LogExportService.EscapeCsv("a\"b"));
    }

    [Fact]
    public void RulePresets_UseOnlyExecutableRuleTypes()
    {
        Assert.NotEmpty(RulePresets.All);
        foreach (var preset in RulePresets.All)
        {
            Assert.Equal(RuleListKind.Blocklist, preset.List);
            foreach (var rule in preset.Rules)
            {
                Assert.Contains(rule.Type, new[] { "HOST", "HOST-SUFFIX" });
                Assert.Equal("REJECT", rule.Policy);
                var validation = DomainRuleValidator.Validate(rule.Type, rule.Param, rule.Policy);
                Assert.True(validation.IsValid, $"{rule.Type},{rule.Param}: {validation.Error}");
            }
        }
        Assert.NotEmpty(RuleGuideDocs.All);
    }

    [Fact]
    public void TrustedNetwork_ParsesNetshOutputAndManagesList()
    {
        const string output = "\r\n    Name                   : Wi-Fi\r\n    State                  : connected\r\n    SSID                   : HomeNet\r\n    BSSID                  : aa:bb:cc:dd:ee:ff\r\n";
        Assert.Equal("HomeNet", TrustedNetworkService.ParseSsid(output));
        Assert.Null(TrustedNetworkService.ParseSsid("    State : disconnected\r\n"));

        var list = new List<string>();
        Assert.True(TrustedNetworkService.Add(list, "HomeNet"));
        Assert.False(TrustedNetworkService.Add(list, "homenet"));
        Assert.True(TrustedNetworkService.IsTrusted(list, "HOMENET"));
        Assert.False(TrustedNetworkService.IsTrusted(list, "Hotel"));
        Assert.True(TrustedNetworkService.Remove(list, "homenet"));
        Assert.Empty(list);
    }

    [Fact]
    public void FilterAutoUpdate_RespectsFrequencyAndManual()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var stale = new FilterListInfo { Id = "a", LastUpdatedUtc = now.AddHours(-25) };
        var fresh = new FilterListInfo { Id = "b", LastUpdatedUtc = now.AddHours(-2) };
        var never = new FilterListInfo { Id = "c" };

        Assert.False(FilterAutoUpdate.IsDue(stale, "Manual", now));
        Assert.True(FilterAutoUpdate.IsDue(stale, "24 hours", now));
        Assert.False(FilterAutoUpdate.IsDue(fresh, "24 hours", now));
        Assert.True(FilterAutoUpdate.IsDue(stale, "12 hours", now));
        Assert.True(FilterAutoUpdate.IsDue(never, "48 hours", now));
        Assert.Equal(["a", "c"], FilterAutoUpdate.DueLists([stale, fresh, never], "24 hours", now).Select(l => l.Id));
        Assert.Equal(TimeSpan.FromHours(24), FilterAutoUpdate.Interval("Daily"));
        Assert.Null(FilterAutoUpdate.Interval("Manual"));
    }

    [Fact]
    public void UpdateCheck_ParsesReleasesAndMatchesChannel()
    {
        const string json = """
        [
          {"tag_name":"v9.0.0","name":"Stable","html_url":"https://example.test/v9","prerelease":false,"assets":[{"name":"Sift-Setup-9.0.0.exe"}]},
          {"tag_name":"beta-9.1.0","name":"Beta","html_url":"https://example.test/b9","prerelease":true,"assets":[{"name":"Sift-Setup-9.1.0.exe"}]},
          {"tag_name":"v8.4.0","name":"Android only","html_url":"https://example.test/v8","prerelease":false,"assets":[{"name":"app.apk"}]}
        ]
        """;
        var releases = UpdateCheckService.ParseReleases(json);
        Assert.Equal(3, releases.Count);
        Assert.Equal("9.0.0", releases[0].Version);
        Assert.Equal("Sift-Setup-9.0.0.exe", releases[0].AssetName);
        Assert.Equal("", releases[2].AssetName);

        var available = UpdateCheckService.Evaluate(releases, "Stable", new Version(0, 1, 0));
        Assert.True(available.UpdateAvailable);
        Assert.Equal("v9.0.0", available.Release!.Tag);

        var upToDate = UpdateCheckService.Evaluate(releases, "Stable", new Version(10, 0, 0));
        Assert.False(upToDate.UpdateAvailable);

        var beta = UpdateCheckService.Evaluate([releases[1]], "Beta", new Version(0, 1, 0));
        Assert.True(beta.UpdateAvailable);

        var nightly = UpdateCheckService.Evaluate(releases, "Nightly", new Version(0, 1, 0));
        Assert.False(nightly.UpdateAvailable);
    }

    [Fact]
    public void QuerySession_PrunesOldRecordsAndCountsSince()
    {
        var session = new QuerySession();
        var now = DateTimeOffset.Now;
        session.Add(new QueryRecord(now.AddDays(-10), "old.test", false, 1, 5, "", ""));
        session.Add(new QueryRecord(now.AddDays(-2), "recent.test", true, 1, 5, "", "custom_block"));
        session.Add(new QueryRecord(now.AddMinutes(-1), "today.test", true, 1, 5, "", "custom_block"));

        Assert.Equal("1", session.CountSince(now.Date).ToString());
        Assert.Equal("1", session.BlockedCountSince(now.Date).ToString());
        Assert.Equal(0, session.PruneOlderThan(0));
        Assert.Equal(3, session.Count);
        Assert.Equal(1, session.PruneOlderThan(7));
        Assert.Equal(2, session.Count);
        Assert.Equal(1, session.Prune(now.AddDays(-1)));
        Assert.Equal(["today.test"], session.Snapshot().Select(r => r.Domain));
    }
}
