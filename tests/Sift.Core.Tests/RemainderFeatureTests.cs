using Sift.Core.Backup;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.Logs;
using Sift.Core.Models;
using Sift.Core.Rules;
using Sift.Core.SystemIntegration;
using Sift.Core.TrustedNetworks;
using Sift.Core.Updates;
using Sift.Core.Vpn;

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
        var target = new AppSettings { OnboardingCompleted = true, WindowWidth = 1400, ThemeMode = ThemeMode.Light, FilterAutoUpdate = false, FilterUpdateFrequency = "24 hours" };
        var source = new AppSettings { OnboardingCompleted = false, WindowWidth = 800, ThemeMode = ThemeMode.Oled, SafeSearch = true, FilterAutoUpdate = true, FilterUpdateFrequency = "12 hours" };
        SiftBackupService.ApplySettings(target, source);
        Assert.True(target.OnboardingCompleted);
        Assert.Equal(1400, target.WindowWidth);
        Assert.Equal(ThemeMode.Oled, target.ThemeMode);
        Assert.True(target.SafeSearch);
        Assert.True(target.FilterAutoUpdate);
        Assert.Equal("12 hours", target.FilterUpdateFrequency);
    }

    [Fact]
    public void FilterAutoUpdate_ShouldRunRequiresEnabledAndNotManual()
    {
        Assert.True(FilterAutoUpdate.ShouldRun(true, "6 hours"));
        Assert.True(FilterAutoUpdate.ShouldRun(true, "12 hours"));
        Assert.False(FilterAutoUpdate.ShouldRun(false, "24 hours"));
        Assert.False(FilterAutoUpdate.ShouldRun(true, "Manual"));
        Assert.False(FilterAutoUpdate.ShouldRun(true, "manual"));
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
        Assert.Contains(RulePresets.All, p => p.List == RuleListKind.Blocklist);
        Assert.Contains(RulePresets.All, p => p.List == RuleListKind.Whitelist);
        foreach (var preset in RulePresets.All)
        {
            var expectedPolicy = preset.List == RuleListKind.Blocklist ? "REJECT" : "DIRECT";
            foreach (var rule in preset.Rules)
            {
                Assert.Contains(rule.Type, new[] { "HOST", "HOST-SUFFIX" });
                Assert.Equal(expectedPolicy, rule.Policy);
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
        var disabled = new FilterListInfo { Id = "d", Enabled = false };

        Assert.False(FilterAutoUpdate.IsDue(stale, "Manual", now));
        Assert.True(FilterAutoUpdate.IsDue(stale, "24 hours", now));
        Assert.False(FilterAutoUpdate.IsDue(fresh, "24 hours", now));
        Assert.True(FilterAutoUpdate.IsDue(stale, "12 hours", now));
        Assert.True(FilterAutoUpdate.IsDue(never, "48 hours", now));
        Assert.Equal(["a", "c"], FilterAutoUpdate.DueLists([stale, fresh, never, disabled], "24 hours", now).Select(l => l.Id));
        Assert.Equal(["a", "b", "c"], FilterAutoUpdate.EnabledLists([stale, fresh, never, disabled]).Select(l => l.Id));
        Assert.Equal(TimeSpan.FromHours(24), FilterAutoUpdate.Interval("Daily"));
        Assert.Null(FilterAutoUpdate.Interval("Manual"));
    }

    [Fact]
    public void FilterAutoUpdate_ScheduleAndFailureSummary_UseRealState()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        Assert.True(FilterAutoUpdate.IsRunDue(true, "6 hours", null, now));
        Assert.False(FilterAutoUpdate.IsRunDue(true, "6 hours", now.AddHours(-5), now));
        Assert.True(FilterAutoUpdate.IsRunDue(true, "6 hours", now.AddHours(-6), now));
        Assert.False(FilterAutoUpdate.IsRunDue(false, "6 hours", null, now));
        Assert.False(FilterAutoUpdate.IsRunDue(true, "Manual", null, now));

        var failed = new FilterListInfo { Name = "Ads list", Error = "Filter update failed: HTTP 500" };
        var ok = new FilterListInfo { Name = "Good list" };
        var summary = FilterAutoUpdate.DescribeFailures([ok, failed]);
        Assert.Contains("Ads list", summary);
        Assert.Contains("HTTP 500", summary);
        Assert.Equal("", FilterAutoUpdate.DescribeFailures([ok]));
    }

    [Fact]
    public void VpnAutoUpdate_Schedule_RespectsEnabledManualAndInterval()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        Assert.True(VpnAutoUpdate.ShouldRun(true, "24 hours"));
        Assert.False(VpnAutoUpdate.ShouldRun(false, "24 hours"));
        Assert.False(VpnAutoUpdate.ShouldRun(true, "Manual"));
        Assert.True(VpnAutoUpdate.IsRunDue(true, "24 hours", null, now));
        Assert.False(VpnAutoUpdate.IsRunDue(true, "24 hours", now.AddHours(-23), now));
        Assert.True(VpnAutoUpdate.IsRunDue(true, "12 hours", now.AddHours(-12), now));
        Assert.False(VpnAutoUpdate.IsRunDue(false, "24 hours", null, now));
        Assert.Null(VpnAutoUpdate.Interval("Manual"));
        Assert.Equal(TimeSpan.FromHours(48), VpnAutoUpdate.Interval("48 hours"));
    }

    [Fact]
    public void VpnCatalogRefreshSchedule_BuildsHourlyTaskArguments()
    {
        Assert.Equal(6, VpnCatalogRefreshSchedule.IntervalHours("6 hours"));
        Assert.Equal(12, VpnCatalogRefreshSchedule.IntervalHours("12 hours"));
        Assert.Equal(24, VpnCatalogRefreshSchedule.IntervalHours("24 hours"));
        Assert.Equal(48, VpnCatalogRefreshSchedule.IntervalHours("48 hours"));
        Assert.Equal(0, VpnCatalogRefreshSchedule.IntervalHours("Manual"));
        Assert.Equal("SiftVpnCatalogRefresh_AliceSmith", VpnCatalogRefreshSchedule.TaskNameFor("Alice Smith"));
        Assert.Equal("SiftVpnCatalogRefresh", VpnCatalogRefreshSchedule.TaskNameFor(""));

        var args = VpnCatalogRefreshSchedule.BuildCreateArguments(
            "SiftVpnCatalogRefresh_AliceSmith", @"C:\Program Files\Sift\Sift.exe", 12,
            new DateTime(2026, 12, 25, 14, 20, 0));
        Assert.Equal(new[]
        {
            "/Create", "/F",
            "/TN", "SiftVpnCatalogRefresh_AliceSmith",
            "/SC", "HOURLY",
            "/MO", "12",
            "/ST", "15:20",
            "/TR", "\"C:\\Program Files\\Sift\\Sift.exe\" --refresh-vpn-catalogs",
        }, args);
        Assert.Equal(new[] { "/Delete", "/TN", "SiftVpnCatalogRefresh_AliceSmith", "/F" },
            VpnCatalogRefreshSchedule.BuildDeleteArguments("SiftVpnCatalogRefresh_AliceSmith"));

        const string csv = "\"\\SiftVpnCatalogRefresh_AliceSmith\",\"N/A\",\"Ready\"\r\n\"\\SiftVpnCatalogRefresh\",\"N/A\",\"Disabled\"\r\n\"\\Microsoft\\Windows\\UpdateOrchestrator\\Schedule Scan\",\"N/A\",\"Ready\"\r\n";
        Assert.Equal(new[] { "SiftVpnCatalogRefresh_AliceSmith", "SiftVpnCatalogRefresh" },
            VpnCatalogRefreshSchedule.ParseTaskNamesFromCsv(csv));
        Assert.True(VpnCatalogRefreshSchedule.IsCatalogTaskName("\\SiftVpnCatalogRefresh_Bob"));
        Assert.False(VpnCatalogRefreshSchedule.IsCatalogTaskName("SiftOther"));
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
    public void UpdateCheck_ParsesFeedAndEvaluatesSelectedChannel()
    {
        const string json = """
        {
          "schema": 1,
          "channels": {
            "stable": {
              "version": "9.0.0", "tag": "v9.0.0", "name": "Sift 9.0.0",
              "pageUrl": "https://example.test/v9", "installerName": "SiftSetup-9.0.0.exe",
              "installerUrl": "https://example.test/download/SiftSetup-9.0.0.exe", "sha256": "abc123"
            },
            "beta": {
              "version": "9.1.0", "tag": "beta-9.1.0",
              "installerUrl": "https://example.test/download/SiftSetup-9.1.0.exe"
            }
          }
        }
        """;

        var feed = UpdateCheckService.ParseFeed(json);
        Assert.Equal(2, feed.Count);
        Assert.Equal("SiftSetup-9.0.0.exe", feed["stable"].AssetName);
        Assert.Equal("SiftSetup-9.1.0.exe", feed["beta"].AssetName);

        var available = UpdateCheckService.EvaluateFeed(json, "Stable", new Version(0, 2, 0));
        Assert.True(available.UpdateAvailable);
        Assert.Equal("v9.0.0", available.Release!.Tag);
        Assert.Equal("https://example.test/download/SiftSetup-9.0.0.exe", available.Release.InstallerUrl);
        Assert.Contains("SiftSetup-9.0.0.exe", available.Message);
        Assert.Contains("abc123", available.Message);

        var upToDate = UpdateCheckService.EvaluateFeed(json, "Stable", new Version(9, 0, 0));
        Assert.False(upToDate.UpdateAvailable);

        var beta = UpdateCheckService.EvaluateFeed(json, "Beta", new Version(0, 2, 0));
        Assert.True(beta.UpdateAvailable);

        var nightly = UpdateCheckService.EvaluateFeed(json, "Nightly", new Version(0, 2, 0));
        Assert.False(nightly.UpdateAvailable);
        Assert.Contains("nightly", nightly.Message);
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
