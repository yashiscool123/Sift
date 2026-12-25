using System.Diagnostics;
using System.IO;
using System.Text;
using Sift.Core.Engine;

namespace Sift.Desktop.Services;

/// <summary>Runs sift-engine.exe as a loopback HTTP proxy that forwards to one proxy server.</summary>
internal sealed class VpnProxyConnector
{
    private Process? _process;
    private string? _tempDir;

    public async Task<(string? Error, int Port)> ConnectAsync(string protocol, string configJson, CancellationToken ct)
    {
        Stop();
        var engine = EngineProcessHost.FindEngine();
        if (engine is null) return ("sift-engine.exe was not found. Build the helper first.", 0);

        var dir = Path.Combine(Path.GetTempPath(), "Sift", "proxy-" + Guid.NewGuid().ToString("N"));
        var configPath = Path.Combine(dir, "proxy.json");
        try
        {
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(configPath, configJson, new UTF8Encoding(false), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDeleteDirectory(dir);
            return ("Could not write the proxy config: " + ex.Message, 0);
        }

        var ready = new TaskCompletionSource<(string? Error, int Port)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var log = new StringBuilder();
        var gate = new object();
        void Append(string? line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            lock (gate)
            {
                if (log.Length < 3000) log.AppendLine(line.Trim());
            }
        }

        Process? process;
        try
        {
            var psi = new ProcessStartInfo(engine)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            psi.ArgumentList.Add("-proxy-protocol");
            psi.ArgumentList.Add(protocol);
            psi.ArgumentList.Add("-proxy-config");
            psi.ArgumentList.Add(configPath);
            psi.ArgumentList.Add("-proxy-listen");
            psi.ArgumentList.Add("127.0.0.1:0");
            process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null) return;
                const string prefix = "PROXY_READY ";
                var line = e.Data.Trim();
                if (line.StartsWith(prefix, StringComparison.Ordinal) &&
                    int.TryParse(line[prefix.Length..].Split(':')[^1], out var port) && port > 0)
                {
                    ready.TrySetResult((null, port));
                }
                else
                {
                    Append(line);
                }
            };
            process.ErrorDataReceived += (_, e) => Append(e.Data);
            process.Exited += (_, _) =>
            {
                string detail;
                lock (gate) detail = log.ToString().Trim();
                ready.TrySetResult((detail.Length > 0 ? "Proxy helper stopped: " + LastLine(detail) : "Proxy helper stopped before it was ready.", 0));
            };
            if (!process.Start())
            {
                process.Dispose();
                TryDeleteDirectory(dir);
                return ("Could not start the proxy helper.", 0);
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            TryDeleteDirectory(dir);
            return ("Could not start the proxy helper: " + ex.Message, 0);
        }

        (string? Error, int Port) result;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(15000);
            try
            {
                result = await ready.Task.WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                result = (ct.IsCancellationRequested
                    ? "Proxy connection was cancelled."
                    : "The proxy helper did not become ready in time.", 0);
            }
            catch (TimeoutException)
            {
                result = ("The proxy helper did not become ready in time.", 0);
            }
        }

        if (result.Error is not null || result.Port <= 0 || process.HasExited)
        {
            VpnProcessRunner.TryKill(process);
            try { process.Dispose(); } catch (Exception) { /* best effort */ }
            TryDeleteDirectory(dir);
            return (result.Error ?? "The proxy helper stopped before it was ready.", 0);
        }

        _process = process;
        _tempDir = dir;
        return result;
    }

    public void Stop()
    {
        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.StandardInput.WriteLine("STOP");
                    _process.StandardInput.Flush();
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException) { }
            VpnProcessRunner.TryKill(_process);
            try { _process.Dispose(); } catch (Exception) { /* best effort */ }
            _process = null;
        }
        if (_tempDir is not null)
        {
            TryDeleteDirectory(_tempDir);
            _tempDir = null;
        }
    }

    public void StopOnExit() => Stop();

    private static string LastLine(string text)
    {
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return lines.Length == 0 ? "" : lines[^1].Trim();
    }

    private static void TryDeleteDirectory(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch (Exception) { /* best effort */ }
    }
}
