using Sift.Core.Storage;

namespace Sift.Core.Vpn;

/// <summary>Persistent VPN server database with catalog merge and non-working server purge.</summary>
public sealed class VpnServerStore
{
    private readonly string _path;

    public VpnServerStore(string? path = null) => _path = path ?? AppPaths.VpnServersFile;

    public List<VpnServer> Load() => JsonFileStore.Load(_path, () => new List<VpnServer>());

    public void Save(IEnumerable<VpnServer> servers) => JsonFileStore.Save(_path, servers.ToList());

    /// <summary>Merges a live catalog into the saved database. Missing entries get a catalog reason; their scan state is kept.</summary>
    public static List<VpnServer> Merge(
        IEnumerable<VpnServer> existing,
        IEnumerable<VpnServer> fetched)
    {
        var oldList = existing.ToList();
        var newList = fetched.ToList();
        var fetchedSources = newList
            .Select(s => NormalizeSource(s.Source))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var oldById = oldList
            .Where(s => Key(s).Length > 0)
            .GroupBy(Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var merged = new List<VpnServer>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var server in newList)
        {
            var key = Key(server);
            if (key.Length == 0 || !seen.Add(key)) continue;
            if (oldById.TryGetValue(key, out var cached) &&
                cached.IP == server.IP &&
                cached.LastCheckedUtc is not null)
            {
                server.IsOnline = cached.IsOnline;
                server.LatencyMs = cached.LatencyMs;
                server.ScanNote = cached.ScanNote;
                server.LastCheckedUtc = cached.LastCheckedUtc;
            }
            merged.Add(server);
        }

        foreach (var old in oldList)
        {
            var key = Key(old);
            if (key.Length == 0 || !seen.Add(key)) continue;
            if (old.IsImportedProfile)
            {
                old.CatalogNote = "";
            }
            else if (fetchedSources.Count == 0 || fetchedSources.Contains(NormalizeSource(old.Source)))
            {
                var label = NormalizeSource(old.Source) switch
                {
                    VpnServer.PublicVpnListSource => "PublicVPNList",
                    VpnServer.PublicVpnListAllSource => "PublicVPNList all-servers",
                    VpnServer.ProxyFreeOnlySource => "ProxyFreeOnly",
                    VpnServer.PublicProxyFeedSource => "public proxy feeds",
                    _ => "VPN Gate",
                };
                old.CatalogNote = $"Not in latest {label} list";
            }
            merged.Add(old);
        }
        return merged;
    }

    /// <summary>Removes all non-working servers, or only the selected IDs, and saves the database.</summary>
    public int PurgeNonWorking(IEnumerable<string>? ids = null)
    {
        var all = Load();
        var selected = ids?
            .Select(id => (id ?? "").Trim())
            .Where(id => id.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = all.RemoveAll(s =>
            !s.IsImportedProfile &&
            s.IsNonWorking &&
            (selected is null ||
             selected.Contains(s.Id) ||
             selected.Contains(s.IP)));
        if (removed > 0) Save(all);
        return removed;
    }

    private static string Key(VpnServer server) =>
        string.IsNullOrWhiteSpace(server.Id) ? server.IP.Trim() : server.Id.Trim();

    private static string NormalizeSource(string? source) =>
        string.IsNullOrWhiteSpace(source) ? VpnServer.VpnGateSource : source.Trim();
}
