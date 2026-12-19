using Sift.Core.Models;
using Sift.Core.Storage;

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
    }

    public AppSettings Settings { get; }
    public RuleStore RuleStore { get; }
    public event Action? SettingsChanged;

    public void Save()
    {
        _settingsStore.Save(Settings);
        SettingsChanged?.Invoke();
    }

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
