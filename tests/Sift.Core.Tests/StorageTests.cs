using Sift.Core.Models;
using Sift.Core.Storage;

namespace Sift.Core.Tests;

public class StorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SiftTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void SettingsStore_MissingFile_ReturnsDefaults()
    {
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var settings = store.Load();
        Assert.False(settings.OnboardingCompleted);
        Assert.Equal(ThemeMode.System, settings.ThemeMode);
        Assert.Equal("system", settings.DnsProviderId);
        Assert.Empty(settings.MlExceptions);
    }

    [Fact]
    public void SettingsStore_SaveAndLoad_RoundTrips()
    {
        var path = Path.Combine(_dir, "settings.json");
        var store = new SettingsStore(path);
        var settings = new AppSettings
        {
            OnboardingCompleted = true,
            ThemeMode = ThemeMode.Oled,
            AccentPreset = AccentPreset.Blue,
            MlEnabled = true,
            MlExceptions = ["example.com"],
            DnsResponseType = DnsResponseType.CustomIp,
            CustomBlockIp = "0.0.0.0",
        };
        store.Save(settings);

        var loaded = new SettingsStore(path).Load();
        Assert.True(loaded.OnboardingCompleted);
        Assert.Equal(ThemeMode.Oled, loaded.ThemeMode);
        Assert.Equal(AccentPreset.Blue, loaded.AccentPreset);
        Assert.True(loaded.MlEnabled);
        Assert.Equal(["example.com"], loaded.MlExceptions);
        Assert.Equal(DnsResponseType.CustomIp, loaded.DnsResponseType);
    }

    [Fact]
    public void SettingsStore_CorruptFile_ReturnsDefaults()
    {
        var path = Path.Combine(_dir, "settings.json");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(path, "{ not valid json");
        var settings = new SettingsStore(path).Load();
        Assert.False(settings.OnboardingCompleted);
    }

    [Fact]
    public void RuleStore_SaveAndLoad_RoundTrips()
    {
        var path = Path.Combine(_dir, "rules.json");
        var store = new RuleStore(path);
        var rule = new DomainRule { List = RuleListKind.Whitelist, Type = "HOST-SUFFIX", Param = "example.com", Policy = "DIRECT" };
        store.Save([rule]);

        var loaded = new RuleStore(path).Load();
        var item = Assert.Single(loaded);
        Assert.Equal(RuleListKind.Whitelist, item.List);
        Assert.Equal("example.com", item.Param);
        Assert.Equal("HOST-SUFFIX,example.com,DIRECT", item.RuleLine);
    }

    [Fact]
    public void RuleStore_MissingFile_ReturnsEmptyList()
    {
        var store = new RuleStore(Path.Combine(_dir, "rules.json"));
        Assert.Empty(store.Load());
    }
}
