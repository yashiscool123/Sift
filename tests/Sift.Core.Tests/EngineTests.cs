using Sift.Core.Engine;
using Sift.Core.Models;

namespace Sift.Core.Tests;

public class EngineParserTests
{
    [Fact]
    public void Parse_Ready_ReturnsHostAndPort()
    {
        var evt = Assert.IsType<EngineReadyEvent>(EngineLineParser.Parse("READY 127.0.0.1:53053"));
        Assert.Equal("127.0.0.1", evt.Host);
        Assert.Equal(53053, evt.Port);
    }

    [Fact]
    public void Parse_Rules_ReturnsCounts()
    {
        var evt = Assert.IsType<EngineRulesEvent>(EngineLineParser.Parse("RULES loaded=12 skipped=3"));
        Assert.Equal(12, evt.Loaded);
        Assert.Equal(3, evt.Skipped);
    }

    [Fact]
    public void Parse_Query_ReturnsFields()
    {
        var line = "QUERY {\"domain\":\"doubleclick.net\",\"blocked\":true,\"qtype\":1,\"ms\":17,\"app\":\"\",\"ip\":\"0.0.0.0\",\"blockedBy\":\"custom_block\"}";
        var evt = Assert.IsType<EngineQueryEvent>(EngineLineParser.Parse(line));
        Assert.Equal("doubleclick.net", evt.Domain);
        Assert.True(evt.Blocked);
        Assert.Equal(1, evt.QType);
        Assert.Equal(17, evt.Ms);
        Assert.Equal("0.0.0.0", evt.Ip);
        Assert.Equal("custom_block", evt.BlockedBy);
    }

    [Fact]
    public void Parse_StatsAndStopped_Work()
    {
        Assert.IsType<EngineStatsEvent>(EngineLineParser.Parse("STATS {\"total\":10}"));
        Assert.IsType<EngineStoppedEvent>(EngineLineParser.Parse("STOPPED"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("random log line")]
    [InlineData("READY bad")]
    [InlineData("READY 127.0.0.1:99999")]
    [InlineData("QUERY {not json")]
    [InlineData("QUERY {\"blocked\":true}")]
    public void Parse_Invalid_ReturnsNull(string? line)
    {
        Assert.Null(EngineLineParser.Parse(line));
    }
}

public class EngineOptionsTests
{
    [Fact]
    public void FromSettings_MapsProviderResponseAndFallback()
    {
        var settings = new AppSettings
        {
            DnsProviderId = "adguard",
            FallbackDnsAddress = "9.9.9.9",
            DnsResponseType = DnsResponseType.Refused,
        };
        var options = EngineOptions.FromSettings(settings, @"C:\data\engine-rules.txt", 53100);
        Assert.Equal("127.0.0.1", options.Host);
        Assert.Equal(53100, options.Port);
        Assert.Equal("94.140.14.14", options.Upstream);
        Assert.Equal("9.9.9.9", options.Fallback);
        Assert.Equal("REFUSED", options.ResponseType);
        Assert.Equal(@"C:\data\engine-rules.txt", options.RulesFile);
    }

    [Fact]
    public void FromSettings_SystemProvider_UsesResolvedSystemUpstream()
    {
        var resolved = Sift.Core.SystemIntegration.SystemDnsResolver.Resolve();
        var options = EngineOptions.FromSettings(new AppSettings(), null);
        Assert.Equal(resolved.Primary, options.Upstream);
        Assert.NotEqual("0.0.0.0", options.Upstream);
        Assert.Equal("NXDOMAIN", options.ResponseType);
    }

    [Fact]
    public void Arguments_IncludeAllFlags()
    {
        var options = new EngineOptions("127.0.0.1", 53053, "1.1.1.1", "8.8.8.8", "CUSTOM_IP", "rules.txt", true);
        var args = EngineArguments.Build(options);
        Assert.Contains("-control-stdin", args);
        Assert.Contains("-fallback", args);
        Assert.Contains("8.8.8.8", args);
        Assert.Contains("-rules", args);
        Assert.Contains("rules.txt", args);
        Assert.Contains("-log-queries=true", args);
    }
}

public class EngineRuleFileTests
{
    [Fact]
    public void FormatLines_FiltersAndOrdersRules()
    {
        var rules = new List<DomainRule>
        {
            new() { List = RuleListKind.Whitelist, Type = "HOST-SUFFIX", Param = "Allowed.test", Policy = "DIRECT", Enabled = true },
            new() { List = RuleListKind.Blocklist, Type = "HOST-SUFFIX", Param = "Ads.test", Policy = "REJECT", Enabled = true },
            new() { List = RuleListKind.Blocklist, Type = "HOST", Param = "Exact.test", Policy = "REJECT-DROP", Enabled = true },
            new() { List = RuleListKind.Blocklist, Type = "HOST", Param = "off.test", Policy = "REJECT", Enabled = false },
            new() { List = RuleListKind.Blocklist, Type = "DOMAIN-REGEX", Param = ".*", Policy = "REJECT", Enabled = true },
            new() { List = RuleListKind.Blocklist, Type = "HOST-SUFFIX", Param = "proxied.test", Policy = "PROXY", Enabled = true },
        };
        var lines = EngineRuleFile.FormatLines(rules);
        Assert.Equal(
            ["HOST-SUFFIX,ads.test,REJECT", "HOST,exact.test,REJECT-DROP", "DOMAIN-REGEX,.*,REJECT", "HOST-SUFFIX,allowed.test,DIRECT"],
            lines);
    }

    [Fact]
    public void Write_CreatesFileWithoutBom()
    {
        var dir = Path.Combine(Path.GetTempPath(), "SiftEngine-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, "engine-rules.txt");
            var count = EngineRuleFile.Write(path, [new DomainRule { Type = "HOST", Param = "ads.test", Policy = "REJECT" }]);
            Assert.Equal(1, count);
            var bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            Assert.Contains("HOST,ads.test,REJECT", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}

public class EngineProcessHostTests
{
    [Fact]
    public async Task StartAndStop_BuiltHelper_ReachesReadyAndStopsCleanly()
    {
        var exe = EngineProcessHost.FindEngine();
        if (exe is null)
        {
            // Helper is not built on this machine. Build native/sift-engine to run this test.
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "SiftEngine-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var rules = Path.Combine(dir, "rules.txt");
            EngineRuleFile.Write(rules, [new DomainRule { Type = "HOST-SUFFIX", Param = "blocked.test", Policy = "REJECT" }]);
            var port = FreeUdpPort();
            var options = new EngineOptions("127.0.0.1", port, "127.0.0.1:9", "", "NXDOMAIN", rules, true);
            using var host = new EngineProcessHost();
            var events = new List<EngineEvent>();
            host.EventReceived += e => { lock (events) events.Add(e); };

            var started = await host.StartAsync(options, exe);
            Assert.True(started, host.LastError);
            Assert.Equal(EngineState.Running, host.State);
            Assert.Equal(port, host.Port);

            await host.StopAsync();
            Assert.Equal(EngineState.Stopped, host.State);
            lock (events)
            {
                Assert.Contains(events, e => e is EngineReadyEvent);
                Assert.Contains(events, e => e is EngineStoppedEvent);
            }
            var loaded = host.LastRules;
            Assert.NotNull(loaded);
            Assert.Equal(1, loaded!.Loaded);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task Stop_WhenAlreadyStopped_DoesNotRaiseStateChanged()
    {
        using var host = new EngineProcessHost();
        var changes = 0;
        host.StateChanged += (_, _) => changes++;
        await host.StopAsync();
        Assert.Equal(0, changes);
        Assert.Equal(EngineState.Stopped, host.State);
    }

    [Fact]
    public async Task RestartIfRunning_WhileStopped_ReturnsFalse()
    {
        using var host = new EngineProcessHost();
        var options = new EngineOptions("127.0.0.1", 53053, "1.1.1.1", "", "NXDOMAIN", null, true);
        Assert.False(await host.RestartIfRunningAsync(options));
        Assert.Equal(EngineState.Stopped, host.State);
    }

    [Fact]
    public async Task ConcurrentStart_StartsOnlyOneProcess()
    {
        var exe = EngineProcessHost.FindEngine();
        if (exe is null) return;
        var port = FreeUdpPort();
        var options = new EngineOptions("127.0.0.1", port, "127.0.0.1:9", "", "NXDOMAIN", null, true);
        using var host = new EngineProcessHost();
        var first = host.StartAsync(options, exe);
        var second = host.StartAsync(options, exe);
        var results = await Task.WhenAll(first, second);
        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(EngineState.Running, host.State);
        Assert.Equal(port, host.Port);
        await host.StopAsync();
        Assert.Equal(EngineState.Stopped, host.State);
    }

    [Fact]
    public async Task Start_MissingPath_ReportsFault()
    {
        using var host = new EngineProcessHost();
        var options = new EngineOptions("127.0.0.1", 53053, "1.1.1.1", "", "NXDOMAIN", null, true);
        var started = await host.StartAsync(options, Path.Combine(Path.GetTempPath(), "missing-sift-engine.exe"));
        Assert.False(started);
        Assert.Equal(EngineState.Faulted, host.State);
        Assert.Contains("not found", host.LastError);
    }

    private static int FreeUdpPort()
    {
        using var udp = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        return ((System.Net.IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
