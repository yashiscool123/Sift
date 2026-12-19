using Sift.Core.Models;

namespace Sift.Core.Storage;

public sealed class SettingsStore
{
    private readonly string _path;

    public SettingsStore(string? path = null) => _path = path ?? AppPaths.SettingsFile;

    public AppSettings Load() => JsonFileStore.Load(_path, () => new AppSettings());

    public void Save(AppSettings settings) => JsonFileStore.Save(_path, settings);
}

public sealed class RuleStore
{
    private readonly string _path;

    public RuleStore(string? path = null) => _path = path ?? AppPaths.RulesFile;

    public List<DomainRule> Load()
    {
        var rules = JsonFileStore.Load(_path, () => new List<DomainRule>());
        // Drop unreadable entries instead of failing the whole list.
        return rules.Where(r => r is not null && !string.IsNullOrWhiteSpace(r.Id) && !string.IsNullOrWhiteSpace(r.Param)).ToList();
    }

    public void Save(IEnumerable<DomainRule> rules) => JsonFileStore.Save(_path, rules.ToList());
}
