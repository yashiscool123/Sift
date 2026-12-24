using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Sift.Core.SystemIntegration;

public sealed record ResolvedSystemDns(string Primary, string Secondary, string AdapterName, bool FromActiveNetwork);

/// <summary>Resolves the active system connection's real DNS servers for System Default DNS.</summary>
public static class SystemDnsResolver
{
    public const string FallbackPrimary = "1.1.1.1";
    public const string FallbackSecondary = "8.8.8.8";

    public static bool IsPlaceholderOrLoopback(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return true;
        var text = address.Trim();
        var pct = text.IndexOf('%');
        if (pct >= 0) text = text[..pct];
        if (!IPAddress.TryParse(text, out var ip)) return true;
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return true;
        // Ignore Windows automatic site-local IPv6 DNS placeholders (fec0:0:0:ffff::1..3).
        if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.IsIPv6SiteLocal) return true;
        return false;
    }

    public static ResolvedSystemDns Resolve(string? backupPath = null)
    {
        var backup = DnsManager.TryLoadBackup(backupPath);
        try
        {
            var candidates = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => BuildCandidate(n, backup))
                .Where(c => c.Ipv4.Count > 0 || c.Ipv6Global.Count > 0 || c.Ipv6LinkLocal.Count > 0)
                .OrderByDescending(c => c.HasGateway)
                .ThenBy(c => c.AdapterPriority)
                .ToList();

            var fromCandidates = PickFromCandidates(candidates);
            if (fromCandidates is not null) return fromCandidates;
        }
        catch (NetworkInformationException)
        {
            // Fall through to backup or safe fallback.
        }

        if (backup?.Adapters is { Count: > 0 })
        {
            var fromBackup = ResolveFromAdapters(backup.Adapters);
            if (fromBackup is not null) return fromBackup;
        }

        return new ResolvedSystemDns(FallbackPrimary, FallbackSecondary, "", false);
    }

    internal static ResolvedSystemDns? ResolveFromAdapters(IEnumerable<DnsAdapter> adapters)
    {
        var candidates = adapters
            .Select(a =>
            {
                var v4 = a.ServerAddresses.Where(s => !IsPlaceholderOrLoopback(s) && !s.Contains(':')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var v6All = (a.Ipv6ServerAddresses ?? []).Where(s => !IsPlaceholderOrLoopback(s) && s.Contains(':')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var v6Global = v6All.Where(s => !s.StartsWith("fe80:", StringComparison.OrdinalIgnoreCase)).ToList();
                var v6Link = v6All.Where(s => s.StartsWith("fe80:", StringComparison.OrdinalIgnoreCase)).ToList();
                var priority = a.InterfaceAlias.Contains("VPN", StringComparison.OrdinalIgnoreCase) ? 0
                    : a.InterfaceAlias.Contains("Ethernet", StringComparison.OrdinalIgnoreCase) ? 1
                    : 2;
                return new AdapterCandidate(a.InterfaceAlias, true, priority, v4, v6Global, v6Link);
            })
            .Where(c => c.Ipv4.Count > 0 || c.Ipv6Global.Count > 0 || c.Ipv6LinkLocal.Count > 0)
            .OrderBy(c => c.AdapterPriority)
            .ToList();
        return PickFromCandidates(candidates);
    }

    private sealed record AdapterCandidate(
        string Alias,
        bool HasGateway,
        int AdapterPriority,
        List<string> Ipv4,
        List<string> Ipv6Global,
        List<string> Ipv6LinkLocal);

    private static AdapterCandidate BuildCandidate(NetworkInterface nic, DnsBackup? backup)
    {
        var props = nic.GetIPProperties();
        var hasGateway = props.GatewayAddresses.Any(g => g.Address is not null && !g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any));
        var v4 = new List<string>();
        var v6Global = new List<string>();
        var v6Link = new List<string>();
        var sawLoopback = false;

        foreach (var dns in props.DnsAddresses)
        {
            if (IPAddress.IsLoopback(dns))
            {
                sawLoopback = true;
                continue;
            }
            var raw = StripScopeId(dns);
            if (IsPlaceholderOrLoopback(raw)) continue;
            AddUnique(dns.AddressFamily == AddressFamily.InterNetwork ? v4 : dns.IsIPv6LinkLocal ? v6Link : v6Global, raw);
        }

        if (sawLoopback && backup?.Adapters is not null)
        {
            var saved = backup.Adapters.FirstOrDefault(a =>
                string.Equals(a.InterfaceAlias, nic.Name, StringComparison.OrdinalIgnoreCase));
            if (saved is not null)
            {
                foreach (var s in saved.ServerAddresses)
                {
                    if (!IsPlaceholderOrLoopback(s) && !s.Contains(':')) AddUnique(v4, s.Trim());
                }
                foreach (var s in saved.Ipv6ServerAddresses ?? [])
                {
                    if (IsPlaceholderOrLoopback(s) || !s.Contains(':')) continue;
                    AddUnique(s.Trim().StartsWith("fe80:", StringComparison.OrdinalIgnoreCase) ? v6Link : v6Global, StripScopeText(s));
                }
            }
        }

        var priority = nic.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Ppp or NetworkInterfaceType.Tunnel => 0,
            NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => 1,
            NetworkInterfaceType.Wireless80211 => 2,
            _ => nic.Name.Contains("VPN", StringComparison.OrdinalIgnoreCase) ? 0 : 3,
        };
        return new AdapterCandidate(nic.Name, hasGateway, priority, v4, v6Global, v6Link);
    }

    private static ResolvedSystemDns? PickFromCandidates(List<AdapterCandidate> candidates)
    {
        if (candidates.Count == 0) return null;
        var best = candidates[0];
        var ordered = new List<string>();
        ordered.AddRange(best.Ipv4);
        ordered.AddRange(best.Ipv6Global);
        ordered.AddRange(best.Ipv6LinkLocal);
        foreach (var other in candidates.Skip(1))
        {
            foreach (var ip in other.Ipv4) AddUnique(ordered, ip);
            foreach (var ip in other.Ipv6Global) AddUnique(ordered, ip);
        }
        if (ordered.Count == 0) return null;
        var primary = ordered[0];
        var secondary = ordered.Skip(1).FirstOrDefault(s => !string.Equals(s, primary, StringComparison.OrdinalIgnoreCase))
            ?? (string.Equals(primary, FallbackPrimary, StringComparison.OrdinalIgnoreCase) ? FallbackSecondary : FallbackPrimary);
        return new ResolvedSystemDns(primary, secondary, best.Alias, true);
    }

    private static string StripScopeId(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.ScopeId != 0)
            return new IPAddress(ip.GetAddressBytes()).ToString();
        return ip.ToString();
    }

    private static string StripScopeText(string value)
    {
        var trimmed = value.Trim();
        var pct = trimmed.IndexOf('%');
        return pct >= 0 ? trimmed[..pct] : trimmed;
    }

    private static void AddUnique(List<string> target, string value)
    {
        if (!target.Any(existing => string.Equals(existing, value, StringComparison.OrdinalIgnoreCase)))
            target.Add(value);
    }
}
