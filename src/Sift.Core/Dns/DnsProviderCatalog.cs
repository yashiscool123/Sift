namespace Sift.Core.Dns;

public sealed record DnsProvider(
    string Id,
    string Name,
    string Category,
    string Address,
    string Description,
    string Protocol = "Plain UDP",
    string DohUrl = "",
    string OdoHRelayUrl = "",
    string SecondaryAddress = "")
{
    public override string ToString() => Name;
    public string ProtocolArg => Protocol switch
    {
        "DoH" => "DOH",
        "DoH3" => "DOH3",
        "DoT" => "DOT",
        "DoQ" => "DOQ",
        "ODoH" => "ODOH",
        _ => "PLAIN",
    };
    public bool SupportsDoh => DohUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

public static class DnsProviderCatalog
{
    public static readonly IReadOnlyList<DnsProvider> All =
    [
        new("system", "System Default", "Standard", "0.0.0.0", "Use the DNS server from Windows network settings."),
        new("custom", "Custom DNS", "Custom", "", "Enter your own resolver address, DoH URL or relay."),
        new("adguard", "AdGuard DNS", "Privacy-focused", "94.140.14.14", "Blocks ads and trackers at DNS level.", "DoH", "https://dns.adguard-dns.com/dns-query", "", "94.140.15.15"),
        new("adguard_doq", "AdGuard DNS (DoQ)", "Privacy-focused", "94.140.14.14", "AdGuard DNS over QUIC.", "DoQ", "quic://dns.adguard-dns.com", "", "94.140.15.15"),
        new("adguard_unfiltered", "AdGuard Unfiltered", "Standard", "94.140.14.140", "Non-filtering AdGuard resolver.", "DoH", "https://unfiltered.adguard-dns.com/dns-query", "", "94.140.14.141"),
        new("adguard_family", "AdGuard Family", "Family", "94.140.14.15", "Blocks ads, trackers, adult sites and enforces SafeSearch.", "DoH", "https://family.adguard-dns.com/dns-query", "", "94.140.15.16"),
        new("adguard_family_doq", "AdGuard Family (DoQ)", "Family", "94.140.14.15", "AdGuard Family over DNS-over-QUIC.", "DoQ", "quic://family.adguard-dns.com", "", "94.140.15.16"),
        new("cloudflare", "Cloudflare DNS", "Privacy-focused", "1.1.1.1", "Privacy-focused, fast public resolver.", "DoH", "https://cloudflare-dns.com/dns-query", "", "1.0.0.1"),
        new("cloudflare_odoh", "Cloudflare (ODoH)", "Privacy-focused", "1.1.1.1", "Oblivious DoH through a Fastly relay.", "ODoH", "https://odoh.cloudflare-dns.com/dns-query", "https://odoh-relay.edgecompute.app/", "1.0.0.1"),
        new("cloudflare_h3", "Cloudflare (HTTP/3)", "Privacy-focused", "1.1.1.1", "DNS over HTTP/3 (QUIC).", "DoH3", "h3://cloudflare-dns.com/dns-query", "", "1.0.0.1"),
        new("cloudflare_security", "Cloudflare Security", "Privacy-focused", "1.1.1.2", "Blocks malware and phishing domains.", "DoH", "https://security.cloudflare-dns.com/dns-query", "", "1.0.0.2"),
        new("cloudflare_family", "Cloudflare Family", "Family", "1.1.1.3", "Blocks malware and adult content.", "DoH", "https://family.cloudflare-dns.com/dns-query", "", "1.0.0.3"),
        new("google", "Google DNS", "Standard", "8.8.8.8", "Fast public DNS resolver from Google.", "DoH", "https://dns.google/dns-query", "", "8.8.4.4"),
        new("google_h3", "Google (HTTP/3)", "Standard", "8.8.8.8", "DNS over HTTP/3 (QUIC) from Google.", "DoH3", "h3://dns.google/dns-query", "", "8.8.4.4"),
        new("quad9", "Quad9", "Privacy-focused", "9.9.9.9", "Security and privacy focused resolver.", "DoH", "https://dns.quad9.net/dns-query", "", "149.112.112.112"),
        new("quad9_doq", "Quad9 (DoQ)", "Privacy-focused", "9.9.9.9", "Quad9 over DNS-over-QUIC.", "DoQ", "quic://dns.quad9.net", "", "149.112.112.112"),
        new("opendns", "OpenDNS", "Standard", "208.67.222.222", "Reliable DNS with optional content filtering.", "DoH", "https://doh.opendns.com/dns-query", "", "208.67.220.220"),
        new("opendns_family", "OpenDNS Family Shield", "Family", "208.67.222.123", "Family-safe DNS that blocks adult content.", "DoH", "https://doh.familyshield.opendns.com/dns-query", "", "208.67.220.123"),
        new("dnsbunker", "DNSBunker", "Privacy-focused", "185.250.250.61", "Encrypted German DNS with Hagezi blocklists.", "DoH", "https://dnsbunker.org/dns-query", "", "185.250.250.62"),
        new("dnsbunker_doq", "DNSBunker (DoQ)", "Privacy-focused", "185.250.250.61", "DNSBunker over DNS-over-QUIC.", "DoQ", "quic://dnsbunker.org", "", "185.250.250.62"),
        new("controld_unfiltered", "Control D Unfiltered", "Standard", "76.76.2.0", "Uncensored Control D resolver.", "DoH", "https://freedns.controld.com/p0", "", "76.76.10.0"),
        new("controld_malware", "Control D Malware", "Privacy-focused", "76.76.2.1", "Blocks malware and phishing.", "DoH", "https://freedns.controld.com/p1", "", "76.76.10.1"),
        new("controld_ads", "Control D Ads & Trackers", "Privacy-focused", "76.76.2.2", "Blocks ads and trackers.", "DoH", "https://freedns.controld.com/p2", "", "76.76.10.2"),
        new("controld_family", "Control D Family", "Family", "76.76.2.4", "Blocks malware, ads and adult content.", "DoH", "https://freedns.controld.com/family", "", "76.76.10.4"),
        new("cleanbrowsing_security", "CleanBrowsing Security", "Privacy-focused", "185.228.168.9", "Blocks phishing, malware and spam.", "DoH", "https://doh.cleanbrowsing.org/doh/security-filter/", "", "185.228.169.9"),
        new("cleanbrowsing_adult", "CleanBrowsing Adult Filter", "Family", "185.228.168.10", "Blocks adult content and malware.", "DoH", "https://doh.cleanbrowsing.org/doh/adult-filter/", "", "185.228.169.10"),
        new("cleanbrowsing_family", "CleanBrowsing Family", "Family", "185.228.168.168", "Blocks adult content and enables SafeSearch.", "DoH", "https://doh.cleanbrowsing.org/doh/family-filter/", "", "185.228.169.168"),
        new("nextdns", "NextDNS Public", "Privacy-focused", "45.90.28.0", "Anycast encrypted resolver by NextDNS.", "DoH", "https://dns.nextdns.io/dns-query", "", "45.90.30.0"),
        new("dns_sb", "DNS.SB", "Privacy-focused", "185.222.222.222", "No-log Anycast DoH resolver.", "DoH", "https://doh.dns.sb/dns-query", "", "45.11.45.11"),
        new("libredns", "LibreDNS", "Uncensored", "116.202.176.26", "Open, uncensored, no-log DNS in Germany.", "DoH", "https://doh.libredns.gr/dns-query"),
        new("libredns_noads", "LibreDNS (No-Ads)", "Privacy-focused", "116.202.176.26", "LibreDNS with ad and tracker blocking.", "DoH", "https://doh.libredns.gr/noads"),
        new("uncensoreddns", "UncensoredDNS (Anycast)", "Uncensored", "91.239.100.100", "Uncensored, zero-log Danish resolver.", "DoH", "https://anycast.uncensoreddns.org/dns-query"),
        new("uncensoreddns_unicast", "UncensoredDNS (Unicast)", "Uncensored", "89.233.43.71", "Uncensored direct Copenhagen resolver.", "DoH", "https://unicast.uncensoreddns.org/dns-query"),
        new("digitale_gesellschaft", "Digitale Gesellschaft (CH)", "Uncensored", "185.95.218.42", "Swiss non-profit uncensored resolver.", "DoH", "https://dns.digitale-gesellschaft.ch/dns-query", "", "185.95.218.43"),
        new("njalla", "Njalla DNS", "Uncensored", "95.215.19.53", "Privacy-preserving uncensored resolver (Sweden).", "DoH", "https://dns.njal.la/dns-query"),
        new("mullvad_uncensored", "Mullvad DNS (Uncensored)", "Uncensored", "194.242.2.2", "Unfiltered, no-log resolver by Mullvad.", "DoH", "https://dns.mullvad.net/dns-query"),
        new("applied_privacy", "Applied Privacy DNS", "Uncensored", "146.255.56.98", "Austrian no-log, censorship-free resolver.", "DoH", "https://doh.applied-privacy.net/query"),
        new("quad101", "Quad101 (TWNIC)", "Uncensored", "101.101.101.101", "TWNIC unfiltered anycast resolver.", "DoH", "https://dns.twnic.tw/dns-query", "", "101.102.103.104"),
        new("ffmuc", "FFMUC DNS", "Privacy-focused", "5.1.66.255", "Freifunk Munich community-run, no-log resolver.", "DoH", "https://doh.ffmuc.net/dns-query", "", "185.150.99.255"),
        new("ffmuc_doq", "FFMUC DNS (DoQ)", "Privacy-focused", "5.1.66.255", "Freifunk Munich DNS over QUIC.", "DoQ", "quic://doq.ffmuc.net", "", "185.150.99.255"),
        new("dnsforge", "dnsforge.de", "Privacy-focused", "176.9.93.198", "German ad, tracker and malware blocking resolver.", "DoH", "https://dnsforge.de/dns-query", "", "176.9.1.117"),
        new("wikimedia", "Wikimedia DNS", "Privacy-focused", "185.71.138.138", "Non-filtering resolver by Wikimedia Foundation.", "DoH", "https://wikimedia-dns.org/dns-query"),
        new("tiarap", "Tiarap Public DNS", "Privacy-focused", "174.138.29.175", "Singapore DoH resolver with ad and tracker filtering.", "DoH", "https://doh.tiar.app/dns-query"),
        new("alidns", "AliDNS", "Standard", "223.5.5.5", "Fast Anycast resolver by Alibaba Cloud.", "DoH", "https://dns.alidns.com/dns-query", "", "223.6.6.6"),
        new("alidns_doq", "AliDNS (DoQ)", "Standard", "223.5.5.5", "AliDNS over QUIC.", "DoQ", "quic://dns.alidns.com:853", "", "223.6.6.6"),
        new("dnspod", "DNSPod Public DNS", "Standard", "119.29.29.29", "Fast Anycast resolver by DNSPod.", "DoH", "https://dns.pub/dns-query", "", "119.28.28.28"),
    ];

    public static DnsProvider Get(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
