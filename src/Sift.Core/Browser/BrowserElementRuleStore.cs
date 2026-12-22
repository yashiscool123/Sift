using Sift.Core.Storage;

namespace Sift.Core.Browser;

public sealed class BrowserElementRule
{
    public string Domain { get; set; } = "";
    public string Selector { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Line => $"{Domain} · {Selector}";
}

/// <summary>Stores custom CSS element-hiding rules picked in the in-app browser.</summary>
public sealed class BrowserElementRuleStore
{
    private readonly object _gate = new();
    private readonly string _path;

    public BrowserElementRuleStore(string? path = null) => _path = path ?? AppPaths.ElementRulesFile;

    public List<BrowserElementRule> Load()
    {
        lock (_gate)
        {
            try { return JsonFileStore.Load(_path, () => new List<BrowserElementRule>()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                return [];
            }
        }
    }

    public bool Add(string rawDomain, string selector)
    {
        var domain = NormalizeDomain(rawDomain);
        var clean = (selector ?? "").Trim();
        if (domain.Length == 0 || clean.Length == 0 || clean.Length > 1000) return false;
        lock (_gate)
        {
            var rules = JsonFileStore.Load(_path, () => new List<BrowserElementRule>());
            if (rules.Any(r => string.Equals(r.Domain, domain, StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(r.Selector, clean, StringComparison.Ordinal)))
                return false;
            rules.Add(new BrowserElementRule { Domain = domain, Selector = clean, CreatedUtc = DateTimeOffset.UtcNow });
            JsonFileStore.Save(_path, rules);
            return true;
        }
    }

    public bool Remove(string rawDomain, string selector)
    {
        var domain = NormalizeDomain(rawDomain);
        lock (_gate)
        {
            var rules = JsonFileStore.Load(_path, () => new List<BrowserElementRule>());
            var removed = rules.RemoveAll(r =>
                string.Equals(r.Domain, domain, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.Selector, selector, StringComparison.Ordinal)) > 0;
            if (removed) JsonFileStore.Save(_path, rules);
            return removed;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            try { JsonFileStore.Save(_path, new List<BrowserElementRule>()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    public IReadOnlyList<string> SelectorsForHost(string host)
    {
        var h = NormalizeDomain(host);
        if (h.Length == 0) return [];
        var rules = Load();
        return rules.Where(r =>
                h.Equals(r.Domain, StringComparison.OrdinalIgnoreCase) ||
                h.EndsWith("." + r.Domain, StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Selector)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public static string NormalizeDomain(string? raw)
    {
        var value = (raw ?? "").Trim().ToLowerInvariant();
        if (value.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(value, UriKind.Absolute, out var uri)) value = uri.Host;
        var slash = value.IndexOf('/');
        if (slash >= 0) value = value[..slash];
        var colon = value.IndexOf(':');
        if (colon >= 0) value = value[..colon];
        return value.Trim('.');
    }
}
