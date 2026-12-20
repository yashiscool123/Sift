using System.IO;
using Sift.Core.Browser;
using Sift.Core.HttpsFiltering;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

public sealed record HttpsFilteringStatus(
    bool Enabled, bool CertInstalled, int Port, int BlockedCount, int RequestCount,
    string Status, string Thumbprint, bool SystemProxySet);

/// <summary>Runs the local HTTPS filtering proxy and manages the user root certificate and Windows proxy.</summary>
public sealed class HttpsFilteringRuntime
{
    private readonly AppState _app;
    private HttpsProxyServer? _proxy;
    private CertificateAuthority? _ca;

    public HttpsFilteringRuntime(AppState app) => _app = app;

    public HttpsFilteringConfig LoadConfig() => JsonFileStore.Load(AppPaths.HttpsFilteringFile, () => new HttpsFilteringConfig());

    public HttpsFilteringStatus GetStatus()
    {
        var config = LoadConfig();
        var caInstalled = false;
        try
        {
            var ca = _ca ?? (File.Exists(AppPaths.HttpsCaFile) ? CertificateAuthority.LoadOrCreate(AppPaths.HttpsCaFile) : null);
            caInstalled = ca?.IsInstalledInCurrentUserRoot() == true;
            if (ca is not null) _ca = ca;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            caInstalled = false;
        }
        var running = _proxy?.IsRunning == true;
        var status = running ? RunningStatus(config.Port) : config.Status;
        if (string.IsNullOrWhiteSpace(status))
            status = config.Enabled ? "Filtering is scheduled but the proxy is not running in this session. Enable again." : "HTTPS filtering is off.";
        return new HttpsFilteringStatus(
            running,
            caInstalled,
            config.Port,
            _proxy?.BlockedCount ?? 0,
            _proxy?.RequestCount ?? 0,
            status,
            _ca?.Thumbprint ?? "",
            SystemProxyManager.IsSystemProxyPointingTo(config.Port));
    }

    public async Task<SystemActionResult> EnableAsync(int port = 8877)
    {
        if (_proxy?.IsRunning == true) return new SystemActionResult(true, "HTTPS filtering is already on.");
        try
        {
            _ca = CertificateAuthority.LoadOrCreate(AppPaths.HttpsCaFile);
            _ca.InstallInCurrentUserRoot();
            var proxy = new HttpsProxyServer(port, _ca, BuildFilter);
            proxy.Start();
            _proxy = proxy;
            SystemProxyManager.BackupAndEnable(proxy.Port);
            SaveConfig(new HttpsFilteringConfig
            {
                Enabled = true,
                Port = proxy.Port,
                Status = RunningStatus(proxy.Port),
                UpdatedUtc = DateTimeOffset.UtcNow,
            });
            await Task.CompletedTask.ConfigureAwait(false);
            return new SystemActionResult(true, $"HTTPS filtering started on 127.0.0.1:{proxy.Port}. Root certificate is trusted for the current user and Windows proxy is set. URL filtering: browser rules, enabled compiled filter lists, and Domain Rules.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException or System.Net.Sockets.SocketException or InvalidOperationException)
        {
            StopInternal(restoreProxy: true, "Start failed: " + ex.Message);
            return new SystemActionResult(false, "HTTPS filtering could not start: " + ex.Message);
        }
    }

    public SystemActionResult Disable()
    {
        StopInternal(restoreProxy: true, "HTTPS filtering is off. Windows proxy was restored.");
        return new SystemActionResult(true, "HTTPS filtering stopped and Windows proxy restored.");
    }

    public SystemActionResult RemoveCertificate()
    {
        if (_proxy?.IsRunning == true) StopInternal(restoreProxy: true, "HTTPS filtering stopped.");
        try
        {
            var ca = _ca ?? (File.Exists(AppPaths.HttpsCaFile) ? CertificateAuthority.LoadOrCreate(AppPaths.HttpsCaFile) : null);
            ca?.RemoveFromCurrentUserRoot();
            _ca = null;
            try { if (File.Exists(AppPaths.HttpsCaFile)) File.Delete(AppPaths.HttpsCaFile); } catch (IOException) { }
            SaveConfig(new HttpsFilteringConfig { Enabled = false, Port = LoadConfig().Port, Status = "Root certificate removed from CurrentUser Root.", UpdatedUtc = DateTimeOffset.UtcNow });
            return new SystemActionResult(true, "Sift root certificate removed from the current user trusted root store.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            return new SystemActionResult(false, "Could not remove the certificate: " + ex.Message);
        }
    }

    public void StopOnExit()
    {
        var config = LoadConfig();
        if (_proxy?.IsRunning == true || SystemProxyManager.TryLoadBackup() is not null)
            StopInternal(restoreProxy: true, "HTTPS filtering stopped when Sift closed.");
        else if (config.Enabled)
            SaveConfig(new HttpsFilteringConfig { Enabled = false, Port = config.Port, Status = "HTTPS filtering is off.", UpdatedUtc = DateTimeOffset.UtcNow });
    }

    private void StopInternal(bool restoreProxy, string status)
    {
        try
        {
            _proxy?.Dispose();
            _proxy = null;
        }
        catch (Exception)
        {
            // Stop is best effort.
        }
        if (restoreProxy)
        {
            try { SystemProxyManager.Restore(); } catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        }
        var port = LoadConfig().Port;
        try
        {
            SaveConfig(new HttpsFilteringConfig { Enabled = false, Port = port, Status = status, UpdatedUtc = DateTimeOffset.UtcNow });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Status persistence is best effort.
        }
    }

    private void SaveConfig(HttpsFilteringConfig config)
    {
        try { JsonFileStore.Save(AppPaths.HttpsFilteringFile, config); } catch (IOException) { }
    }

    private static string RunningStatus(int port) =>
        $"Running on 127.0.0.1:{port}. Windows proxy points to Sift. URL filtering: browser rules, enabled compiled filter lists, and Domain Rules.";

    private BrowserRequestFilter BuildFilter()
    {
        var rules = BrowserRuleSet.LoadFile(FindBrowserRulesFile());
        var blocked = _app.RuleStore.Load()
            .Where(r => r.Enabled && r.List == RuleListKind.Blocklist && r.Type is "HOST-SUFFIX" or "HOST")
            .Select(r => r.Param);
        var compiled = _app.Filters.EnabledDomains();
        return new BrowserRequestFilter(rules, blocked, compiled.Domains, compiled.CompiledListCount);
    }

    private static string FindBrowserRulesFile()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Assets", "browser_rules.json");
        if (File.Exists(local)) return local;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "app", "src", "main", "assets", "browser", "browser_rules.json");
            if (File.Exists(candidate)) return candidate;
        }
        return local;
    }
}
