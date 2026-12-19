using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Sift.Core.HttpsFiltering;
using Sift.Core.Storage;

namespace Sift.Desktop.Services;

/// <summary>Backs up, sets and restores per-user Windows Internet Settings (WinINet) proxy values.</summary>
public static class SystemProxyManager
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    public static ProxyBackup? TryLoadBackup()
    {
        var backup = JsonFileStore.Load(AppPaths.ProxyBackupFile, () => new ProxyBackup { HasBackup = false });
        return backup.HasBackup ? backup : null;
    }

    public static bool IsSystemProxyPointingTo(int port)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
            if (key is null) return false;
            var enabled = key.GetValue("ProxyEnable") is int value && value == 1;
            var server = key.GetValue("ProxyServer") as string ?? "";
            return enabled && server.Contains($"127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public static void BackupAndEnable(int port)
    {
        using var read = Registry.CurrentUser.OpenSubKey(KeyPath, false);
        var backup = new ProxyBackup
        {
            HasBackup = true,
            ProxyEnable = read?.GetValue("ProxyEnable") as int?,
            ProxyServer = read?.GetValue("ProxyServer") as string,
            ProxyOverride = read?.GetValue("ProxyOverride") as string,
            AutoConfigUrl = read?.GetValue("AutoConfigURL") as string,
            Port = port,
            CapturedUtc = DateTimeOffset.UtcNow,
        };
        JsonFileStore.Save(AppPaths.ProxyBackupFile, backup);
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, true);
        key.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
        key.SetValue("ProxyServer", $"127.0.0.1:{port}", RegistryValueKind.String);
        key.SetValue("ProxyOverride", "localhost;127.*;10.*;172.16.*;172.17.*;172.18.*;172.19.*;172.20.*;172.21.*;172.22.*;172.23.*;172.24.*;172.25.*;172.26.*;172.27.*;172.28.*;172.29.*;172.30.*;172.31.*;192.168.*;<local>", RegistryValueKind.String);
        key.DeleteValue("AutoConfigURL", throwOnMissingValue: false);
        NotifyWinInet();
    }

    public static void Restore()
    {
        var backup = TryLoadBackup();
        if (backup is null) return;
        using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, true) ?? Registry.CurrentUser.CreateSubKey(KeyPath, true))
        {
            SetOrDelete(key, "ProxyEnable", backup.ProxyEnable, RegistryValueKind.DWord);
            SetOrDelete(key, "ProxyServer", backup.ProxyServer, RegistryValueKind.String);
            SetOrDelete(key, "ProxyOverride", backup.ProxyOverride, RegistryValueKind.String);
            SetOrDelete(key, "AutoConfigURL", backup.AutoConfigUrl, RegistryValueKind.String);
        }
        backup.HasBackup = false;
        try { JsonFileStore.Save(AppPaths.ProxyBackupFile, backup); } catch (IOException) { }
        NotifyWinInet();
    }

    private static void SetOrDelete(RegistryKey key, string name, object? value, RegistryValueKind kind)
    {
        if (value is null) key.DeleteValue(name, throwOnMissingValue: false);
        else if (value is string text) key.SetValue(name, text, kind);
        else key.SetValue(name, value, kind);
    }

    private static void NotifyWinInet()
    {
        try
        {
            InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // The registry values are still saved; WinINet will read them on next start.
        }
    }

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
}
