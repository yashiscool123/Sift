using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Sift.Core.Engine;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

/// <summary>Local named-pipe automation endpoint with bearer-token authorization (Windows equivalent of Android Tasker intents).</summary>
public sealed class AutomationService : IDisposable
{
    public const string PipeName = "Sift.Automation";
    private readonly AppState _app;
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public AutomationService(AppState app)
    {
        _app = app;
        if (app.Settings.AutomationEnabled && string.IsNullOrWhiteSpace(app.Settings.AutomationToken))
        {
            app.Settings.AutomationToken = GenerateToken();
            app.Save();
        }
        _ = Task.Run(ListenAsync);
    }

    public static string GenerateToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    private async Task ListenAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);
                await HandleClientAsync(server, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                try { await Task.Delay(500, _cts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var reader = new StreamReader(server, Encoding.UTF8, false, 2048, leaveOpen: true);
        using var writer = new StreamWriter(server, new UTF8Encoding(false), 2048, leaveOpen: true) { AutoFlush = true };
        string? line;
        try
        {
            line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (line is null) return;
        var reply = await ExecuteAsync(line, timeout.Token).ConfigureAwait(false);
        try
        {
            await writer.WriteLineAsync(reply.AsMemory(), timeout.Token).ConfigureAwait(false);
            await writer.FlushAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException) { }
    }

    private static bool VerifyToken(string expected, string supplied)
    {
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(supplied)) return false;
        var a = Encoding.UTF8.GetBytes(expected);
        var b = Encoding.UTF8.GetBytes(supplied);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public async Task<string> ExecuteAsync(string? line, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(line)) return "ERR empty request";
        var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return "ERR usage: <COMMAND> <TOKEN>";
        var command = parts[0].ToUpperInvariant();
        var token = parts[1];
        if (!_app.Settings.AutomationEnabled) return "ERR automation is disabled in Sift settings";
        if (!VerifyToken(_app.Settings.AutomationToken, token)) return "ERR unauthorized";
        _app.DebugLog("AUTOMATION command " + command);

        switch (command)
        {
            case "STATUS":
                return $"OK state={_app.Engine.State} port={_app.Engine.Port} queries={_app.Queries.Count} blocked={_app.Queries.BlockedCount}";
            case "START":
                if (_app.Engine.State == EngineState.Running) return "OK already running";
                if (_app.Engine.State == EngineState.Starting) return "OK starting";
                var started = await _app.StartLocalTunnelAsync().ConfigureAwait(false);
                return started.Success
                    ? $"OK started on {EngineOptions.DefaultHost}:{_app.Engine.Port}" + (_app.LocalTunnelActive ? " with local DNS tunnel" : "")
                    : "ERR engine start failed: " + started.Message;
            case "STOP":
                await _app.StopLocalTunnelAsync().ConfigureAwait(false);
                return "OK stopped";
            case "TOGGLE":
                if (_app.Engine.State == EngineState.Running)
                {
                    await _app.StopLocalTunnelAsync().ConfigureAwait(false);
                    return "OK stopped";
                }
                if (_app.Engine.State == EngineState.Starting) return "OK starting";
                var toggled = await _app.StartLocalTunnelAsync().ConfigureAwait(false);
                return toggled.Success
                    ? $"OK started on {EngineOptions.DefaultHost}:{_app.Engine.Port}" + (_app.LocalTunnelActive ? " with local DNS tunnel" : "")
                    : "ERR engine start failed: " + toggled.Message;
            case "START_PROXY":
                _app.Settings.ProxyVpnMode = true;
                _app.Save();
                if (_app.Engine.State != EngineState.Running)
                {
                    var proxyStarted = await _app.StartLocalTunnelAsync().ConfigureAwait(false);
                    if (!proxyStarted.Success) return "ERR proxy filtering start failed: " + proxyStarted.Message;
                    _app.RefreshEngineInBackground();
                }
                return "OK proxy filtering on";
            case "STOP_PROXY":
                _app.Settings.ProxyVpnMode = false;
                _app.Save();
                await _app.StopLocalTunnelAsync().ConfigureAwait(false);
                return "OK proxy filtering off";
            case "TOGGLE_PROXY":
                if (_app.Settings.ProxyVpnMode) goto case "STOP_PROXY";
                goto case "START_PROXY";
            default:
                return "ERR unknown command " + command +
                    " (use STATUS, START, STOP, TOGGLE, START_PROXY, STOP_PROXY, TOGGLE_PROXY)";
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }
}
