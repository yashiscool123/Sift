using System.IO;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Core.Vpn;
using Sift.Desktop.Services;

namespace Sift.Desktop.Infrastructure;

/// <summary>Holds the loaded settings and rule store. Save() writes to disk and notifies listeners.</summary>
public sealed class AppState
{
    private readonly SettingsStore _settingsStore;

    public AppState(SettingsStore? settingsStore = null, RuleStore? ruleStore = null)
    {
        _settingsStore = settingsStore ?? new SettingsStore();
        RuleStore = ruleStore ?? new RuleStore();
        Settings = _settingsStore.Load();
        VpnStore = new VpnServerStore();
        VpnCatalog = new VpnCatalogService();
        Engine.EventReceived += OnEngineEvent;
    }

    public QuerySession Queries { get; } = new();
    public VpnServerStore VpnStore { get; }
    public VpnCatalogService VpnCatalog { get; }
    public VpnConnectionService Vpn { get; } = new();

    private void OnEngineEvent(EngineEvent evt)
    {
        if (evt is EngineQueryEvent query) Queries.Add(query);
    }

    public AppSettings Settings { get; }
    public RuleStore RuleStore { get; }
    public EngineProcessHost Engine { get; } = new();
    public event Action? SettingsChanged;

    public void Save()
    {
        _settingsStore.Save(Settings);
        SettingsChanged?.Invoke();
    }

    /// <summary>Writes the current Domain Rules and starts the loopback test engine.</summary>
    public async Task<bool> StartLocalEngineAsync(int port = EngineOptions.DefaultPort)
    {
        try
        {
            EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var options = EngineOptions.FromSettings(Settings, AppPaths.EngineRulesFile, port);
        var started = await Engine.StartAsync(options).ConfigureAwait(false);
        if (started) Queries.Clear();
        return started;
    }

    /// <summary>Restarts a running local test engine with the current settings and rules.</summary>
    public async Task<bool> RefreshEngineIfRunningAsync()
    {
        if (Engine.State != EngineState.Running) return false;
        try
        {
            EngineRuleFile.Write(AppPaths.EngineRulesFile, RuleStore.Load());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var options = EngineOptions.FromSettings(Settings, AppPaths.EngineRulesFile, Engine.Port);
        return await Engine.RestartAsync(options).ConfigureAwait(false);
    }

    /// <summary>Fire-and-forget engine refresh for overlays that close before the restart finishes.</summary>
    public void RefreshEngineInBackground()
    {
        if (Engine.State != EngineState.Running) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshEngineIfRunningAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The engine state exposes the error.
            }
        });
    }

    public Task StopLocalEngineAsync() => Engine.StopAsync();

    public void StopEngineOnExit() => Engine.Dispose();

    public void StopVpnOnExit() => Vpn.StopOnExit();

    public void ResetSettings()
    {
        var fresh = new AppSettings { OnboardingCompleted = Settings.OnboardingCompleted };
        foreach (var property in typeof(AppSettings).GetProperties())
        {
            if (property.CanWrite) property.SetValue(Settings, property.GetValue(fresh));
        }
        Save();
    }
}
