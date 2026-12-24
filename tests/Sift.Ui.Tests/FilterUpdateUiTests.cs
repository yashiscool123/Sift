using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Sift.Ui.Tests;

[Collection(UiCollection.Name)]
public sealed class FilterUpdateUiTests
{
    private static string SeedFilters(int port) => $$"""
        [
          {"Id":"test-a","Name":"Test Good A","Url":"http://127.0.0.1:{{port}}/a.txt","Category":"Test","Enabled":true,"IsBuiltIn":false},
          {"Id":"test-b","Name":"Test Good B","Url":"http://127.0.0.1:{{port}}/b.txt","Category":"Test","Enabled":true,"IsBuiltIn":false},
          {"Id":"test-fail","Name":"Test Fail","Url":"http://127.0.0.1:{{port}}/fail.txt","Category":"Test","Enabled":true,"IsBuiltIn":false},
          {"Id":"test-403","Name":"Test Forbidden","Url":"http://127.0.0.1:{{port}}/forbidden.txt","Category":"Test","Enabled":true,"IsBuiltIn":false},
          {"Id":"test-404","Name":"Test Missing","Url":"http://127.0.0.1:{{port}}/missing.txt","Category":"Test","Enabled":true,"IsBuiltIn":false},
          {"Id":"test-off","Name":"Test Disabled","Url":"http://127.0.0.1:{{port}}/off.txt","Category":"Test","Enabled":false,"IsBuiltIn":false}
        ]
        """;

    [Fact]
    public void FilterPage_UpdateAll_ParallelEnabledOnly_AndShowsRealErrors()
    {
        using var server = new HostsServer();
        using var app = AppSession.Launch(AppSession.SeededSettings, filtersJson: SeedFilters(server.Port));
        app.WaitText("Not connected");

        app.SelectListItem("Filter");
        app.WaitText("SEARCH FILTER LISTS");
        app.WaitText("Test Good A");
        app.ClickButton("Update filter lists");

        app.WaitTextContaining("Updated 2 list(s), 3 failed.", 30000);
        app.WaitTextContaining("Test Fail: Filter update failed: The server returned HTTP 500.", 10000);
        app.WaitFor(() => server.Requests == 5, $"5 enabled list requests, got {server.Requests}", 10000);
        app.WaitFor(() => app.ReadDataFile("filters.json").Contains("HTTP 500"), "failure saved to filters.json");
        app.WaitFor(() => IsEnabled(app.ReadDataFile("filters.json"), "test-403") == false &&
                             IsEnabled(app.ReadDataFile("filters.json"), "test-404") == false,
            "403 and 404 lists disabled in filters.json");
        Assert.True(IsEnabled(app.ReadDataFile("filters.json"), "test-fail"));
    }

    [Fact]
    public void AppStartup_AutoUpdatesEnabledFilters_AndShowsRealErrors()
    {
        using var server = new HostsServer();
        var settings = AppSession.SeededSettings.Replace("\"FilterAutoUpdate\": false", "\"FilterAutoUpdate\": true");
        using var app = AppSession.Launch(settings, filtersJson: SeedFilters(server.Port));
        app.WaitText("Not connected");

        app.SelectListItem("Filter");
        app.WaitText("Test Good A");
        app.WaitTextContaining("Auto-update error: Test Fail: Filter update failed: The server returned HTTP 500.", 30000);
        app.WaitFor(() => server.Requests == 5, $"5 enabled list requests, got {server.Requests}", 10000);
        app.WaitFor(() => IsEnabled(app.ReadDataFile("filters.json"), "test-403") == false &&
                             IsEnabled(app.ReadDataFile("filters.json"), "test-404") == false,
            "403 and 404 lists disabled in filters.json");
        Assert.True(IsEnabled(app.ReadDataFile("filters.json"), "test-fail"));
    }

    private static bool IsEnabled(string json, string id)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.GetProperty("Id").GetString() != id) continue;
            return item.GetProperty("Enabled").GetBoolean();
        }
        return true;
    }

    private sealed class HostsServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private int _requests;

        public HostsServer()
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            Port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }
        public int Requests => Volatile.Read(ref _requests);

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested && _listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); }
                catch (Exception) { break; }
                _ = Task.Run(() => HandleAsync(ctx));
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            try
            {
                var path = ctx.Request.Url?.AbsolutePath ?? "";
                Interlocked.Increment(ref _requests);
                var fail = path.Contains("/fail.txt", StringComparison.Ordinal);
                var forbidden = path.Contains("/forbidden.txt", StringComparison.Ordinal);
                var missing = path.Contains("/missing.txt", StringComparison.Ordinal);
                var body = fail || forbidden || missing ? "error" : "0.0.0.0 ads.test\n0.0.0.0 tracker.test\n";
                var status = forbidden ? 403 : missing ? 404 : fail ? 500 : 200;
                var bytes = Encoding.ASCII.GetBytes(body);
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "text/plain";
                ctx.Response.ContentLength64 = bytes.Length;
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.OutputStream.Close();
            }
            catch (Exception)
            {
                // Test server: a dropped client does not fail the test.
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener.Stop(); } catch { }
            try { _listener.Close(); } catch { }
            _cts.Dispose();
        }
    }
}
