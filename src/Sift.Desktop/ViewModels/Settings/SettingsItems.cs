using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sift.Desktop.ViewModels;

public enum Palette
{
    Green,
    Blue,
    Purple,
    Orange,
    Pink,
    Teal,
    Red,
}

public static class PaletteBrushes
{
    public static (SolidColorBrush Icon, SolidColorBrush Tile) Resolve(Palette palette)
    {
        var (icon, tile) = palette switch
        {
            Palette.Green => ("#2DA44E", "#262DA44E"),
            Palette.Blue => ("#3B82F6", "#263B82F6"),
            Palette.Purple => ("#A855F7", "#26A855F7"),
            Palette.Orange => ("#F97316", "#26F97316"),
            Palette.Pink => ("#EC4899", "#26EC4899"),
            Palette.Teal => ("#14B8A6", "#2614B8A6"),
            Palette.Red => ("#EF4444", "#26EF4444"),
            _ => ("#2DA44E", "#262DA44E"),
        };
        var iconBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(icon)!);
        var tileBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(tile)!);
        iconBrush.Freeze();
        tileBrush.Freeze();
        return (iconBrush, tileBrush);
    }
}

public abstract class SettingsItem : ObservableObject
{
}

public sealed class SettingsHeaderItem : SettingsItem
{
    public SettingsHeaderItem(string title) => Title = title;
    public string Title { get; }
}

public abstract partial class SettingsRowBase : SettingsItem
{
    protected SettingsRowBase(string glyph, Palette palette, string title, string subtitle)
    {
        Glyph = glyph;
        Title = title;
        _subtitle = subtitle;
        var (icon, tile) = PaletteBrushes.Resolve(palette);
        IconBrush = icon;
        TileBrush = tile;
    }

    public string Glyph { get; }
    public SolidColorBrush IconBrush { get; }
    public SolidColorBrush TileBrush { get; }
    public string Title { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSubtitle))]
    private string _subtitle;

    public bool HasSubtitle => Subtitle.Length > 0;
}

public sealed partial class SettingsNavItem : SettingsRowBase
{
    public SettingsNavItem(string glyph, Palette palette, string title, string subtitle, ICommand command, string trailingText = "")
        : base(glyph, palette, title, subtitle)
    {
        Command = command;
        _trailingText = trailingText;
    }

    public ICommand Command { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrailing))]
    private string _trailingText;

    public bool HasTrailing => TrailingText.Length > 0;
    public string Chevron => Glyphs.ChevronRight;
}

public sealed partial class SettingsActionItem : SettingsRowBase
{
    public SettingsActionItem(string glyph, Palette palette, string title, ICommand command, string trailingText = "")
        : this(glyph, palette, title, "", command, trailingText)
    {
    }

    public SettingsActionItem(string glyph, Palette palette, string title, string subtitle, ICommand command, string trailingText = "")
        : base(glyph, palette, title, subtitle)
    {
        Command = command;
        _trailingText = trailingText;
    }

    public ICommand Command { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrailing))]
    private string _trailingText;

    public bool HasTrailing => TrailingText.Length > 0;
}

public sealed class SettingsToggleItem : SettingsRowBase
{
    private readonly Func<bool> _get;
    private readonly Action<bool> _set;

    public SettingsToggleItem(string glyph, Palette palette, string title, string subtitle, Func<bool> get, Action<bool> set)
        : base(glyph, palette, title, subtitle)
    {
        _get = get;
        _set = set;
    }

    public bool IsOn
    {
        get => _get();
        set
        {
            if (_get() == value) return;
            _set(value);
            OnPropertyChanged();
        }
    }
}
