using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using Sift.Core.Browser;
using Sift.Core.Models;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>In-app WebView2 browser with request blocking from browser rules, enabled compiled filter lists and Domain Rules.</summary>
public sealed partial class BrowserViewModel : PageViewModel
{
    private bool _syncingAddress;
    private bool _initialized;

    [ObservableProperty]
    private string _address;

    [ObservableProperty]
    private string _pageTitle = "Browser";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _blockedCountText = "0 blocked";

    [ObservableProperty]
    private bool _canGoBack;

    [ObservableProperty]
    private bool _canGoForward;

    [ObservableProperty]
    private bool _isLoading;

    public BrowserViewModel(IShell host, ShellState state) : base(host, state)
    {
        _address = "https://www.bing.com/";
        Filter = BuildFilter();
        StatusText = $"Ready · {Filter.EnforcementSummary} · blocked requests stay inside this browser only";
    }

    public event Action<string>? NavigateRequested;
    public event Action? BackRequested;
    public event Action? ForwardRequested;
    public event Action? ReloadRequested;

    public BrowserRequestFilter Filter { get; private set; }
    public int BlockedCount { get; private set; }
    public ObservableCollection<string> BlockedLines { get; } = [];
    public bool HasBlocked => BlockedLines.Count > 0;
    public string FilterHint => "The browser blocks its built-in browser rules, ad path patterns, enabled compiled filter lists, and blocked Domain Rules over HTTP/HTTPS.";
    public string HomeUrl => "https://www.bing.com/";
    public bool StripTrackingParams => State.Settings.StripTrackingParams;
    public bool MaskBrowserIdentity => State.Settings.MaskBrowserIdentity;
    public bool BrowserFingerprintNoise => State.Settings.BrowserFingerprintNoise;

    public void EnsureInitialNavigation()
    {
        if (_initialized) return;
        _initialized = true;
        Navigate(Address);
    }

    partial void OnAddressChanged(string value)
    {
        if (_syncingAddress) return;
    }

    public void SyncState(string? source, string? title, bool canGoBack, bool canGoForward, bool loading)
    {
        if (!string.IsNullOrWhiteSpace(source))
        {
            _syncingAddress = true;
            Address = source;
            _syncingAddress = false;
        }
        PageTitle = string.IsNullOrWhiteSpace(title) ? "Browser" : title!;
        CanGoBack = canGoBack;
        CanGoForward = canGoForward;
        IsLoading = loading;
    }

    [RelayCommand]
    private void Go() => Navigate(Address);

    [RelayCommand]
    private void GoHome() => Navigate(HomeUrl);

    [RelayCommand]
    private void Back() => BackRequested?.Invoke();

    [RelayCommand]
    private void Forward() => ForwardRequested?.Invoke();

    [RelayCommand]
    private void Reload()
    {
        if (Filter.RuleCount == 0) Filter = BuildFilter();
        ReloadRequested?.Invoke();
    }

    [RelayCommand]
    private void RefreshRules()
    {
        Filter = BuildFilter();
        StatusText = $"Rules refreshed · {Filter.EnforcementSummary}";
        Host.ShowSnackbar("Browser rules and filter lists reloaded.");
    }

    [RelayCommand]
    private void OpenExternal()
    {
        if (!Uri.TryCreate(Address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            Host.ShowSnackbar("Enter a valid http or https address first.");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Host.ShowSnackbar("Could not open the system browser: " + ex.Message);
        }
    }

    public void ReportBlocked(Uri uri, string reason)
    {
        BlockedCount++;
        BlockedCountText = BlockedCount + " blocked";
        var line = $"{uri.Host}{uri.PathAndQuery} — {reason}";
        if (line.Length > 160) line = line[..160];
        BlockedLines.Insert(0, line);
        while (BlockedLines.Count > 12) BlockedLines.RemoveAt(BlockedLines.Count - 1);
        OnPropertyChanged(nameof(HasBlocked));
        StatusText = BlockedCountText + " in this session · request blocking works only in this browser window";
    }

    public void ReportError(string message)
    {
        StatusText = message;
        Host.ShowSnackbar(message);
    }

    private BrowserRequestFilter BuildFilter()
    {
        var rules = BrowserRuleSet.LoadFile(BrowserRuleFile());
        var blocked = State.App.RuleStore.Load()
            .Where(r => r.Enabled && r.List == RuleListKind.Blocklist && r.Type is "HOST-SUFFIX" or "HOST")
            .Select(r => r.Param);
        var compiled = State.App.Filters.EnabledDomains();
        return new BrowserRequestFilter(rules, blocked, compiled.Domains, compiled.CompiledListCount);
    }

    private void Navigate(string? input)
    {
        var text = (input ?? "").Trim();
        if (text.Length == 0) return;
        string url;
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "about")
        {
            url = uri.AbsoluteUri;
        }
        else if (text.Contains('.') && !text.Contains(' '))
        {
            url = "https://" + text;
        }
        else
        {
            url = "https://www.bing.com/search?q=" + Uri.EscapeDataString(text);
        }
        if (State.Settings.StripTrackingParams) url = BrowserIdentityGuard.StripTrackingParams(url);
        NavigateRequested?.Invoke(url);
    }

    private static string BrowserRuleFile()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Assets", "browser_rules.json");
        if (File.Exists(local)) return local;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "app", "src", "main", "assets", "browser", "browser_rules.json");
            if (File.Exists(candidate)) return candidate;
        }
        return local;
    }
}
