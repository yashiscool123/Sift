using System.Net;
using System.Net.Sockets;

namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class LogsAndStatsTests
{
    private const string SeededRules = """
        [
          {
            "Id": "rule1",
            "List": "Blocklist",
            "Type": "HOST-SUFFIX",
            "Param": "doubleclick.net",
            "Policy": "REJECT",
            "TargetApp": "",
            "Enabled": true,
            "CreatedUtc": "2026-01-01T00:00:00+00:00"
          }
        ]
        """;

    [Fact]
    public void LocalFiltering_RealQuery_UpdatesHomeLogsAndStatistics()
    {
        using var app = AppSession.Launch(AppSession.SeededSettings, SeededRules);
        app.WaitText("Not connected");

        app.ClickButton("Start filtering");
        app.WaitText("Local filtering active", 15000);

        SendBlockedQuery("doubleclick.net");

        app.WaitText("100%", 10000);
        app.WaitTextContaining("doubleclick.net — Blocked · ", 10000);
        app.WaitText("doubleclick.net — 1", 10000);

        app.ClickButton("Open logs");
        app.WaitText("doubleclick.net");
        app.WaitText("Blocked");
        app.WaitTextContaining("Custom rule");

        app.SelectListItem("Allowed");
        app.WaitText("No matching entries");
        app.WaitTextGone("doubleclick.net");

        app.SelectListItem("Blocked");
        app.WaitText("doubleclick.net");

        app.ClickButton("Back");
        app.WaitText("Local filtering active");
        app.ClickButton("Open statistics");
        app.WaitText("Statistics");
        app.WaitText("Custom rule — 1");
        app.WaitText("Block rate");

        app.ClickButton("Back");
        app.WaitText("Local filtering active");
        app.ClickButton("Open logs");
        app.WaitText("doubleclick.net");
        app.ClickButton("Clear logs");
        app.WaitText("Delete all query logs from this session? This cannot be undone.");
        app.ClickButton("Clear");
        app.WaitTextGone("doubleclick.net");
        app.WaitText("No DNS query logs yet");

        app.ClickButton("Back");
        app.WaitText("Local filtering active");
        app.ClickButton("Stop filtering");
        app.WaitText("Not connected", 15000);
    }

    private static void SendBlockedQuery(string domain)
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        udp.Client.ReceiveTimeout = 4000;
        var query = new List<byte> { 0x42, 0x42, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in domain.Split('.'))
        {
            query.Add((byte)label.Length);
            query.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        query.Add(0);
        query.AddRange([0, 1, 0, 1]);
        udp.Send(query.ToArray(), query.Count, new IPEndPoint(IPAddress.Loopback, 53053));
        var endPoint = new IPEndPoint(IPAddress.Any, 0);
        var reply = udp.Receive(ref endPoint);
        Assert.NotEmpty(reply);
    }
}
