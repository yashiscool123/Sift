using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Sift.Core.Models;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels;
using ThemeMode = Sift.Core.Models.ThemeMode;

namespace Sift.Desktop;

public partial class MainWindow : Window
{
    private const int WmSettingChange = 0x001A;
    private readonly MainViewModel _vm;
    private IInputElement? _focusBeforeOverlay;

    public MainWindow(MainViewModel viewModel)
    {
        _vm = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        TrySetWindowIcon();

        Loaded += OnLoaded;
        SizeChanged += (_, _) => _vm.UpdateViewport(ActualWidth);
        Closing += OnClosing;
        SourceInitialized += OnSourceInitialized;
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewMouseDown += OnPreviewMouseDown;
        _vm.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void TrySetWindowIcon()
    {
        try
        {
            var uri = new Uri("pack://siteoforigin:,,,/Assets/sift-logo.png");
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(uri);
        }
        catch (Exception)
        {
            // The host default icon stays if the asset file is missing.
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RestoreWindowPlacement();
        _vm.UpdateViewport(ActualWidth);
    }

    private void RestoreWindowPlacement()
    {
        var settings = _vm.Settings;
        var work = SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(settings.WindowWidth, work.Width));
        Height = Math.Max(MinHeight, Math.Min(settings.WindowHeight, work.Height));

        if (settings.WindowLeft is { } left && settings.WindowTop is { } top)
        {
            var screenLeft = SystemParameters.VirtualScreenLeft;
            var screenTop = SystemParameters.VirtualScreenTop;
            var screenRight = screenLeft + SystemParameters.VirtualScreenWidth;
            var screenBottom = screenTop + SystemParameters.VirtualScreenHeight;
            // Only restore a position that is still on a visible screen.
            if (left >= screenLeft - 40 && top >= screenTop - 40 && left + 80 <= screenRight && top + 60 <= screenBottom)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
        }

        if (settings.WindowMaximized) WindowState = WindowState.Maximized;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        var settings = _vm.Settings;
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, ActualWidth, ActualHeight)
            : RestoreBounds;
        settings.WindowLeft = bounds.Left;
        settings.WindowTop = bounds.Top;
        settings.WindowWidth = bounds.Width;
        settings.WindowHeight = bounds.Height;
        settings.WindowMaximized = WindowState == WindowState.Maximized;
        _vm.State.Save();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var source = (HwndSource)PresentationSource.FromVisual(this)!;
        source.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmSettingChange && _vm.Settings.ThemeMode == Sift.Core.Models.ThemeMode.System)
            Dispatcher.BeginInvoke(() => ThemeManager.Apply(_vm.Settings), DispatcherPriority.Background);
        return IntPtr.Zero;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Modal overlay: only Escape is handled globally; Tab cycles inside the overlay.
        if (_vm.Overlay is not null)
        {
            if (key == Key.Escape)
            {
                _vm.CloseOverlay();
                e.Handled = true;
            }
            return;
        }

        if (_vm.IsOnboarding)
        {
            if (key == Key.Left && Keyboard.Modifiers == ModifierKeys.None)
            {
                _vm.Onboarding.BackCommand.Execute(null);
                e.Handled = true;
            }
            return;
        }

        if (key == Key.Escape)
        {
            _vm.GoBack();
            e.Handled = true;
            return;
        }

        if ((key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt) ||
            key == Key.BrowserBack)
        {
            _vm.GoBack();
            e.Handled = true;
            return;
        }

        if (key == Key.F6)
        {
            ToggleNavFocus();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            TabKind? target = key switch
            {
                Key.D1 => TabKind.Home,
                Key.D2 => TabKind.Filter,
                Key.D3 => TabKind.Firewall,
                Key.D4 => TabKind.DomainRules,
                Key.D5 => TabKind.Settings,
                _ => null,
            };
            if (target is not null)
            {
                _vm.SelectTab(target.Value);
                e.Handled = true;
                return;
            }
            if (key == Key.OemComma)
            {
                _vm.SelectTab(TabKind.Settings);
                e.Handled = true;
            }
        }
    }

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Mouse back button returns to the previous page.
        if (e.ChangedButton == MouseButton.XButton1 && _vm.Overlay is null && !_vm.IsOnboarding)
        {
            _vm.GoBack();
            e.Handled = true;
        }
    }

    private void ToggleNavFocus()
    {
        var nav = _vm.UseBottomNav ? (Control)BottomNavBox : RailNavBox;
        var focused = Keyboard.FocusedElement as DependencyObject;
        if (focused is not null && IsInside(focused, nav))
        {
            ContentHost.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            return;
        }
        if (!nav.IsVisible) nav = _vm.UseBottomNav ? RailNavBox : BottomNavBox;
        if (nav.IsVisible) nav.Focus();
    }

    private static bool IsInside(DependencyObject element, DependencyObject container)
    {
        var current = element;
        while (current is not null)
        {
            if (ReferenceEquals(current, container)) return true;
            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.Overlay)) return;

        if (_vm.Overlay is not null)
        {
            _focusBeforeOverlay = Keyboard.FocusedElement;
            Dispatcher.BeginInvoke(() =>
            {
                if (_vm.Overlay is null) return;
                OverlayHost.UpdateLayout();
                OverlayHost.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            }, DispatcherPriority.Input);
        }
        else if (_focusBeforeOverlay is UIElement element && element.IsVisible && element.IsEnabled)
        {
            element.Focus();
            _focusBeforeOverlay = null;
        }
    }

    private void OnScrimMouseDown(object sender, MouseButtonEventArgs e)
    {
        _vm.CloseOverlay();
        e.Handled = true;
    }
}
