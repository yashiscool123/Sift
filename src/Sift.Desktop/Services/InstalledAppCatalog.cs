using System.IO;
using Microsoft.Win32;

namespace Sift.Desktop.Services;

public sealed record InstalledApp(string Name, string Path, bool IsSystem);

/// <summary>Reads installed programs and common system tools from the Windows registry and System32.</summary>
public static class InstalledAppCatalog
{
    public static List<InstalledApp> Load()
    {
        var apps = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var subPath in new[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            })
            {
                try
                {
                    using var key = root.OpenSubKey(subPath);
                    if (key is null) continue;
                    foreach (var name in key.GetSubKeyNames())
                    {
                        try
                        {
                            using var sub = key.OpenSubKey(name);
                            var displayName = sub?.GetValue("DisplayName") as string;
                            var displayIcon = sub?.GetValue("DisplayIcon") as string;
                            var exe = ExtractExe(displayIcon);
                            if (string.IsNullOrWhiteSpace(displayName) || exe is null || !File.Exists(exe)) continue;
                            var isSystem = exe.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase);
                            apps.TryAdd(exe, new InstalledApp(displayName.Trim(), exe, isSystem));
                        }
                        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                        {
                            // Skip unreadable registry entries.
                        }
                    }
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    // Skip unreadable registry keys.
                }
            }
        }

        var systemDir = Path.Combine(windowsDir, "System32");
        foreach (var tool in new[] { "notepad.exe", "cmd.exe", "curl.exe", "WindowsPowerShell\\v1.0\\powershell.exe" })
        {
            var path = Path.Combine(systemDir, tool);
            if (File.Exists(path)) apps.TryAdd(path, new InstalledApp(Path.GetFileNameWithoutExtension(tool), path, true));
        }
        return apps.Values.OrderBy(a => a.IsSystem).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? ExtractExe(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon)) return null;
        var text = displayIcon.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end > 1) text = text[1..end];
        }
        else
        {
            var comma = text.IndexOf(',');
            if (comma > 0) text = text[..comma];
        }
        text = Environment.ExpandEnvironmentVariables(text.Trim());
        return text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? text : null;
    }
}
