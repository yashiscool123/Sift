using System.Diagnostics;
using System.Text.Json;
using Sift.Core.Engine;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;

namespace Sift.Service;

/// <summary>Runs the DNS engine as SYSTEM, applies system DNS and restores it on disable or stop.</summary>
public sealed class ServiceWorker
{
    private readonly CancellationTokenSource _cts = new();
    private readonly object _engineSync = new();
    private TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Process? _engine;
    private volatile bool _restoreDnsOnStop = true;
    private volatile bool _running;
    private ServiceConfig? _config;
    private readonly TaskCompletionSource<bool> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Completion => _completion.Task;
    public bool IsRunning => _running;

    public bool Start()
    {
        try
        {
            _config = JsonFileStore.Load(MachinePaths.ServiceConfigFile, () => new ServiceConfig());
            if (_config.EngineExePath.Length == 0 || !File.Exists(_config.EngineExePath))
            {
                WriteStatus("Error", "DNS engine executable not found: " + _config.EngineExePath);
                _completion.TrySetResult(false);
                return false;
            }
            _running = true;
            _ = Task.Run(RunAsync);
            return true;
        }
        catch (Exception ex)
        {
            WriteStatus("Error", "Service start failed: " + ex.Message);
            _completion.TrySetResult(false);
            return false;
        }
    }

    public void RequestStop(bool restoreDns)
    {
        _restoreDnsOnStop = restoreDns;
        _cts.Cancel();
    }

    private async Task RunAsync()
    {
        var config = _config!;
        try
        {
            Log($"Service starting. Port={config.Engine.Port}, protection={config.ProtectionEnabled}");
            var firstReady = await StartEngineWithRetryAsync(config, _cts.Token).ConfigureAwait(false);
            if (!firstReady)
            {
                WriteStatus("Error", "DNS engine did not become ready.");
                await StopEngineAsync().ConfigureAwait(false);
                _running = false;
                return;
            }
            if (config.ProtectionEnabled)
            {
                try
                {
                    await DnsManager.EnsureBackupAndApplyAsync().ConfigureAwait(false);
                    WriteStatus("Running", $"DNS engine ready on 127.0.0.1:{config.Engine.Port}; system DNS points to loopback.");
                }
                catch (Exception ex)
                {
                    WriteStatus("Error", $"DNS engine is running, but system DNS could not be set: {ex.Message}");
                }
            }
            else
            {
                WriteStatus("Running", $"DNS engine ready on 127.0.0.1:{config.Engine.Port}; system DNS is not changed.");
            }
            Log("Service running.");
            try
            {
                await Task.Delay(Timeout.Infinite, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Normal stop.
            }
        }
        catch (Exception ex)
        {
            Log("Worker error: " + ex);
            WriteStatus("Error", "Service worker error: " + ex.Message);
        }
        finally
        {
            await StopEngineAsync().ConfigureAwait(false);
            if (_restoreDnsOnStop && _config?.ProtectionEnabled == true)
            {
                try
                {
                    await DnsManager.RestoreSystemAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Log("DNS restore error: " + ex.Message);
                }
            }
            WriteStatus("Stopped", _restoreDnsOnStop ? "Service stopped; DNS restored." : "Service stopped for shutdown; DNS backup kept for reboot recovery.");
            Log("Service stopped.");
            _running = false;
            _completion.TrySetResult(true);
        }
    }

    private async Task<bool> StartEngineWithRetryAsync(ServiceConfig config, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await StopEngineAsync().ConfigureAwait(false);
                var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (_engineSync) _ready = ready;
                var psi = new ProcessStartInfo(config.EngineExePath)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                foreach (var arg in EngineArguments.Build(config.Engine)) psi.ArgumentList.Add(arg);
                var process = new Process { StartInfo = psi };
                process.OutputDataReceived += (_, e) => OnEngineLine(process, e.Data);
                process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Log("engine: " + e.Data.Trim()); };
                process.Start();
                var discarded = false;
                lock (_engineSync)
                {
                    if (ct.IsCancellationRequested) discarded = true;
                    else _engine = process;
                }
                if (discarded)
                {
                    try { process.Kill(true); } catch (Exception) { }
                    process.Dispose();
                    return false;
                }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                var exitTask = process.WaitForExitAsync(timeout.Token);
                var timeoutTask = Task.Delay(Timeout.Infinite, timeout.Token);
                var completed = await Task.WhenAny(ready.Task, exitTask, timeoutTask).ConfigureAwait(false);
                if (completed == ready.Task && ready.Task.IsCompletedSuccessfully && ready.Task.Result)
                {
                    timeout.Cancel();
                    _ = Task.Run(() => MonitorEngineAsync(process, config, ct));
                    return true;
                }
                Log("Engine did not become ready; retrying.");
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log("Engine start error: " + ex.Message);
            }
            try { await Task.Delay(3000, ct).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
        }
        return false;
    }

    private async Task MonitorEngineAsync(Process process, ServiceConfig config, CancellationToken ct)
    {
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (ct.IsCancellationRequested) return;
        Log("Engine exited unexpectedly; restarting.");
        WriteStatus("Error", "DNS engine stopped unexpectedly. Restarting…");
        if (await StartEngineWithRetryAsync(config, ct).ConfigureAwait(false) && config.ProtectionEnabled)
        {
            WriteStatus("Running", $"DNS engine restarted on 127.0.0.1:{config.Engine.Port}; system DNS points to loopback.");
        }
    }

    private void OnEngineLine(Process source, string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        Log("engine: " + line);
        if (!line.StartsWith("READY ", StringComparison.Ordinal)) return;
        lock (_engineSync)
        {
            if (ReferenceEquals(_engine, source)) _ready.TrySetResult(true);
        }
    }

    private async Task StopEngineAsync()
    {
        Process? process;
        lock (_engineSync)
        {
            process = _engine;
            _engine = null;
        }
        if (process is null) return;
        try
        {
            if (!process.HasExited)
            {
                await process.StandardInput.WriteLineAsync("STOP").ConfigureAwait(false);
                await process.StandardInput.FlushAsync().ConfigureAwait(false);
                using var cts = new CancellationTokenSource(4000);
                try { await process.WaitForExitAsync(cts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { try { process.Kill(true); } catch (Exception) { } }
            }
        }
        catch (Exception)
        {
            try { if (!process.HasExited) process.Kill(true); } catch (Exception) { }
        }
        process.Dispose();
    }

    private static void WriteStatus(string state, string message)
    {
        try
        {
            JsonFileStore.Save(MachinePaths.ServiceStatusFile, new ServiceStatus
            {
                State = state,
                Message = message,
                Port = 0,
                UpdatedUtc = DateTimeOffset.UtcNow,
            });
        }
        catch (Exception)
        {
            // Status write is best effort.
        }
    }

    private static void Log(string message)
    {
        try
        {
            var dir = Path.GetDirectoryName(MachinePaths.ServiceLogFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var info = new FileInfo(MachinePaths.ServiceLogFile);
            if (info.Exists && info.Length > 1024 * 1024) File.Delete(MachinePaths.ServiceLogFile);
            File.AppendAllText(MachinePaths.ServiceLogFile, $"{DateTimeOffset.Now:O} {message}\n");
        }
        catch (Exception)
        {
            // Logging must not stop the service.
        }
    }
}
