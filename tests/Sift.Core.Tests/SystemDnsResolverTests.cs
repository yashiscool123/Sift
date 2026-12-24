using Sift.Core.SystemIntegration;
using Xunit;

namespace Sift.Core.Tests;

public class SystemDnsResolverTests
{
    [Fact]
    public void IsPlaceholderOrLoopback_RejectsAnyLoopbackAndSiteLocal()
    {
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback(""));
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback("0.0.0.0"));
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback("::"));
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback("127.0.0.1"));
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback("::1"));
        Assert.True(SystemDnsResolver.IsPlaceholderOrLoopback("fec0:0:0:ffff::1"));
        Assert.False(SystemDnsResolver.IsPlaceholderOrLoopback("1.1.1.1"));
        Assert.False(SystemDnsResolver.IsPlaceholderOrLoopback("192.168.1.1"));
    }

    [Fact]
    public void ResolveFromAdapters_PrefersVpnAndIpv4OverLinkLocal()
    {
        var adapters = new[]
        {
            new DnsAdapter("Ethernet 3", 13, ["192.168.1.1"], ["fe80::1"]),
            new DnsAdapter("Sift VPN", 21, ["10.8.0.1", "9.9.9.9"], []),
        };

        var resolved = SystemDnsResolver.ResolveFromAdapters(adapters);

        Assert.NotNull(resolved);
        Assert.Equal("10.8.0.1", resolved!.Primary);
        Assert.Equal("9.9.9.9", resolved.Secondary);
        Assert.Equal("Sift VPN", resolved.AdapterName);
    }

    [Fact]
    public void Resolve_NeverReturnsZeroAddress()
    {
        var resolved = SystemDnsResolver.Resolve();
        Assert.False(string.IsNullOrWhiteSpace(resolved.Primary));
        Assert.NotEqual("0.0.0.0", resolved.Primary);
        Assert.NotEqual("127.0.0.1", resolved.Primary);
    }
}
