using System.Reflection;

namespace Sift.Desktop.Services;

/// <summary>Reads the app version from the assembly so the UI, update check and installer agree.</summary>
public static class AppVersion
{
    public static string Display
    {
        get
        {
            var raw = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                      ?? "0.2.0";
            var plus = raw.IndexOf('+');
            return plus > 0 ? raw[..plus] : raw;
        }
    }

    public static Version Current =>
        Version.TryParse(Display.Split('-')[0], out var version) ? version : new Version(0, 2, 0);
}
