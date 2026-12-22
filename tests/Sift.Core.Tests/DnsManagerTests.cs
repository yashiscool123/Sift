using Sift.Core.SystemIntegration;

namespace Sift.Core.Tests;

public class DnsManagerTests
{
    [Fact]
    public void ParseCaptureOutput_IgnoresClixmlAfterJson()
    {
        const string output = "\r\n[{\"InterfaceAlias\":\"Ethernet\",\"InterfaceIndex\":4,\"ServerAddresses\":[\"1.1.1.1\"]}]\r\n#< CLIXML\r\n<Objs Version=\"1.1.0.1\" />";

        var adapters = DnsManager.ParseCaptureOutput(output);

        var adapter = Assert.Single(adapters);
        Assert.Equal("Ethernet", adapter.InterfaceAlias);
        Assert.Equal(["1.1.1.1"], adapter.ServerAddresses);
    }

    [Fact]
    public void ParseCaptureOutput_IgnoresWarningBeforeJson()
    {
        const string output = "#< CLIXML\r\nWARNING: Adapter [x] is busy\r\n[{\"InterfaceAlias\":\"Wi-Fi\",\"InterfaceIndex\":7,\"ServerAddresses\":[]}]\r\n";

        var adapters = DnsManager.ParseCaptureOutput(output);

        var adapter = Assert.Single(adapters);
        Assert.Equal("Wi-Fi", adapter.InterfaceAlias);
        Assert.Empty(adapter.ServerAddresses);
    }
}
