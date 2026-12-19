using Sift.Core.Storage;

namespace Sift.Core.Vpn;

/// <summary>Loads and saves the scanned VPN server catalog in the Sift data folder.</summary>
public sealed class VpnServerStore
{
    private readonly string _path;

    public VpnServerStore(string? path = null) => _path = path ?? AppPaths.VpnServersFile;

    public List<VpnServer> Load() => JsonFileStore.Load(_path, () => new List<VpnServer>());

    public void Save(IEnumerable<VpnServer> servers) => JsonFileStore.Save(_path, servers.ToList());
}
