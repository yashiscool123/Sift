namespace Sift.Core.Dns;

public sealed record DnsProvider(
    string Id,
    string Name,
    string Category,
    string Address,
    string Description,
    string Protocol = "Plain UDP")
{
    public override string ToString() => Name;
}

public static class DnsProviderCatalog
{
    public static readonly IReadOnlyList<DnsProvider> All =
    [
        new("system", "System Default", "Standard", "0.0.0.0", "Use the DNS server from Windows network settings."),
        new("adguard", "AdGuard DNS", "Privacy-focused", "94.140.14.14", "Blocks ads and trackers. Second address: 94.140.15.15."),
        new("cloudflare", "Cloudflare DNS", "Privacy-focused", "1.1.1.1", "Fast public resolver. Second address: 1.0.0.1."),
        new("google", "Google DNS", "Standard", "8.8.8.8", "Public resolver from Google. Second address: 8.8.4.4."),
        new("quad9", "Quad9", "Privacy-focused", "9.9.9.9", "Security-focused resolver. Second address: 149.112.112.112."),
    ];

    public static DnsProvider Get(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
