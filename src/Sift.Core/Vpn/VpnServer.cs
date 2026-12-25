using System.Text.Json.Serialization;

namespace Sift.Core.Vpn;

/// <summary>One free public VPN Gate relay server with its catalog attributes and scan result.</summary>
public sealed class VpnServer
{
    public const string VpnGateSource = "vpngate.net";
    public const string PublicVpnListSource = "publicvpnlist.com";
    public const string PublicVpnListAllSource = "publicvpnlist.com/all-servers";
    public const string ProxyFreeOnlySource = "proxyfreeonly.com";
    public const string PublicProxyFeedSource = "public-proxy-feeds";

    public string Id { get; set; } = "";
    public string Source { get; set; } = VpnGateSource;
    public string HostName { get; set; } = "";
    public string IP { get; set; } = "";
    public int Score { get; set; }
    public int ApiPingMs { get; set; }
    public double SpeedMbps { get; set; }
    public string CountryLong { get; set; } = "";
    public string CountryShort { get; set; } = "";
    public int Sessions { get; set; }
    public double UptimeDays { get; set; }
    public long TotalUsers { get; set; }
    public double TotalTrafficGb { get; set; }
    public string LogPolicy { get; set; } = "";
    public string Operator { get; set; } = "";
    public string Message { get; set; } = "";
    public string OpenVpnRemote { get; set; } = "";
    public int OpenVpnPort { get; set; }
    public string OpenVpnConfig { get; set; } = "";
    public bool HasOpenVpnConfig { get; set; }
    public bool SupportsL2tp { get; set; }
    public bool SupportsOpenVpn { get; set; }
    public bool SupportsSstp { get; set; }
    public bool SupportsSoftEther { get; set; }
    public bool SupportsWireGuard { get; set; }
    public string WireGuardConfig { get; set; } = "";
    public string ProxyConfig { get; set; } = "";
    public bool IsCustomProfile { get; set; }
    public bool IsPublicConfig { get; set; }
    public string ProfileName { get; set; } = "";

    // Details from third-party catalog entries. Empty for VPN Gate servers.
    public string CatalogProtocol { get; set; } = "";
    public string CatalogDetails { get; set; } = "";
    public string Transport { get; set; } = "";
    public string VerificationLabel { get; set; } = "";
    public string Freshness { get; set; } = "";
    public string SiteCheckedAt { get; set; } = "";
    public double SuccessRate { get; set; }
    public int Checks7d { get; set; }
    public string DetailUrl { get; set; } = "";

    [JsonIgnore]
    public bool IsImportedProfile => IsCustomProfile || IsPublicConfig;

    // Scan result. Null IsOnline means not scanned yet.
    public bool? IsOnline { get; set; }
    public int? LatencyMs { get; set; }
    public string ScanNote { get; set; } = "";
    public DateTimeOffset? LastCheckedUtc { get; set; }

    // Why a saved server is not in the latest catalog list. Empty when it is listed or was scanned since.
    public string CatalogNote { get; set; } = "";

    [JsonIgnore]
    public bool IsMissingFromCatalog => CatalogNote.Length > 0;

    [JsonIgnore]
    public bool IsNonWorking => IsOnline == false || IsMissingFromCatalog;

    public string ProtocolList
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(CatalogProtocol)) return CatalogProtocol;
            var names = new List<string>();
            if (SupportsL2tp) names.Add("L2TP/IPsec");
            if (SupportsOpenVpn) names.Add("OpenVPN");
            if (SupportsSstp) names.Add("SSTP");
            if (SupportsSoftEther) names.Add("SSL-VPN");
            if (SupportsWireGuard) names.Add("WireGuard");
            return names.Count == 0 ? "Unknown" : string.Join(" · ", names);
        }
    }
}
