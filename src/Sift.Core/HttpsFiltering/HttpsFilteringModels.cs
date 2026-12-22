using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Sift.Core.HttpsFiltering;

public sealed class HttpsFilteringConfig
{
    public bool Enabled { get; set; }
    public int Port { get; set; } = 8877;
    public string Status { get; set; } = "";
    public DateTimeOffset UpdatedUtc { get; set; }
    public bool UseBuiltInRules { get; set; } = true;
    public List<string> SkippedDomains { get; set; } = [];
}

public sealed class ProxyBackup
{
    public bool HasBackup { get; set; }
    public int? ProxyEnable { get; set; }
    public string? ProxyServer { get; set; }
    public string? ProxyOverride { get; set; }
    public string? AutoConfigUrl { get; set; }
    public int Port { get; set; }
    public DateTimeOffset CapturedUtc { get; set; }
}

/// <summary>Creates and stores a local root CA and signs per-host certificates for HTTPS filtering.</summary>
public sealed class CertificateAuthority
{
    private const string PfxPassword = "sift-local-ca";
    private readonly Dictionary<string, X509Certificate2> _leafCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    private CertificateAuthority(X509Certificate2 root, string pfxPath)
    {
        Root = root;
        PfxPath = pfxPath;
    }

    public X509Certificate2 Root { get; }
    public string PfxPath { get; }
    public string Thumbprint => Root.Thumbprint;
    public string Subject => Root.Subject;

    public static CertificateAuthority LoadOrCreate(string pfxPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(pfxPath)!);
        if (File.Exists(pfxPath))
        {
            try
            {
                var loaded = X509CertificateLoader.LoadPkcs12(File.ReadAllBytes(pfxPath), PfxPassword, X509KeyStorageFlags.Exportable);
                if (loaded.HasPrivateKey && loaded.NotAfter > DateTime.Now.AddDays(7))
                    return new CertificateAuthority(loaded, pfxPath);
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                // Recreate a broken CA file below.
            }
        }
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Sift Local HTTPS Filter Root, O=Sift", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        using var created = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(5));
        var pfx = created.Export(X509ContentType.Pfx, PfxPassword);
        File.WriteAllBytes(pfxPath, pfx);
        var root = X509CertificateLoader.LoadPkcs12(pfx, PfxPassword, X509KeyStorageFlags.Exportable);
        return new CertificateAuthority(root, pfxPath);
    }

    public bool IsInstalledInCurrentUserRoot()
    {
        try
        {
            using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            return store.Certificates.Find(X509FindType.FindByThumbprint, Root.Thumbprint, false).Count > 0;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    public void InstallInCurrentUserRoot()
    {
        using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        var existing = store.Certificates.Find(X509FindType.FindByThumbprint, Root.Thumbprint, false);
        if (existing.Count == 0) store.Add(X509CertificateLoader.LoadCertificate(Root.RawData));
    }

    public void RemoveFromCurrentUserRoot()
    {
        using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        var existing = store.Certificates.Find(X509FindType.FindByThumbprint, Root.Thumbprint, false);
        foreach (var cert in existing) store.Remove(cert);
    }

    public X509Certificate2 GetLeafCertificate(string host)
    {
        var key = host.Trim().ToLowerInvariant();
        lock (_lock)
        {
            if (_leafCache.TryGetValue(key, out var cached) && cached.NotAfter > DateTime.Now.AddDays(1)) return cached;
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest($"CN={key}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));
            var san = new SubjectAlternativeNameBuilder();
            if (System.Net.IPAddress.TryParse(key, out var ip)) san.AddIpAddress(ip);
            else san.AddDnsName(key);
            request.CertificateExtensions.Add(san.Build());
            var serial = new byte[12];
            RandomNumberGenerator.Fill(serial);
            serial[0] &= 0x7F;
            using var unsigned = request.Create(Root, DateTimeOffset.Now.AddHours(-1), DateTimeOffset.Now.AddDays(30), serial);
            var withKey = unsigned.CopyWithPrivateKey(rsa);
            var leaf = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pfx, PfxPassword), PfxPassword, X509KeyStorageFlags.Exportable);
            _leafCache[key] = leaf;
            return leaf;
        }
    }
}
