using Sift.Core.Models;

namespace Sift.Core.Rules;

public sealed record PresetRule(string Type, string Param, string Policy);

public sealed record RulePreset(string Id, string Name, string Description, RuleListKind List, IReadOnlyList<PresetRule> Rules);

/// <summary>Quick rule presets that the Windows DNS engine can enforce (HOST and HOST-SUFFIX rules only).</summary>
public static class RulePresets
{
    public const string UnsupportedNote =
        "Android packet and geosite presets (QUIC, STUN/WebRTC, DoT, loopback, allow LAN, system push, BitTorrent) need packet-level routing rules. The Windows local DNS engine does not enforce them, so they are not listed.";

    public static IReadOnlyList<RulePreset> All { get; } =
    [
        new("block-doh", "Block DoH resolvers", "Block known DNS-over-HTTPS host names.", RuleListKind.Blocklist,
        [
            Host("HOST", "dns.google"),
            Host("HOST", "cloudflare-dns.com"),
            Host("HOST", "mozilla.cloudflare-dns.com"),
            Host("HOST", "dns.quad9.net"),
            Host("HOST", "dns.nextdns.io"),
        ]),
        new("block-telemetry", "Telemetry & Analytics", "Block common ad and telemetry hosts.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "doubleclick.net"),
            Host("HOST-SUFFIX", "googlesyndication.com"),
            Host("HOST-SUFFIX", "google-analytics.com"),
            Host("HOST-SUFFIX", "app-measurement.com"),
        ]),
        new("block-social", "Social Trackers", "Block social network tracking pixels.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "pixel.facebook.com"),
            Host("HOST-SUFFIX", "an.facebook.com"),
            Host("HOST-SUFFIX", "analytics.tiktok.com"),
            Host("HOST-SUFFIX", "ads-twitter.com"),
        ]),
        new("block-oem", "OEM Telemetry", "Block device vendor telemetry hosts.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "samsungcloudsolution.com"),
            Host("HOST-SUFFIX", "tracking.miui.com"),
            Host("HOST-SUFFIX", "metrics.icloud.com"),
            Host("HOST-SUFFIX", "events.data.microsoft.com"),
        ]),
        new("block-miners", "Crypto Miners", "Block browser mining hosts.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "coinhive.com"),
            Host("HOST-SUFFIX", "cryptoloot.pro"),
            Host("HOST-SUFFIX", "minero.cc"),
            Host("HOST-SUFFIX", "webminepool.com"),
        ]),
    ];

    private static PresetRule Host(string type, string domain) => new(type, domain, "REJECT");
}

public sealed record RuleGuideEntry(string Name, string Category, string Description, string Syntax, string Matches, string Usage);

/// <summary>Searchable rule guide based on the Android guide, limited to types the Windows app accepts.</summary>
public static class RuleGuideDocs
{
    public const string EnforcementNote =
        "The Windows local DNS engine currently enforces HOST and HOST-SUFFIX rules. Other rule types are stored but not applied until the Windows engine gains packet-level support.";

    public static IReadOnlyList<RuleGuideEntry> All { get; } =
    [
        new("HOST-SUFFIX", "Domain", "Matches a domain and all of its subdomains.", "HOST-SUFFIX, doubleclick.net, REJECT",
            "doubleclick.net, ad.doubleclick.net", "Blocking an ad service or whitelisting a whole site."),
        new("HOST", "Domain", "Matches one exact domain name.", "HOST, tracking.example.com, REJECT",
            "tracking.example.com only", "Blocking one sub-host without the root domain."),
        new("DOMAIN-WILDCARD", "Domain", "Matches domains with * and ? wildcards.", "DOMAIN-WILDCARD, *.ads.*.example.com, REJECT",
            "cdn.ads.v2.example.com", "Stored only; not enforced by the Windows DNS engine."),
        new("DOMAIN-REGEX", "Domain", "Matches a case-insensitive regular expression.", "DOMAIN-REGEX, ^ad[0-9]+\\..+\\.com$, REJECT",
            "ad1.tracker.com", "Stored only; not enforced by the Windows DNS engine."),
        new("IP-CIDR", "Network", "Matches an IPv4 address or subnet.", "IP-CIDR, 192.168.0.0/16, DIRECT",
            "192.168.1.1", "Stored only; not enforced by the Windows DNS engine."),
        new("IP-CIDR6", "Network", "Matches an IPv6 address or subnet.", "IP-CIDR6, 2001:db8::/32, REJECT",
            "2001:db8::1", "Stored only; not enforced by the Windows DNS engine."),
        new("DST-PORT", "Network", "Matches a destination port or port range.", "DST-PORT, 443, REJECT",
            "Port 443", "Stored only; not enforced by the Windows DNS engine."),
        new("REJECT (Policy)", "Policy", "Blocks the request.", "HOST-SUFFIX, ads.example.com, REJECT",
            "Ads, trackers and telemetry", "Standard blocklisting."),
        new("DIRECT (Policy)", "Policy", "Allows the request directly (whitelist).", "HOST-SUFFIX, bank.example.com, DIRECT",
            "Trusted sites", "Fixing a site broken by blocking."),
        new("PASS (Policy)", "Policy", "Stops evaluating rules and allows the request.", "HOST-SUFFIX, trusted.com, PASS",
            "Trusted CDNs", "Early-exit allow rule."),
        new("REJECT-DROP (Policy)", "Policy", "Silently drops matching traffic.", "HOST-SUFFIX, ads.example.com, REJECT-DROP",
            "Aggressive trackers", "Block without an error reply."),
    ];
}
