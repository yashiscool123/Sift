using System.Security.Cryptography;
using System.Text;

namespace Sift.Core.Backup;

/// <summary>Authenticated encryption (AES-256-GCM + PBKDF2-HMAC-SHA256) compatible with the Android backup format.</summary>
public static class BackupCrypto
{
    public const string MagicPrefix = "BLKADS_ENC_V1:";
    private const int SaltLen = 16;
    private const int IvLen = 12;
    private const int TagLen = 16;
    private const int KeyBits = 32;
    private const int Iterations = 100_000;

    public static bool IsEncrypted(string payload) =>
        payload.TrimStart().StartsWith(MagicPrefix, StringComparison.Ordinal);

    public static string Encrypt(string plaintext, string passphrase)
    {
        if (string.IsNullOrEmpty(passphrase)) throw new ArgumentException("Passphrase cannot be empty.", nameof(passphrase));
        var salt = RandomNumberGenerator.GetBytes(SaltLen);
        var iv = RandomNumberGenerator.GetBytes(IvLen);
        var key = DeriveKey(passphrase, salt);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagLen];
        using (var aes = new AesGcm(key, TagLen))
        {
            aes.Encrypt(iv, plain, cipher, tag);
        }
        var packed = new byte[SaltLen + IvLen + cipher.Length + TagLen];
        Buffer.BlockCopy(salt, 0, packed, 0, SaltLen);
        Buffer.BlockCopy(iv, 0, packed, SaltLen, IvLen);
        Buffer.BlockCopy(cipher, 0, packed, SaltLen + IvLen, cipher.Length);
        Buffer.BlockCopy(tag, 0, packed, SaltLen + IvLen + cipher.Length, TagLen);
        return MagicPrefix + Convert.ToBase64String(packed);
    }

    public static string Decrypt(string envelope, string passphrase)
    {
        var trimmed = envelope.Trim();
        if (!IsEncrypted(trimmed)) throw new InvalidOperationException("Not an encrypted Sift backup.");
        if (string.IsNullOrEmpty(passphrase)) throw new InvalidOperationException("Passphrase required to unlock encrypted backup.");
        byte[] packed;
        try
        {
            packed = Convert.FromBase64String(trimmed[MagicPrefix.Length..].Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Corrupt encrypted backup payload.");
        }
        if (packed.Length <= SaltLen + IvLen + TagLen) throw new InvalidOperationException("Corrupt encrypted backup payload.");

        var salt = packed[..SaltLen];
        var iv = packed[SaltLen..(SaltLen + IvLen)];
        var tag = packed[^TagLen..];
        var cipher = packed[(SaltLen + IvLen)..^TagLen];
        var plain = new byte[cipher.Length];
        var key = DeriveKey(passphrase, salt);
        try
        {
            using var aes = new AesGcm(key, TagLen);
            aes.Decrypt(iv, cipher, tag, plain);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("Wrong passphrase or damaged backup file.");
        }
        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] DeriveKey(string passphrase, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, KeyBits);
}
