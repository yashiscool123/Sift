using System.Diagnostics;
using System.Text;

namespace Sift.Core.Engine;

/// <summary>Runs the Go DNS helper as a child process with a loopback-only connection.</summary>
public sealed class EngineProcessHost : IDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly StringBuilder _stderr = new();
    private Process? _process;
    private TaskCompletionSource<bool>? _ready;
    private EngineRulesEvent? _lastRules;
    private EngineState _state = EngineState.Stopped;
    private int _port;
    private string? _lastError;
    private bool _stopping;
    private bool _disposed;

    public event Action<EngineEvent>? EventReceived;
    public event EventHandler? StateChanged;

    public EngineState State { get { lock (_gate) return _state; } }
    public int Port { get { lock (_gate) return _port; } }
    public string? LastError { get { lock (_gate) return _lastError; } }
    public EngineRulesEvent? LastRules { get { lock (_gate) return _lastRules; } }

    /// <summary>Find sift-engine.exe: SIFT_ENGINE_PATH, app folder, then the repository helper build.</summary>
    public static string? FindEngine()
    {
        var explicitPath = Environment.GetEnvironmentVariable("SIFT_ENGINE_PATH");
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath)) return explicitPath;

        var local = Path.Combine(AppContext.BaseDirectory, "sift-engine.exe");
        if (File.Exists(local)) return local;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "native", "sift-engine", "bin", "sift-engine.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public async Task<bool> StartAsync(EngineOptions options, string? enginePath = null, CancellationToken ct = default)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await StartCoreAsync(options, enginePath, ct).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private async Task<bool> StartCoreAsync(EngineOptions options, string? enginePath, CancellationToken ct)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_state is EngineState.Starting or EngineState.Running || _process is not null) return false;
        }

        var exe = enginePath ?? FindEngine();
        if (exe is null || !File.Exists(exe))
        {
            Fault("Engine file not found. Build native/sift-engine first (see documentation/windows).");
            return false;
        }

        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in EngineArguments.Build(options)) psi.ArgumentList.Add(arg);

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        process.OutputDataReceived += OnOutput;
        process.ErrorDataReceived += OnError;
        process.Exited += OnExited;

        lock (_gate)
        {
            _stderr.Clear();
            _lastError = null;
            _lastRules = null;
            _port = options.Port;
            _stopping = false;
            _process = process;
            _ready = ready;
            _state = EngineState.Starting;
        }
        RaiseStateChanged();

        try
        {
            if (!process.Start())
            {
                Fault("Engine process did not start.", process);
                return false;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Fault("Engine could not start: " + ex.Message, process);
            return false;
        }

        try
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (InvalidOperationException)
        {
            // The process may exit before async output starts; OnExited or the ready wait handles it.
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            return await ready.Task.WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await StopCoreAsync(raiseStateChanged: false).ConfigureAwait(false);
            Fault("Engine did not become ready in time.");
            return false;
        }
        catch (OperationCanceledException)
        {
            await StopCoreAsync(raiseStateChanged: true).ConfigureAwait(false);
            return false;
        }
    }

    public async Task StopAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync(raiseStateChanged: true).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private async Task StopCoreAsync(bool raiseStateChanged)
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            if (process is null) return;
            _stopping = true;
        }

        try
        {
            if (!process.HasExited)
            {
                try
                {
                    await process.StandardInput.WriteLineAsync("STOP").ConfigureAwait(false);
                    await process.StandardInput.FlushAsync().ConfigureAwait(false);
                }
                catch (IOException) { /* process may already be closing */ }
                catch (ObjectDisposedException) { /* process already exited */ }

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                try
                {
                    await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                    try { await process.WaitForExitAsync().ConfigureAwait(false); } catch (InvalidOperationException) { }
                }
                catch (InvalidOperationException) { /* process already exited */ }
            }
            try { process.WaitForExit(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }
        finally
        {
            var stateChanged = false;
            lock (_gate)
            {
                if (ReferenceEquals(_process, process))
                {
                    _process = null;
                    _ready = null;
                    _stopping = false;
                    if (_state is EngineState.Running or EngineState.Starting)
                    {
                        _state = EngineState.Stopped;
                        stateChanged = true;
                    }
                }
            }
            Detach(process);
            try { process.Dispose(); } catch (InvalidOperationException) { }
            if (raiseStateChanged && stateChanged) RaiseStateChanged();
        }
    }

    public async Task<bool> RestartAsync(EngineOptions options, string? enginePath = null, CancellationToken ct = default)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            lock (_gate) ObjectDisposedException.ThrowIf(_disposed, this);
            await StopCoreAsync(raiseStateChanged: true).ConfigureAwait(false);
            return await StartCoreAsync(options, enginePath, ct).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <summary>Restarts only if the engine is still running, so a queued refresh cannot undo a user stop.</summary>
    public async Task<bool> RestartIfRunningAsync(EngineOptions options, string? enginePath = null, CancellationToken ct = default)
    {
        await _lifecycle.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_state != EngineState.Running || _process is null) return false;
            }
            await StopCoreAsync(raiseStateChanged: true).ConfigureAwait(false);
            return await StartCoreAsync(options, enginePath, ct).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private void OnOutput(object sender, DataReceivedEventArgs e)
    {
        var evt = EngineLineParser.Parse(e.Data);
        if (evt is null) return;

        TaskCompletionSource<bool>? ready = null;
        var stateChanged = false;
        lock (_gate)
        {
            if (!ReferenceEquals(sender, _process)) return;
            if (evt is EngineRulesEvent rules) _lastRules = rules;
            if (evt is EngineReadyEvent)
            {
                if (_stopping) return;
                SetState(EngineState.Running);
                ready = _ready;
                stateChanged = true;
            }
        }
        ready?.TrySetResult(true);
        if (stateChanged) RaiseStateChanged();
        EventReceived?.Invoke(evt);
    }

    private void OnError(object sender, DataReceivedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Data)) return;
        lock (_gate)
        {
            if (ReferenceEquals(sender, _process))
            {
                if (_stderr.Length > 0) _stderr.Append(" | ");
                _stderr.Append(e.Data.Trim());
                if (_stderr.Length > 600) _stderr.Remove(0, _stderr.Length - 600);
            }
        }
    }

    private void OnExited(object? sender, EventArgs e)
    {
        if (sender is not Process process) return;
        TaskCompletionSource<bool>? ready;
        var faulted = false;
        lock (_gate)
        {
            if (!ReferenceEquals(sender, _process)) return;
            ready = _ready;
            if (!_stopping)
            {
                _process = null;
                _ready = null;
                var detail = _stderr.Length > 0 ? " " + _stderr.ToString().Trim() : "";
                _lastError = "Engine stopped unexpectedly." + detail;
                SetState(EngineState.Faulted);
                faulted = true;
            }
        }
        ready?.TrySetResult(false);
        if (!faulted) return;
        ThreadPool.QueueUserWorkItem(_ => CleanupExitedProcess(process));
        RaiseStateChanged();
    }

    private void CleanupExitedProcess(Process process)
    {
        try { process.WaitForExit(); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        Detach(process);
        try { process.Dispose(); } catch (InvalidOperationException) { }
    }

    private void Fault(string message, Process? process = null)
    {
        TaskCompletionSource<bool>? ready;
        lock (_gate)
        {
            _lastError = message;
            SetState(EngineState.Faulted);
            ready = _ready;
            if (process is not null && ReferenceEquals(_process, process))
            {
                _process = null;
                _ready = null;
            }
        }
        if (process is not null)
        {
            Detach(process);
            try { process.Dispose(); } catch (InvalidOperationException) { }
        }
        ready?.TrySetResult(false);
        RaiseStateChanged();
    }

    private void Detach(Process process)
    {
        process.OutputDataReceived -= OnOutput;
        process.ErrorDataReceived -= OnError;
        process.Exited -= OnExited;
    }

    private void SetState(EngineState state) => _state = state;

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        try
        {
            StopAsync().GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            // App exit must not fail.
        }
        EventReceived = null;
        StateChanged = null;
    }
}
