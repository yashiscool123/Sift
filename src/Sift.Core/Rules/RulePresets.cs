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
        new("block-video-ads", "Video Streaming Ads", "Block ad hosts used by YouTube, Twitch, Spotify, Hulu and other streaming video services.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "ads.youtube.com"),
            Host("HOST-SUFFIX", "googleads.g.doubleclick.net"),
            Host("HOST-SUFFIX", "pubads.g.doubleclick.net"),
            Host("HOST-SUFFIX", "static.doubleclick.net"),
            Host("HOST-SUFFIX", "ads.twitch.tv"),
            Host("HOST-SUFFIX", "video-ads.twitch.tv"),
            Host("HOST-SUFFIX", "ads.spotify.com"),
            Host("HOST-SUFFIX", "adeventtracker.spotify.com"),
            Host("HOST-SUFFIX", "ads.hulu.com"),
            Host("HOST-SUFFIX", "amazon-adsystem.com"),
        ]),
        new("block-ad-networks", "Extra Ad Networks", "Block large third-party ad exchanges and native ad networks.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "adnxs.com"),
            Host("HOST-SUFFIX", "taboola.com"),
            Host("HOST-SUFFIX", "outbrain.com"),
            Host("HOST-SUFFIX", "criteo.com"),
            Host("HOST-SUFFIX", "popads.net"),
            Host("HOST-SUFFIX", "propellerads.com"),
            Host("HOST-SUFFIX", "mgid.com"),
            Host("HOST-SUFFIX", "revcontent.com"),
        ]),
        new("block-app-ads", "Mobile App Ads", "Block common in-app advertising SDK hosts.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "applovin.com"),
            Host("HOST-SUFFIX", "unityads.unity3d.com"),
            Host("HOST-SUFFIX", "adcolony.com"),
            Host("HOST-SUFFIX", "vungle.com"),
            Host("HOST-SUFFIX", "inmobi.com"),
            Host("HOST-SUFFIX", "startapp.com"),
            Host("HOST-SUFFIX", "chartboost.com"),
        ]),
        new("block-doh", "Block DoH resolvers", "Block known DNS-over-HTTPS host names.", RuleListKind.Blocklist,
        [
            Host("HOST", "dns.google"),
            Host("HOST", "cloudflare-dns.com"),
            Host("HOST", "mozilla.cloudflare-dns.com"),
            Host("HOST", "dns.quad9.net"),
            Host("HOST", "dns.nextdns.io"),
            Host("HOST", "dns.adguard-dns.com"),
            Host("HOST", "doh.opendns.com"),
        ]),
        new("block-telemetry", "Telemetry & Analytics", "Block common ad, analytics and telemetry hosts.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "doubleclick.net"),
            Host("HOST-SUFFIX", "googlesyndication.com"),
            Host("HOST-SUFFIX", "google-analytics.com"),
            Host("HOST-SUFFIX", "googletagmanager.com"),
            Host("HOST-SUFFIX", "app-measurement.com"),
            Host("HOST-SUFFIX", "firebaselogging.googleapis.com"),
            Host("HOST-SUFFIX", "mixpanel.com"),
            Host("HOST-SUFFIX", "segment.io"),
            Host("HOST-SUFFIX", "hotjar.com"),
        ]),
        new("block-social", "Social Trackers", "Block social network tracking pixels.", RuleListKind.Blocklist,
        [
            Host("HOST-SUFFIX", "pixel.facebook.com"),
            Host("HOST-SUFFIX", "an.facebook.com"),
            Host("HOST-SUFFIX", "analytics.tiktok.com"),
            Host("HOST-SUFFIX", "ads-twitter.com"),
            Host("HOST-SUFFIX", "ads.linkedin.com"),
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
        new("allow-streaming", "Allow Streaming Services", "Whitelist YouTube, Netflix, Spotify, Twitch, Prime Video, Disney+ and Hulu.", RuleListKind.Whitelist,
        [
            Allow("HOST-SUFFIX", "youtube.com"),
            Allow("HOST-SUFFIX", "googlevideo.com"),
            Allow("HOST-SUFFIX", "netflix.com"),
            Allow("HOST-SUFFIX", "nflxvideo.net"),
            Allow("HOST-SUFFIX", "spotify.com"),
            Allow("HOST-SUFFIX", "scdn.co"),
            Allow("HOST-SUFFIX", "twitch.tv"),
            Allow("HOST-SUFFIX", "ttvnw.net"),
            Allow("HOST-SUFFIX", "primevideo.com"),
            Allow("HOST-SUFFIX", "disneyplus.com"),
            Allow("HOST-SUFFIX", "hulu.com"),
        ]),
        new("allow-banking", "Allow Banking & Payments", "Whitelist common banking, card and payment hosts.", RuleListKind.Whitelist,
        [
            Allow("HOST-SUFFIX", "paypal.com"),
            Allow("HOST-SUFFIX", "stripe.com"),
            Allow("HOST-SUFFIX", "visa.com"),
            Allow("HOST-SUFFIX", "mastercard.com"),
            Allow("HOST-SUFFIX", "americanexpress.com"),
            Allow("HOST-SUFFIX", "bankofamerica.com"),
            Allow("HOST-SUFFIX", "chase.com"),
        ]),
        new("allow-meetings", "Allow Work & Video Meetings", "Whitelist video meeting and work collaboration hosts.", RuleListKind.Whitelist,
        [
            Allow("HOST-SUFFIX", "zoom.us"),
            Allow("HOST-SUFFIX", "teams.microsoft.com"),
            Allow("HOST-SUFFIX", "meet.google.com"),
            Allow("HOST-SUFFIX", "webex.com"),
            Allow("HOST-SUFFIX", "slack.com"),
            Allow("HOST-SUFFIX", "dropbox.com"),
        ]),
        new("allow-updates", "Allow OS & App Updates", "Whitelist Windows, Android and Apple update hosts.", RuleListKind.Whitelist,
        [
            Allow("HOST-SUFFIX", "windowsupdate.com"),
            Allow("HOST-SUFFIX", "update.microsoft.com"),
            Allow("HOST-SUFFIX", "play.googleapis.com"),
            Allow("HOST-SUFFIX", "swcdn.apple.com"),
            Allow("HOST-SUFFIX", "updates.cdn-apple.com"),
        ]),
    ];

    private static PresetRule Host(string type, string domain) => new(type, domain, "REJECT");

    private static PresetRule Allow(string type, string domain) => new(type, domain, "DIRECT");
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
