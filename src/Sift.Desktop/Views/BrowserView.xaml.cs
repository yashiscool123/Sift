using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Sift.Core.Browser;
using Sift.Desktop.ViewModels.Pages;

namespace Sift.Desktop.Views;

/// <summary>Hosts the real WebView2 control and hooks request blocking, element hiding, picker and privacy tools.</summary>
public partial class BrowserView : UserControl
{
    private const string DesktopUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private BrowserViewModel? _vm;
    private bool _ready;
    private bool _loading;
    private string _defaultUserAgent = "";
    private EventHandler<CoreWebView2NavigationStartingEventArgs>? _navigationStartingHandler;
    private EventHandler<CoreWebView2SourceChangedEventArgs>? _sourceChangedHandler;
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
            _vm.ElementPickerRequested -= StartElementPicker;
            _vm.CancelElementPickerRequested -= CancelElementPicker;
            _vm.ClearDataRequested -= ClearData;
            _vm.FloatVideoRequested -= FloatVideo;
            _vm.DesktopModeChanged -= OnDesktopModeChanged;
            _vm.ElementRulesChanged -= OnElementRulesChanged;
        }
        _vm = e.NewValue as BrowserViewModel;
        if (_vm is not null)
        {
            _vm.NavigateRequested += NavigateTo;
            _vm.BackRequested += GoBack;
            _vm.ForwardRequested += GoForward;
            _vm.ReloadRequested += Reload;
            _vm.ElementPickerRequested += StartElementPicker;
            _vm.CancelElementPickerRequested += CancelElementPicker;
            _vm.ClearDataRequested += ClearData;
            _vm.FloatVideoRequested += FloatVideo;
            _vm.DesktopModeChanged += OnDesktopModeChanged;
            _vm.ElementRulesChanged += OnElementRulesChanged;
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
            _defaultUserAgent = core.Settings.UserAgent;
            ApplyUserAgent(core, _vm);
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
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
            _navigationCompletedHandler = async (_, _) =>
            {
                _loading = false;
                _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, false);
                await InjectElementRulesAsync();
            };
            _historyChangedHandler = (_, _) => _vm?.SyncState(core.Source, core.DocumentTitle, core.CanGoBack, core.CanGoForward, _loading);
            _newWindowRequestedHandler = (_, args) =>
            {
                if (_vm is null) return;
                if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return;
                if (_vm.PopupBlockEnabled)
                {
                    args.Handled = true;
                    _vm.ReportPopupBlocked(uri);
                    return;
                }
                args.Handled = true;
                var target = _vm.StripTrackingParams ? BrowserIdentityGuard.StripTrackingParams(uri.AbsoluteUri) : uri.AbsoluteUri;
                core.Navigate(target);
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
        if (_vm is not null && _ready)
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

    private void ApplyUserAgent(CoreWebView2 core, BrowserViewModel vm)
    {
        core.Settings.UserAgent = vm.DesktopMode
            ? DesktopUserAgent
            : vm.MaskBrowserIdentity ? BrowserIdentityGuard.UserAgent() : _defaultUserAgent;
    }

    private void OnDesktopModeChanged()
    {
        if (!_ready || _vm is null || Web.CoreWebView2 is null) return;
        ApplyUserAgent(Web.CoreWebView2, _vm);
        Reload();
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
        if (!vm.AdBlockEnabled) return;
        if (uri.Host.Equals("www.bing.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".bing.com", StringComparison.OrdinalIgnoreCase)) return;
        if (vm.Filter.IsBlocked(uri, out var reason))
        {
            e.Response = core.Environment.CreateWebResourceResponse(Stream.Null, 403, "Blocked by Sift", "Content-Type: text/plain");
            vm.ReportBlocked(uri, reason);
        }
    }

    private async void StartElementPicker()
    {
        if (!_ready || Web.CoreWebView2 is null || _vm is null) return;
        try
        {
            var raw = await Web.CoreWebView2.ExecuteScriptAsync(PickerScript());
            string? selector = null;
            try { selector = JsonSerializer.Deserialize<string>(raw); }
            catch (JsonException) { selector = null; }
            _vm.CompleteElementPick(selector);
            await InjectElementRulesAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
            _vm?.ReportError("Element picker failed: " + ex.Message);
        }
    }

    private async void CancelElementPicker()
    {
        if (!_ready || Web.CoreWebView2 is null) return;
        try { await Web.CoreWebView2.ExecuteScriptAsync("window.__siftCancelPicker && window.__siftCancelPicker()"); }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
    }

    private async Task InjectElementRulesAsync()
    {
        if (!_ready || Web.CoreWebView2 is null || _vm is null) return;
        try
        {
            var host = Uri.TryCreate(Web.CoreWebView2.Source, UriKind.Absolute, out var uri) ? uri.Host : "";
            var css = JsonSerializer.Serialize(_vm.BuildHidingCss(host));
            var script = "(function(){var s=document.getElementById('__sift_user_element_rules');" +
                "if(!s){s=document.createElement('style');s.id='__sift_user_element_rules';" +
                "(document.head||document.documentElement).appendChild(s);}s.textContent=" + css + ";})();";
            await Web.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
    }

    private async void OnElementRulesChanged() => await InjectElementRulesAsync();

    private async void ClearData()
    {
        if (!_ready || Web.CoreWebView2 is null || _vm is null) return;
        try
        {
            await Web.CoreWebView2.Profile.ClearBrowsingDataAsync();
            _vm.ReportDataCleared();
            Web.CoreWebView2.Navigate(_vm.HomeUrl);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
            _vm?.ReportError("Could not clear browsing data: " + ex.Message);
        }
    }

    private async void FloatVideo()
    {
        if (!_ready || Web.CoreWebView2 is null || _vm is null) return;
        try
        {
            const string script = """
                (function(){
                  try {
                    if (document.pictureInPictureElement) { document.exitPictureInPicture(); return 'closed'; }
                    var vids = Array.prototype.slice.call(document.querySelectorAll('video'));
                    if (!vids.length) return 'no-video';
                    vids.sort(function(a,b){ return (b.clientWidth*b.clientHeight) - (a.clientWidth*a.clientHeight); });
                    var v = vids[0];
                    if (!v.requestPictureInPicture) return 'unsupported';
                    if (v.disablePictureInPicture) v.disablePictureInPicture = false;
                    v.requestPictureInPicture().then(function(){}, function(){});
                    return 'started';
                  } catch (e) { return 'error: ' + e.message; }
                })();
                """;
            var raw = await Web.CoreWebView2.ExecuteScriptAsync(script);
            string? result = null;
            try { result = JsonSerializer.Deserialize<string>(raw); }
            catch (JsonException) { result = null; }
            _vm.ReportVideoResult(result);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
            _vm?.ReportError("Picture-in-Picture failed: " + ex.Message);
        }
    }

    private static string PickerScript() => """
        new Promise(function(resolve){
          if (window.__siftPickerActive) return;
          window.__siftPickerActive = true;
          var current = null;
          var style = document.createElement('style');
          style.id = '__sift_picker_style';
          style.textContent = '.__sift_hover{outline:2px solid #22c55e !important;background:rgba(34,197,94,.15) !important;}';
          (document.head || document.documentElement).appendChild(style);
          function clearHover(){ if (current) { try { current.classList.remove('__sift_hover'); } catch(e){} current = null; } }
          function selectorFor(el){
            if (!el || el.nodeType !== 1) return null;
            var parts = [];
            while (el && el.nodeType === 1 && parts.length < 6) {
              if (el.id) { parts.unshift('#' + CSS.escape(el.id)); break; }
              var part = el.tagName.toLowerCase();
              var classes = Array.prototype.slice.call(el.classList).filter(function(c){ return c !== '__sift_hover'; }).slice(0,2);
              if (classes.length) part += '.' + classes.map(function(c){ return CSS.escape(c); }).join('.');
              var parent = el.parentElement;
              if (parent) {
                var same = Array.prototype.filter.call(parent.children, function(c){ return c.tagName === el.tagName; });
                if (same.length > 1) part += ':nth-of-type(' + (same.indexOf(el) + 1) + ')';
              }
              parts.unshift(part);
              el = el.parentElement;
            }
            return parts.join(' > ');
          }
          function finish(value){
            window.__siftPickerActive = false;
            document.removeEventListener('mousemove', onMove, true);
            document.removeEventListener('click', onClick, true);
            document.removeEventListener('keydown', onKey, true);
            clearHover();
            if (style.parentNode) style.parentNode.removeChild(style);
            window.__siftCancelPicker = null;
            resolve(value);
          }
          function onMove(e){
            var el = document.elementFromPoint(e.clientX, e.clientY);
            if (!el || el === current || el === document.documentElement || el === document.body) return;
            clearHover();
            current = el;
            try { el.classList.add('__sift_hover'); } catch(err){}
          }
          function onClick(e){
            e.preventDefault();
            e.stopPropagation();
            finish(selectorFor(current || e.target));
          }
          function onKey(e){ if (e.key === 'Escape') { e.preventDefault(); finish(null); } }
          window.__siftCancelPicker = function(){ finish(null); };
          document.addEventListener('mousemove', onMove, true);
          document.addEventListener('click', onClick, true);
          document.addEventListener('keydown', onKey, true);
        });
        """;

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
