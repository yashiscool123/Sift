using System.IO;
using System.Windows;
using System.Windows.Media;
using Sift.Core.Models;
using Microsoft.Win32;
using ThemeMode = Sift.Core.Models.ThemeMode;

namespace Sift.Desktop.Services;

/// <summary>Applies the Material 3 light/dark/OLED palette and accent color to application resources.</summary>
public static class ThemeManager
{
    private static readonly Uri LightUri = new("/Themes/Light.xaml", UriKind.Relative);
    private static readonly Uri DarkUri = new("/Themes/Dark.xaml", UriKind.Relative);
    private static readonly Uri OledUri = new("/Themes/Oled.xaml", UriKind.Relative);

    public static bool IsDark { get; private set; }
    public static event Action? ThemeApplied;

    public static void Apply(AppSettings settings)
    {
        var app = Application.Current;
        if (app is null) return;

        var mode = settings.ThemeMode;
        var oled = mode == ThemeMode.Oled;
        var dark = mode switch
        {
            ThemeMode.Light => false,
            ThemeMode.Dark => true,
            ThemeMode.Oled => true,
            _ => IsWindowsDark(),
        };
        IsDark = dark;

        var dictionary = new ResourceDictionary { Source = oled ? OledUri : dark ? DarkUri : LightUri };
        var merged = app.Resources.MergedDictionaries;
        var existing = -1;
        for (var i = 0; i < merged.Count; i++)
        {
            var source = merged[i].Source?.OriginalString ?? "";
            if (source.EndsWith("Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.EndsWith("Oled.xaml", StringComparison.OrdinalIgnoreCase))
            {
                existing = i;
                break;
            }
        }
        if (existing >= 0) merged[existing] = dictionary;
        else merged.Add(dictionary);

        if (SystemParameters.HighContrast) ApplyHighContrast(dictionary);
        else ApplyAccent(dictionary, settings, dark);

        ThemeApplied?.Invoke();
    }

    private static void ApplyHighContrast(ResourceDictionary d)
    {
        d["BgBrush"] = SystemColors.WindowBrush;
        d["SurfaceBrush"] = SystemColors.WindowBrush;
        d["SurfaceLowBrush"] = SystemColors.WindowBrush;
        d["SurfaceVariantBrush"] = SystemColors.ControlBrush;
        d["SurfaceHighBrush"] = SystemColors.ControlBrush;
        d["SurfaceHighestBrush"] = SystemColors.ControlBrush;
        d["OnSurfaceBrush"] = SystemColors.WindowTextBrush;
        d["OnSurfaceVariantBrush"] = SystemColors.WindowTextBrush;
        d["OutlineBrush"] = SystemColors.WindowTextBrush;
        d["DividerBrush"] = SystemColors.WindowTextBrush;
        d["CardBorderBrush"] = SystemColors.WindowTextBrush;
        d["PrimaryBrush"] = SystemColors.HighlightBrush;
        d["PrimaryContainerBrush"] = SystemColors.HighlightBrush;
        d["OnPrimaryBrush"] = SystemColors.HighlightTextBrush;
        d["OnPrimaryContainerBrush"] = SystemColors.HighlightTextBrush;
        // Selected rows use Highlight as text color, so their fill must stay the window color.
        d["PrimarySoftBrush"] = SystemColors.WindowBrush;
        d["SecondaryBrush"] = SystemColors.HotTrackBrush;
        d["SecondarySoftBrush"] = SystemColors.ControlBrush;
        d["ErrorBrush"] = SystemColors.WindowTextBrush;
        d["OnErrorBrush"] = SystemColors.WindowBrush;
        d["ErrorSoftBrush"] = SystemColors.ControlBrush;
        d["WarningBrush"] = SystemColors.WindowTextBrush;
        d["FocusBrush"] = SystemColors.HighlightBrush;
        d["SnackbarBrush"] = SystemColors.InfoBrush;
        d["SnackbarTextBrush"] = SystemColors.InfoTextBrush;
        // Glass tokens: flat system colors keep contrast high in high-contrast mode.
        d["AppBackdropBrush"] = SystemColors.WindowBrush;
        d["AuroraOneBrush"] = Brushes.Transparent;
        d["AuroraTwoBrush"] = Brushes.Transparent;
        d["AuroraThreeBrush"] = Brushes.Transparent;
        d["GlassFillBrush"] = SystemColors.WindowBrush;
        d["NavGlassBrush"] = SystemColors.WindowBrush;
        d["GlassBorderBrush"] = SystemColors.WindowTextBrush;
        d["GlassHighlightBrush"] = Brushes.Transparent;
        d["GlassButtonSheenBrush"] = Brushes.Transparent;
        d["GlossTextBrush"] = SystemColors.WindowTextBrush;
    }

    private static void ApplyAccent(ResourceDictionary d, AppSettings settings, bool dark)
    {
        var (bright, dim) = ResolveAccent(settings);
        var primary = dark ? bright : dim;
        var container = dark ? dim : bright;

        d["PrimaryBrush"] = new SolidColorBrush(primary);
        d["PrimaryContainerBrush"] = new SolidColorBrush(container);
        d["OnPrimaryBrush"] = new SolidColorBrush(ContrastOn(primary));
        d["OnPrimaryContainerBrush"] = new SolidColorBrush(ContrastOn(container));
        d["PrimarySoftBrush"] = new SolidColorBrush(Color.FromArgb(0x26, primary.R, primary.G, primary.B));
            // Selected nav/chip tint uses the primary color at 15% opacity.
    }

    public static (Color Bright, Color Dim) ResolveAccent(AppSettings settings)
    {
        switch (settings.AccentPreset)
        {
            case AccentPreset.Blue: return (Hex("#4285F4"), Hex("#1A73E8"));
            case AccentPreset.Purple: return (Hex("#A855F7"), Hex("#7C3AED"));
            case AccentPreset.Orange: return (Hex("#F97316"), Hex("#EA580C"));
            case AccentPreset.Pink: return (Hex("#EC4899"), Hex("#DB2777"));
            case AccentPreset.Teal: return (Hex("#14B8A6"), Hex("#0D9488"));
            case AccentPreset.Grey: return (Hex("#BDBDBD"), Hex("#9E9E9E"));
            case AccentPreset.Green: return (Hex("#39D353"), Hex("#238636"));
            case AccentPreset.Dynamic: return CustomPair(GetWindowsAccent());
            case AccentPreset.Custom: return CustomPair(TryHex(settings.CustomAccentHex) ?? Hex("#39D353"));
            default: return (Hex("#39D353"), Hex("#238636"));
        }
    }

    private static (Color, Color) CustomPair(Color bright) => (bright, Darken(bright, 0.8f));

    private static Color Darken(Color color, float factor)
    {
        var hsv = HsvFromRgb(color);
        hsv.V *= factor;
        return RgbFromHsv(hsv);
    }

    private static (double H, double S, double V) HsvFromRgb(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        double h = 0;
        if (delta > 0)
        {
            if (max == r) h = 60 * (((g - b) / delta) % 6);
            else if (max == g) h = 60 * ((b - r) / delta + 2);
            else h = 60 * ((r - g) / delta + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : delta / max, max);
    }

    private static Color RgbFromHsv((double H, double S, double V) hsv)
    {
        var c = hsv.V * hsv.S;
        var x = c * (1 - Math.Abs((hsv.H / 60) % 2 - 1));
        var m = hsv.V - c;
        double r, g, b;
        if (hsv.H < 60) (r, g, b) = (c, x, 0);
        else if (hsv.H < 120) (r, g, b) = (x, c, 0);
        else if (hsv.H < 180) (r, g, b) = (0, c, x);
        else if (hsv.H < 240) (r, g, b) = (0, x, c);
        else if (hsv.H < 300) (r, g, b) = (x, 0, c);
        else (r, g, b) = (c, 0, x);
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    private static Color ContrastOn(Color background)
    {
        static double Linear(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        var luminance = 0.2126 * Linear(background.R) + 0.7152 * Linear(background.G) + 0.0722 * Linear(background.B);
        // Pick black or white, whichever has the higher WCAG contrast ratio.
        return luminance > 0.179 ? Colors.Black : Colors.White;
    }

    public static Color? TryHex(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var hex = text.Trim().TrimStart('#');
        if (hex.Length != 6) return null;
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var value)) return null;
        return Color.FromRgb((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
    }

    private static Color Hex(string hex) => TryHex(hex) ?? Colors.Green;

    public static bool IsWindowsDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value) return value == 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
        }
        return false;
    }

    public static Color GetWindowsAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int value)
            {
                // DWM AccentColor is stored as 0xAABBGGRR.
                return Color.FromRgb((byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
        }
        return Hex("#238636");
    }
}
