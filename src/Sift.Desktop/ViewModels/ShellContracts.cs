using System.Collections.ObjectModel;
using Sift.Core.Models;
using Sift.Core.Storage;
using Sift.Desktop.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sift.Desktop.ViewModels;

public enum TabKind
{
    Home,
    Filter,
    Firewall,
    DomainRules,
    Settings,
}

public static class Glyphs
{
    public const string Home = "\uE80F";
    public const string Filter = "\uE71C";
    public const string Firewall = "\uE72E";
    public const string Rules = "\uE71D";
    public const string Settings = "\uE713";
    public const string Search = "\uE721";
    public const string Add = "\uE710";
    public const string Close = "\uE711";
    public const string Back = "\uE72B";
    public const string ChevronRight = "\uE76C";
    public const string Edit = "\uE70F";
    public const string Delete = "\uE74D";
    public const string Statistics = "\uE9D2";
    public const string Logs = "\uE8A5";
    public const string Globe = "\uE774";
    public const string Check = "\uE73E";
    public const string Info = "\uE946";
    public const string Warning = "\uE7BA";
    public const string Refresh = "\uE72C";
    public const string Power = "\uE7E8";
    public const string Theme = "\uE790";
    public const string Navigation = "\uE700";
    public const string Language = "\uE774";
    public const string Ml = "\uE945";
    public const string Download = "\uE896";
    public const string History = "\uE81C";
    public const string Lock = "\uE72E";
    public const string Play = "\uE768";
    public const string Pause = "\uE769";
}

public interface IShell
{
    ShellState State { get; }
    System.Windows.Input.ICommand GoBackCommand { get; }
    void Navigate(PageViewModel page);
    void SelectTab(TabKind tab);
    void OpenSettingsPage(PageViewModel page);
    void ShowOverlay(OverlayViewModel overlay, Action? onClosed = null);
    void CloseOverlay();
    void ShowSnackbar(string message);
    void FinishOnboarding();
}

public sealed class ShellState : ObservableObject
{
    private bool _isWide;

    public ShellState(AppState app) => App = app;

    public AppState App { get; }
    public AppSettings Settings => App.Settings;
    public RuleStore RuleStore => App.RuleStore;

    public bool IsWide
    {
        get => _isWide;
        set
        {
            if (SetProperty(ref _isWide, value)) OnPropertyChanged(nameof(IsCompact));
        }
    }

    public bool IsCompact => !_isWide;
    public void Save() => App.Save();
}

public abstract class PageViewModel : ObservableObject
{
    protected PageViewModel(IShell host, ShellState state)
    {
        Host = host;
        State = state;
    }

    public IShell Host { get; }
    public ShellState State { get; }
    public AppSettings Settings => State.Settings;
    public PageProgress Progress { get; } = new();
}

public abstract partial class OverlayViewModel : ObservableObject
{
    public abstract string Title { get; }
    public event Action<OverlayViewModel>? CloseRequested;

    protected void RequestClose() => CloseRequested?.Invoke(this);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Close() => RequestClose();
}

public sealed partial class TabItemViewModel : ObservableObject
{
    public TabItemViewModel(TabKind kind, string title, string icon)
    {
        Kind = kind;
        _title = title;
        _icon = icon;
    }

    public TabKind Kind { get; }
    public List<PageViewModel> Stack { get; } = [];
    public PageViewModel Current => Stack[^1];

    public override string ToString() => Title;

    [ObservableProperty]
    private string _title;

    [ObservableProperty]
    private string _icon;
}
