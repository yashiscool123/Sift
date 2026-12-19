using Sift.Core.Models;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed record ThemeOption(ThemeMode Mode, string Title, string Description, string Glyph)
{
    public override string ToString() => Title;
}

public sealed record AccentOption(AccentPreset Preset, string Title, string ColorHex)
{
    public override string ToString() => Title;
}

public sealed partial class ThemeViewModel : PageViewModel
{
    private bool _ready;

    [ObservableProperty]
    private ThemeOption _selectedTheme;

    [ObservableProperty]
    private AccentOption _selectedAccent;

    [ObservableProperty]
    private string _customHex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCustomError))]
    private string _customError = "";

    public ThemeViewModel(IShell host, ShellState state) : base(host, state)
    {
        Themes =
        [
            new(ThemeMode.System, "System", "Follow the Windows app theme", Glyphs.Theme),
            new(ThemeMode.Light, "Light", "Light background with dark text", Glyphs.Theme),
            new(ThemeMode.Dark, "Dark", "Dark background with light text", Glyphs.Theme),
            new(ThemeMode.Oled, "OLED", "Pure black background for OLED screens", Glyphs.Theme),
        ];
        var windowsAccent = ThemeManager.GetWindowsAccent();
        Accents =
        [
            new(AccentPreset.Green, "Green", "#39D353"),
            new(AccentPreset.Blue, "Blue", "#4285F4"),
            new(AccentPreset.Purple, "Purple", "#A855F7"),
            new(AccentPreset.Orange, "Orange", "#F97316"),
            new(AccentPreset.Pink, "Pink", "#EC4899"),
            new(AccentPreset.Teal, "Teal", "#14B8A6"),
            new(AccentPreset.Grey, "Grey", "#BDBDBD"),
            new(AccentPreset.Dynamic, "Dynamic (Windows accent)", $"#{windowsAccent.R:X2}{windowsAccent.G:X2}{windowsAccent.B:X2}"),
            new(AccentPreset.Custom, "Custom color", state.Settings.CustomAccentHex),
        ];

        _selectedTheme = Themes.First(t => t.Mode == state.Settings.ThemeMode);
        _selectedAccent = Accents.First(a => a.Preset == state.Settings.AccentPreset);
        _customHex = state.Settings.CustomAccentHex;
        _ready = true;
    }

    public IReadOnlyList<ThemeOption> Themes { get; }
    public IReadOnlyList<AccentOption> Accents { get; }
    public bool HasCustomError => CustomError.Length > 0;
    public string DynamicNote => "Dynamic uses your Windows accent color because Windows has no Android wallpaper palette.";
    public string CustomLabel => "Custom accent color (hex)";
    public string PreviewLabel => "Accent preview";

    partial void OnSelectedThemeChanged(ThemeOption value)
    {
        if (!_ready || value is null) return;
        Settings.ThemeMode = value.Mode;
        State.Save();
    }

    partial void OnSelectedAccentChanged(AccentOption value)
    {
        if (!_ready || value is null) return;
        Settings.AccentPreset = value.Preset;
        if (value.Preset == AccentPreset.Custom && ThemeManager.TryHex(CustomHex) is not null)
            Settings.CustomAccentHex = NormalizeHex(CustomHex);
        State.Save();
    }

    partial void OnCustomHexChanged(string value)
    {
        if (CustomError.Length > 0) CustomError = "";
    }

    [RelayCommand]
    private void ApplyCustom()
    {
        if (ThemeManager.TryHex(CustomHex) is null)
        {
            CustomError = "Use a 6-digit hex color, for example #238636.";
            return;
        }

        var normalized = NormalizeHex(CustomHex);
        Settings.CustomAccentHex = normalized;
        Settings.AccentPreset = AccentPreset.Custom;
        State.Save();

        _ready = false;
        SelectedAccent = Accents.First(a => a.Preset == AccentPreset.Custom);
        _ready = true;
        Host.ShowSnackbar("Custom accent applied.");
    }

    private static string NormalizeHex(string text)
    {
        var hex = text.Trim().TrimStart('#').ToUpperInvariant();
        return "#" + hex;
    }
}

public sealed partial class NavigationSettingsViewModel : PageViewModel
{
    public NavigationSettingsViewModel(IShell host, ShellState state) : base(host, state)
    {
    }

    public bool ShowLabels
    {
        get => Settings.ShowNavLabels;
        set { Settings.ShowNavLabels = value; State.Save(); OnPropertyChanged(); }
    }

    public bool Capsule
    {
        get => Settings.CapsuleNavigation;
        set { Settings.CapsuleNavigation = value; State.Save(); OnPropertyChanged(); }
    }

    public bool ReduceMotion
    {
        get => Settings.ReduceMotion;
        set { Settings.ReduceMotion = value; State.Save(); OnPropertyChanged(); }
    }

    public bool IsAuto
    {
        get => Settings.SecondaryTab == SecondaryTabMode.Auto;
        set { if (value) SetSecondary(SecondaryTabMode.Auto); }
    }

    public bool IsFilterTab
    {
        get => Settings.SecondaryTab == SecondaryTabMode.Filter;
        set { if (value) SetSecondary(SecondaryTabMode.Filter); }
    }

    public bool IsProxyTab
    {
        get => Settings.SecondaryTab == SecondaryTabMode.Proxy;
        set { if (value) SetSecondary(SecondaryTabMode.Proxy); }
    }

    public bool IsLeft
    {
        get => Settings.NavigationPosition == NavigationPosition.Left;
        set { if (value) SetPosition(NavigationPosition.Left); }
    }

    public bool IsRight
    {
        get => Settings.NavigationPosition == NavigationPosition.Right;
        set { if (value) SetPosition(NavigationPosition.Right); }
    }

    public bool IsBottom
    {
        get => Settings.NavigationPosition == NavigationPosition.Bottom;
        set { if (value) SetPosition(NavigationPosition.Bottom); }
    }

    public string SecondaryNote => "Auto uses Filter. The Proxy option shows a placeholder until proxy support arrives.";
    public string PositionNote => "The bottom bar is always used in narrow windows.";
    public string ReduceMotionNote => "The interface does not animate in this build, so this setting has no visible effect yet.";

    private void SetSecondary(SecondaryTabMode mode)
    {
        if (Settings.SecondaryTab == mode) return;
        Settings.SecondaryTab = mode;
        State.Save();
        RaiseChoices();
    }

    private void SetPosition(NavigationPosition position)
    {
        if (Settings.NavigationPosition == position) return;
        Settings.NavigationPosition = position;
        State.Save();
        RaiseChoices();
    }

    private void RaiseChoices()
    {
        OnPropertyChanged(nameof(IsAuto));
        OnPropertyChanged(nameof(IsFilterTab));
        OnPropertyChanged(nameof(IsProxyTab));
        OnPropertyChanged(nameof(IsLeft));
        OnPropertyChanged(nameof(IsRight));
        OnPropertyChanged(nameof(IsBottom));
    }
}
