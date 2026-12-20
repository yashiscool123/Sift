using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Sift.Core.Browser;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Core.GeoIp;
using Sift.Core.HttpsFiltering;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Core.Tailscale;

namespace Sift.Core.Tests;

public class BrowserFilterTests
{
    [Fact]
    public void Filter_BlocksAdDomainsSubdomainsPathsAndDomainRules()
    {
        var rules = BrowserRuleSet.Parse("""
            {"adDomains":["doubleclick.net","ad.example.com"],"adPathPatterns":["/pagead","-adx.js"]}
            """);
        var filter = new BrowserRequestFilter(rules, ["tracker.test"]);
        Assert.True(filter.IsBlocked(new Uri("https://doubleclick.net/x.js"), out var reason));
        Assert.Contains("doubleclick.net", reason);
        Assert.True(filter.IsBlocked(new Uri("https://stats.g.doubleclick.net/pixel"), out _));
        Assert.True(filter.IsBlocked(new Uri("https://cdn.site.test/pagead.js"), out _));
        Assert.True(filter.IsBlocked(new Uri("https://sub.tracker.test/a"), out _));
        Assert.False(filter.IsBlocked(new Uri("https://example.org/index.html"), out _));
        Assert.False(filter.IsBlocked(new Uri("https://notdoubleclick.net/a"), out _));
    }

    [Fact]
    public void Normalize_StripsAdblockSyntax()
    {
        Assert.Equal("ads.example.com", BrowserRequestFilter.Normalize("||ads.example.com^"));
        Assert.Equal("ads.example.com", BrowserRequestFilter.Normalize("*.Ads.Example.com/"));
    }

    [Fact]
    public void Filter_BlocksCompiledFilterListDomains()
    {
        var rules = BrowserRuleSet.Parse("""{"adDomains":["doubleclick.net"]}""");
        var filter = new BrowserRequestFilter(rules, ["rule.test"], ["compiled.test"], 2);
        Assert.True(filter.IsBlocked(new Uri("https://ads.compiled.test/a.js"), out var reason));
        Assert.Equal("Filter list: compiled.test", reason);
        Assert.Equal(3, filter.RuleCount);
        Assert.Equal(1, filter.BrowserRuleCount);
        Assert.Equal(1, filter.DomainRuleCount);
        Assert.Equal(2, filter.CompiledFilterListCount);
        Assert.Equal(1, filter.CompiledFilterDomainCount);
        Assert.Contains("2 compiled filter list(s) (1 domains)", filter.EnforcementSummary);
    }
}

public class FilterListDomainTests
{
    [Fact]
    public void EnabledDomains_ReadsOnlyEnabledCompiledLists()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-filters-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var service = new FilterListService(dir);
            var enabled = new FilterListInfo { Id = "ads", Name = "Ads", Enabled = true, RuleCount = 3 };
            var disabled = new FilterListInfo { Id = "off", Name = "Off", Enabled = false, RuleCount = 1 };
            var uncompiled = new FilterListInfo { Id = "raw", Name = "Raw", Enabled = true, RuleCount = 1 };
            service.Save([enabled, disabled, uncompiled]);
            Directory.CreateDirectory(Path.GetDirectoryName(service.RawPath("ads"))!);
            File.WriteAllText(service.RawPath("ads"),
                "! comment\n||ads.filter.test^\n@@||allowed.filter.test^\n0.0.0.0 tracker.filter.test\n||safe.filter.test^$important\n");
            File.WriteAllText(service.TriePath("ads"), "trie");
            File.WriteAllText(service.BloomPath("ads"), "bloom");
            File.WriteAllText(service.RawPath("off"), "||off.filter.test^\n");
            File.WriteAllText(service.TriePath("off"), "trie");
            File.WriteAllText(service.BloomPath("off"), "bloom");
            File.WriteAllText(service.RawPath("raw"), "||raw.filter.test^\n");

            var result = service.EnabledDomains();

            Assert.Equal(1, result.CompiledListCount);
            Assert.Contains("ads.filter.test", result.Domains);
            Assert.Contains("tracker.filter.test", result.Domains);
            Assert.Contains("safe.filter.test", result.Domains);
            Assert.DoesNotContain("allowed.filter.test", result.Domains);
            Assert.DoesNotContain("off.filter.test", result.Domains);
            Assert.DoesNotContain("raw.filter.test", result.Domains);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}

public class GeoIpTests
{
    [Fact]
    public void ParseCsv_LookupAndBinaryRoundTrip()
    {
        var csv = "16777216,16777471,AU\n16777472,16778239,CN\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var db = GeoIpDatabase.ParseCsv(stream);
        Assert.Equal(2, db.Count);
        Assert.Equal("AU", db.Lookup("1.0.0.5"));
        Assert.Equal("CN", db.Lookup("1.0.1.1"));
        Assert.Null(db.Lookup("8.8.8.8"));
        var path = Path.Combine(Path.GetTempPath(), "sift-geoip-" + Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            db.Save(path);
            var loaded = GeoIpDatabase.TryLoad(path);
            Assert.NotNull(loaded);
            Assert.Equal("CN", loaded!.Lookup("1.0.1.1"));
            Assert.Equal(2, loaded.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

public class EngineFilterArgumentTests
{
    [Fact]
    public void Arguments_IncludeTrieAndBloomPaths()
    {
        var options = new EngineOptions("127.0.0.1", 53, "1.1.1.1", "", "CUSTOM_IP", "rules.txt", true, "a.trie,b.trie", "a.bloom,b.bloom");
        var args = EngineArguments.Build(options);
        var trieIndex = args.ToList().IndexOf("-trie");
        Assert.True(trieIndex >= 0);
        Assert.Equal("a.trie,b.trie", args[trieIndex + 1]);
        var bloomIndex = args.ToList().IndexOf("-bloom");
        Assert.True(bloomIndex >= 0);
        Assert.Equal("a.bloom,b.bloom", args[bloomIndex + 1]);
    }
}

public class FilterCompileTests
{
    [Fact]
    public async Task CompileAsync_RealHelper_CreatesTrieAndBloom()
    {
        var engine = EngineProcessHost.FindEngine();
        if (engine is null) return;
        var dir = Path.Combine(Path.GetTempPath(), "sift-compile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var raw = Path.Combine(dir, "raw.txt");
            var trie = Path.Combine(dir, "out.trie");
            var bloom = Path.Combine(dir, "out.bloom");
            await File.WriteAllTextAsync(raw, "||ads.example.com^\n||tracker.example.org^\n");
            var service = new FilterListService(dir, engine);
            var result = await service.CompileAsync(raw, trie, bloom);
            Assert.Null(result.Error);
            Assert.True(result.RuleCount >= 2);
            Assert.True(File.Exists(trie));
            Assert.True(File.Exists(bloom));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}

public class FirewallArgumentTests
{
    [Fact]
    public void AppRule_ArgumentsUseWindowsFirewallAndProgramPath()
    {
        var rule = new FirewallRule
        {
            Id = "a1", Kind = FirewallActions.App, Name = "Demo App", ProgramPath = @"C:\Apps\demo.exe",
            Direction = "Outbound", Action = FirewallActions.Block, Enabled = true,
        };
        var line = FirewallApplier.BuildAddArguments(rule);
        Assert.Contains("advfirewall firewall add rule", line);
        Assert.Contains("name=\"Sift - a1\"", line);
        Assert.Contains("dir=out", line);
        Assert.Contains("action=block", line);
        Assert.Contains(@"program=""C:\Apps\demo.exe""", line);
        Assert.Contains("enable=yes", line);
        Assert.Contains("profile=any", line);
    }

    [Fact]
    public void PortRule_ArgumentsUseProtocolAndPort()
    {
        var rule = new FirewallRule
        {
            Id = "p1", Kind = FirewallActions.Port, Name = "Inbound TCP 8080", Direction = "Inbound",
            Protocol = "TCP", Port = 8080, Action = FirewallActions.Allow, Enabled = true,
        };
        var line = FirewallApplier.BuildAddArguments(rule);
        Assert.Contains("name=\"Sift - p1\"", line);
        Assert.Contains("dir=in", line);
        Assert.Contains("action=allow", line);
        Assert.Contains("protocol=TCP", line);
        Assert.Contains("localport=8080", line);
        var outbound = FirewallApplier.BuildAddArguments(new FirewallRule { Id = "p2", Kind = FirewallActions.Port, Name = "Out", Direction = "Outbound", Protocol = "UDP", Port = 443, Action = FirewallActions.Block });
        Assert.Contains("protocol=UDP", outbound);
        Assert.Contains("remoteport=443", outbound);
    }

    [Fact]
    public void RulesStore_SavesAndLoadsJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-fw-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, "rules.json");
            var rules = new List<FirewallRule>
            {
                new() { Id = "p1", Kind = FirewallActions.Port, Name = "Outbound UDP 53", Direction = "Outbound", Protocol = "UDP", Port = 53, Action = FirewallActions.Block, Enabled = true },
            };
            JsonFileStore.Save(path, rules);
            var loaded = JsonFileStore.Load(path, () => new List<FirewallRule>());
            Assert.Single(loaded);
            Assert.Equal(53, loaded[0].Port);
            Assert.Equal("UDP", loaded[0].Protocol);
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}

public class ServiceModelTests
{
    [Fact]
    public void ServiceConfig_BackupAndStatus_RoundTripThroughJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-svc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var configPath = Path.Combine(dir, "service.json");
            var config = new ServiceConfig
            {
                ProtectionEnabled = true,
                EngineExePath = @"C:\Apps\sift-engine.exe",
                Engine = new EngineOptions("127.0.0.1", 53, "1.1.1.1", "", "CUSTOM_IP", "rules.txt", true, "a.trie", "a.bloom"),
            };
            JsonFileStore.Save(configPath, config);
            var loaded = JsonFileStore.Load(configPath, () => new ServiceConfig());
            Assert.True(loaded.ProtectionEnabled);
            Assert.Equal(53, loaded.Engine.Port);
            Assert.Equal("a.trie", loaded.Engine.TriePaths);

            var backup = new DnsBackup
            {
                CapturedUtc = DateTimeOffset.UtcNow,
                Adapters = [new DnsAdapter("Ethernet", 7, ["192.168.1.1", "8.8.8.8"])],
            };
            var backupPath = Path.Combine(dir, "dns-backup.json");
            DnsManager.SaveBackup(backup, backupPath);
            var restored = DnsManager.TryLoadBackup(backupPath);
            Assert.NotNull(restored);
            Assert.Equal("Ethernet", restored!.Adapters[0].InterfaceAlias);
            Assert.Equal(2, restored.Adapters[0].ServerAddresses.Count);
            DnsManager.DeleteBackup(backupPath);
            Assert.Null(DnsManager.TryLoadBackup(backupPath));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}

public class HttpsFilteringTests
{
    [Fact]
    public void CertificateAuthority_CreatesRootAndLeafForHost()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-ca-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var pfx = Path.Combine(dir, "ca.pfx");
            var ca = CertificateAuthority.LoadOrCreate(pfx);
            Assert.True(File.Exists(pfx));
            Assert.Contains("Sift Local HTTPS Filter Root", ca.Subject);
            var leaf = ca.GetLeafCertificate("ads.example.com");
            Assert.Contains("ads.example.com", leaf.Subject);
            Assert.Equal(ca.Root.Subject, leaf.Issuer);
            Assert.NotNull(leaf.GetRSAPrivateKey());
            var again = CertificateAuthority.LoadOrCreate(pfx);
            Assert.Equal(ca.Thumbprint, again.Thumbprint);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Proxy_BlocksCompiledFilterListDomain()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-proxy-filter-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var ca = CertificateAuthority.LoadOrCreate(Path.Combine(dir, "ca.pfx"));
            var filter = new BrowserRequestFilter(new BrowserRuleSet(), [], ["compiled.test"], 1);
            using var proxy = new HttpsProxyServer(0, ca, () => filter);
            proxy.Start();
            var blocked = await SendAsync(proxy.Port, "GET http://compiled.test/ad.js HTTP/1.1\r\nHost: compiled.test\r\n\r\n");
            Assert.Contains("403", blocked);
            Assert.Equal(1, proxy.BlockedCount);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Proxy_BlocksAdDomain_AndForwardsPlainHttp()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sift-proxy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var origin = new TcpListener(IPAddress.Loopback, 0);
        origin.Start();
        var originPort = ((IPEndPoint)origin.LocalEndpoint).Port;
        var originTask = Task.Run(async () =>
        {
            using var client = await origin.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            var buffer = new byte[4096];
            var read = await stream.ReadAsync(buffer);
            _ = read;
            var body = "ok";
            var response = "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: 2\r\nConnection: close\r\n\r\n" + body;
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
        });
        try
        {
            var ca = CertificateAuthority.LoadOrCreate(Path.Combine(dir, "ca.pfx"));
            var rules = BrowserRuleSet.Parse("""{"adDomains":["doubleclick.net"]}""");
            var filter = new BrowserRequestFilter(rules, []);
            using var proxy = new HttpsProxyServer(0, ca, () => filter);
            proxy.Start();
            var blocked = await SendAsync(proxy.Port, "GET http://doubleclick.net/ad.js HTTP/1.1\r\nHost: doubleclick.net\r\n\r\n");
            Assert.Contains("403", blocked);
            Assert.Contains("Blocked by Sift", blocked);
            Assert.Equal(1, proxy.BlockedCount);
            var connectBlocked = await SendAsync(proxy.Port, "CONNECT doubleclick.net:443 HTTP/1.1\r\nHost: doubleclick.net:443\r\n\r\n");
            Assert.Contains("403", connectBlocked);
            Assert.Equal(2, proxy.BlockedCount);
            var allowed = await SendAsync(proxy.Port, $"GET http://127.0.0.1:{originPort}/ok HTTP/1.1\r\nHost: 127.0.0.1:{originPort}\r\n\r\n");
            Assert.Contains("200 OK", allowed);
            Assert.Contains("ok", allowed);
            proxy.Stop();
            await originTask;
        }
        finally
        {
            origin.Stop();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    private static async Task<string> SendAsync(int port, string request)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request));
        using var reader = new StreamReader(stream, Encoding.ASCII);
        return await reader.ReadToEndAsync();
    }
}

public class TailscaleTests
{
    [Fact]
    public void ParseStatusJson_ReadsPeersAndExitNode()
    {
        const string json = """
            {
              "BackendState": "Running",
              "Self": { "HostName": "my-pc", "TailscaleIPs": ["100.64.0.1"] },
              "Peer": {
                "nodekey:1": { "HostName": "phone", "DNSName": "phone.tailnet.ts.net.", "TailscaleIPs": ["100.64.0.2"], "Online": true, "ExitNodeOption": true },
                "nodekey:2": { "HostName": "laptop", "TailscaleIPs": ["100.64.0.3"], "Online": false, "ExitNode": true }
              }
            }
            """;
        var status = TailscaleClient.ParseStatusJson(json);
        Assert.True(status.IsConnected);
        Assert.Equal("my-pc", status.SelfName);
        Assert.Equal(2, status.Peers.Count);
        Assert.True(status.UsingExitNode);
        Assert.Equal("laptop", status.Peers[0].Name);
        Assert.True(status.Peers[0].ActiveExitNode);
        var exit = status.Peers.First(p => p.Name == "phone.tailnet.ts.net");
        Assert.True(exit.ExitNodeOption);
        Assert.True(exit.Online);
    }

    [Fact]
    public void ParseStatusJson_ReadsSelfIp()
    {
        const string json = """
            {
              "BackendState": "Running",
              "Self": { "HostName": "my-pc", "TailscaleIPs": ["", "100.64.0.1", "fd7a:115c:a1e0::1"] }
            }
            """;
        var status = TailscaleClient.ParseStatusJson(json);
        Assert.Equal("my-pc", status.SelfName);
        Assert.Equal("100.64.0.1", status.SelfIp);
    }

    [Fact]
    public void MissingExe_ReportsNotInstalled()
    {
        var client = new TailscaleClient(@"C:\missing\tailscale.exe");
        var status = TailscaleClient.ParseStatusJson("{}", installed: false, cliAvailable: false);
        Assert.False(status.Installed);
        Assert.Contains("not installed", status.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.False(client.Installed);
    }
}
