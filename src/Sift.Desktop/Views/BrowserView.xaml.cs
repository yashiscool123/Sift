using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Sift.Core.Browser;
using Sift.Desktop.ViewModels.Pages;

namespace Sift.Desktop.Views;

/// <summary>Hosts the real WebView2 control and hooks request blocking and navigation state.</summary>
public partial class BrowserView : UserControl
{
    private BrowserViewModel? _vm;
    private bool _ready;
    private bool _loading;
    private EventHandler<CoreWebView2NavigationStartingEventArgs>? _navigationStartingHandler;
    private EventHandler<object?>? _sourceChangedHandler;
    private EventHandler<object?>? _documentTitleChangedHandler;
    private EventHandler<CoreWebView2NavigationCompletedEventArgs>? _navigationCompletedHandler;
    private EventHandler<object?>? _historyChangedHandler;
    private EventHandler<CoreWebView2NewWindowRequestedEventArgs>? _newWindowRequestedHandler;

    public BrowserView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.NavigateRequested -= NavigateTo;
            _vm.BackRequested -= GoBack;
            _vm.ForwardRequested -= GoForward;
            _vm.ReloadRequested -= Reload;
        }
        _vm = e.NewValue as BrowserViewModel;
        if (_vm is not null)
        {
            _vm.NavigateRequested += NavigateTo;
            _vm.BackRequested += GoBack;
            _vm.ForwardRequested += GoForward;
            _vm.ReloadRequested += Reload;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_ready || _vm is null) return;
        try
        {
            var userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sift", "WebView2");
            Directory.CreateDirectory(userData);
            var env = await CoreWebView2Environment.CreateAsync(null, userData);
            await Web.EnsureCoreWebView2Async(env);
            var core = Web.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
            if (_vm.MaskBrowserIdentity) core.Settings.UserAgent = BrowserIdentityGuard.UserAgent();
            if (_vm.BrowserFingerprintNoise)
                _ = core.AddScriptToExecuteOnDocumentCreatedAsync(BrowserIdentityGuard.NoiseScript());

            _navigationStartingHandler = (_, args) =>
            {
                if (_vm is { StripTrackingParams: true } && args.Uri is { Length: > 0 } raw)
                {
                    var cleaned = BrowserIdentityGuard.StripTrackingParams(raw);
                    if (!string.Equals(cleaned, raw, StringComparison.Ordinal))
                    {
                        args.Cancel = true;
                        core.Navigate(cleaned);
                        return;
                    }
                }
                _loading = true;
                _vm?.SyncState(core.Source, null, core.CanGoBack, core.CanGoForward, true);
            };
            _sourceChangedHandler = (_, _) => _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, _loading);
            _documentTitleChangedHandler = (_, _) => _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, _loading);
            _navigationCompletedHandler = (_, _) => { _loading = false; _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, false); };
            _historyChangedHandler = (_, _) => _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, _loading);
            _newWindowRequestedHandler = (_, args) =>
            {
                args.Handled = true;
                if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                {
                    var target = _vm is { StripTrackingParams: true } ? BrowserIdentityGuard.StripTrackingParams(uri.AbsoluteUri) : uri.AbsoluteUri;
                    core.Navigate(target);
                }
            };
            core.NavigationStarting += _navigationStartingHandler;
            core.SourceChanged += _sourceChangedHandler;
            core.DocumentTitleChanged += _documentTitleChangedHandler;
            core.NavigationCompleted += _navigationCompletedHandler;
            core.HistoryChanged += _historyChangedHandler;
            core.NewWindowRequested += _newWindowRequestedHandler;
            _ready = true;
            _vm.EnsureInitialNavigation();
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _vm?.ReportError("WebView2 could not start. Install the Microsoft Edge WebView2 Runtime. " + ex.Message);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.NavigateRequested -= NavigateTo;
            _vm.BackRequested -= GoBack;
            _vm.ForwardRequested -= GoForward;
            _vm.ReloadRequested -= Reload;
        }
        if (_ready)
        {
            try
            {
                if (Web.CoreWebView2 is not null)
                {
                    var core = Web.CoreWebView2;
                    core.WebResourceRequested -= OnWebResourceRequested;
                    if (_navigationStartingHandler is not null) core.NavigationStarting -= _navigationStartingHandler;
                    if (_sourceChangedHandler is not null) core.SourceChanged -= _sourceChangedHandler;
                    if (_documentTitleChangedHandler is not null) core.DocumentTitleChanged -= _documentTitleChangedHandler;
                    if (_navigationCompletedHandler is not null) core.NavigationCompleted -= _navigationCompletedHandler;
                    if (_historyChangedHandler is not null) core.HistoryChanged -= _historyChangedHandler;
                    if (_newWindowRequestedHandler is not null) core.NewWindowRequested -= _newWindowRequestedHandler;
                    _navigationStartingHandler = null;
                    _sourceChangedHandler = null;
                    _documentTitleChangedHandler = null;
                    _navigationCompletedHandler = null;
                    _historyChangedHandler = null;
                    _newWindowRequestedHandler = null;
                    core.Stop();
                }
                Web.Dispose();
            }
            catch (Exception)
            {
                // Disposal is best effort when the page closes.
            }
            _ready = false;
        }
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var vm = _vm;
        var core = Web.CoreWebView2;
        if (vm is null || core is null) return;
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme is not ("http" or "https")) return;
        if (vm.MaskBrowserIdentity)
        {
            try
            {
                e.Request.Headers.SetHeader("Accept-Language", BrowserIdentityGuard.AcceptLanguage);
                e.Request.Headers.SetHeader("sec-ch-ua", BrowserIdentityGuard.SecChUa);
                e.Request.Headers.SetHeader("sec-ch-ua-mobile", BrowserIdentityGuard.SecChUaMobile);
                e.Request.Headers.SetHeader("sec-ch-ua-platform", BrowserIdentityGuard.SecChUaPlatform);
                e.Request.Headers.RemoveHeader("Referer");
            }
            catch (Exception)
            {
                // Header changes are best effort for navigations that reject custom headers.
            }
        }
        if (uri.Host.Equals("www.bing.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".bing.com", StringComparison.OrdinalIgnoreCase)) return;
        if (vm.Filter.IsBlocked(uri, out var reason))
        {
            e.Response = core.Environment.CreateWebResourceResponse(Stream.Null, 403, "Blocked by Sift", "Content-Type: text/plain");
            vm.ReportBlocked(uri, reason);
        }
    }

    private void NavigateTo(string url)
    {
        if (!_ready || Web.CoreWebView2 is null) return;
        try { Web.CoreWebView2.Navigate(url); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or COMException)
        {
            _vm?.ReportError("Cannot open this address: " + ex.Message);
        }
    }

    private void GoBack()
    {
        if (_ready && Web.CoreWebView2 is { CanGoBack: true }) Web.CoreWebView2.GoBack();
    }

    private void GoForward()
    {
        if (_ready && Web.CoreWebView2 is { CanGoForward: true }) Web.CoreWebView2.GoForward();
    }

    private void Reload()
    {
        if (_ready && Web.CoreWebView2 is not null) Web.CoreWebView2.Reload();
    }
}
