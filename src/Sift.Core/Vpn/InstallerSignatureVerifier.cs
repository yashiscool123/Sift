using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Sift.Core.Vpn;

public sealed record InstallerSignatureResult(bool Success, string Publisher, string Message);

/// <summary>Checks the Windows Authenticode signature and signer publisher of a VPN installer.</summary>
public static class InstallerSignatureVerifier
{
    private const uint WtdUiNone = 2;
    private const uint WtdRevokeNone = 0;
    private const uint WtdChoiceFile = 1;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    public static InstallerSignatureResult VerifyVpnMsi(string path, VpnProtocol? protocol = null) =>
        protocol switch
        {
            VpnProtocol.OpenVpn => Verify(
                path, VpnInstallerCatalog.OpenVpnPublishers, "OpenVPN"),
            VpnProtocol.WireGuard => Verify(
                path, VpnInstallerCatalog.WireGuardPublishers, "WireGuard"),
            _ => Verify(
                path,
                VpnInstallerCatalog.OpenVpnPublishers.Concat(VpnInstallerCatalog.WireGuardPublishers),
                "OpenVPN or WireGuard"),
        };

    public static InstallerSignatureResult Verify(
        string path, IEnumerable<string> expectedPublishers, string expectedVendor)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return new InstallerSignatureResult(false, "", "Installer file was not found: " + path);
        if (!OperatingSystem.IsWindows())
            return new InstallerSignatureResult(false, "", "Authenticode verification requires Windows.");

        var expected = expectedPublishers
            .Select(Normalize)
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (expected.Count == 0)
            return new InstallerSignatureResult(false, "", "No expected publisher is configured for " + expectedVendor + ".");

        var trust = VerifyTrust(path);
        if (trust.Error.Length > 0)
            return new InstallerSignatureResult(false, "", "Authenticode signature check failed: " + trust.Error);

        string actualPublisher;
        var names = new List<string>();
        try
        {
#pragma warning disable SYSLIB0057 // No loader replacement exists for the signer certificate in a signed file.
            var signed = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
            using var certificate = X509CertificateLoader.LoadCertificate(signed.GetRawCertData());
            actualPublisher = certificate.GetNameInfo(X509NameType.SimpleName, false);
            AddName(names, actualPublisher);
            foreach (var rdn in certificate.SubjectName.EnumerateRelativeDistinguishedNames())
                AddName(names, rdn.GetSingleElementValue());
            if (string.IsNullOrWhiteSpace(actualPublisher))
                actualPublisher = names.FirstOrDefault() ?? "unknown publisher";
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or PlatformNotSupportedException
            or UnauthorizedAccessException or InvalidOperationException)
        {
            return new InstallerSignatureResult(false, "",
                "Could not read the installer publisher: " + ex.Message);
        }

        if (!names.Select(Normalize).Any(name => expected.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            var allowed = string.Join(" or ", expectedPublishers.Where(p => !string.IsNullOrWhiteSpace(p)));
            return new InstallerSignatureResult(false, actualPublisher,
                $"Publisher mismatch. Expected {expectedVendor} publisher ({allowed}); the file is signed by {actualPublisher}.");
        }

        return new InstallerSignatureResult(true, actualPublisher,
            $"Authenticode signature is valid. Publisher: {actualPublisher}.");
    }

    public static bool IsExpectedPublisher(string? publisher, IEnumerable<string> expectedPublishers)
    {
        var actual = Normalize(publisher);
        if (actual.Length == 0) return false;
        return expectedPublishers.Any(p => string.Equals(Normalize(p), actual, StringComparison.OrdinalIgnoreCase));
    }

    private static (string Error, bool Success) VerifyTrust(string path)
    {
        var fileInfo = new WinTrustFileInfo
        {
            Size = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            FilePath = path,
        };
        var filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(fileInfo, filePtr, false);
            var data = new WinTrustData
            {
                Size = (uint)Marshal.SizeOf<WinTrustData>(),
                UiChoice = WtdUiNone,
                RevocationChecks = WtdRevokeNone,
                UnionChoice = WtdChoiceFile,
                File = filePtr,
                StateAction = WtdStateActionVerify,
            };
            var action = GenericVerifyV2;
            var result = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.StateAction = WtdStateActionClose;
            WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            return result == 0 ? ("", true) : (DescribeTrustFailure(result), false);
        }
        finally
        {
            Marshal.FreeHGlobal(filePtr);
        }
    }

    private static string DescribeTrustFailure(int code)
    {
        var value = unchecked((uint)code);
        var known = value switch
        {
            0x800B0100 => "The file has no Authenticode signature.",
            0x800B0101 => "The signing certificate has expired.",
            0x800B0109 => "The signing certificate chain is not trusted.",
            0x800B010C => "The signing certificate was revoked.",
            0x800B0110 => "The signing certificate is not valid for code signing.",
            0x800B0111 => "The signing certificate is explicitly distrusted.",
            0x80096010 => "The file signature is invalid or the file changed after signing.",
            0x800B0003 => "The signature subject format is not supported.",
            0x800B0004 => "The signature subject is not trusted for this action.",
            _ => null,
        };
        var system = Marshal.GetExceptionForHR(code)?.Message;
        var message = known ?? (string.IsNullOrWhiteSpace(system)
            ? "Windows could not verify the Authenticode signature."
            : system!);
        return $"{message} (0x{value:X8})";
    }

    private static void AddName(List<string> names, string? value)
    {
        var normalized = Normalize(value);
        if (normalized.Length > 0 && !names.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            names.Add(normalized);
    }

    private static string Normalize(string? value) =>
        string.Join(' ', (value ?? "").Trim().Trim('"')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint Size;
        public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid actionId, ref WinTrustData data);
}
