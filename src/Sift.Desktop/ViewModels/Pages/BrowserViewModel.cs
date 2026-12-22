using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using Sift.Core.Browser;
using Sift.Core.Models;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>In-app WebView2 browser with request blocking, element hiding, desktop mode and privacy controls.</summary>
public sealed partial class BrowserViewModel : PageViewModel
{
    private bool _syncingAddress;
    private bool _initialized;
    private int _elementRuleCount;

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
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PickerLabel))]
    private bool _isElementPickerActive;

    public BrowserViewModel(IShell host, ShellState state, string? initialUrl = null) : base(host, state)
    {
        _address = string.IsNullOrWhiteSpace(initialUrl) ? HomeUrl : initialUrl.Trim();
        Filter = BuildFilter();
        RefreshElementRuleState();
        StatusText = $"Ready · {Filter.EnforcementSummary} · blocked requests stay inside this browser only";
    }

    public event Action<string>? NavigateRequested;
    public event Action? BackRequested;
    public event Action? ForwardRequested;
    public event Action? ReloadRequested;
    public event Action? ElementPickerRequested;
    public event Action? CancelElementPickerRequested;
    public event Action? ClearDataRequested;
    public event Action? FloatVideoRequested;
    public event Action? DesktopModeChanged;
    public event Action? ElementRulesChanged;

    public BrowserRequestFilter Filter { get; private set; }
    public int BlockedCount { get; private set; }
    public ObservableCollection<string> BlockedLines { get; } = [];
    public bool HasBlocked => BlockedLines.Count > 0;
    public string FilterHint => "The browser applies its built-in ad rules, enabled compiled filter lists, and Domain Rules (all rule types). Whitelist rules override blocks.";
    public string HomeUrl => "https://m.youtube.com/";
    public bool StripTrackingParams => State.Settings.StripTrackingParams;
    public bool MaskBrowserIdentity => State.Settings.MaskBrowserIdentity;
    public bool BrowserFingerprintNoise => State.Settings.BrowserFingerprintNoise;
    public bool AdBlockEnabled => State.Settings.BrowserAdBlock;
    public bool PopupBlockEnabled => State.Settings.BrowserPopupBlock;
    public bool DesktopMode => State.Settings.BrowserDesktopMode;
    public string AdBlockLabel => AdBlockEnabled ? "Ad blocking: on" : "Ad blocking: off";
    public string PopupLabel => PopupBlockEnabled ? "Block popups: on" : "Block popups: off";
    public string DesktopLabel => DesktopMode ? "Desktop mode: on" : "Desktop mode: off";
    public string PickerLabel => IsElementPickerActive ? "Cancel element picker" : "Pick element to hide";
    public string ElementRulesLabel => _elementRuleCount == 0 ? "Hiding rules: 0" : $"Hiding rules: {_elementRuleCount}";
    public bool HasElementRules => _elementRuleCount > 0;
    public bool SidebarVisible => HasBlocked || HasElementRules;
    public ObservableCollection<string> ElementRuleLines { get; } = [];
    public bool HasElementRuleLines => ElementRuleLines.Count > 0;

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
        Filter = BuildFilter();
        ReloadRequested?.Invoke();
    }

    [RelayCommand]
    private void RefreshRules()
    {
        Filter = BuildFilter();
        RefreshElementRuleState();
        StatusText = $"Rules refreshed · {Filter.EnforcementSummary}";
        Host.ShowSnackbar("Browser rules, filter lists and element hiding rules reloaded.");
    }

    [RelayCommand]
    private void ToggleAdBlock()
    {
        Settings.BrowserAdBlock = !Settings.BrowserAdBlock;
        State.Save();
        if (Settings.BrowserAdBlock) Filter = BuildFilter();
        OnPropertyChanged(nameof(AdBlockEnabled));
        OnPropertyChanged(nameof(AdBlockLabel));
        StatusText = Settings.BrowserAdBlock
            ? "Ad blocking is on for this browser window."
            : "Ad blocking is paused for this browser window.";
    }

    [RelayCommand]
    private void TogglePopups()
    {
        Settings.BrowserPopupBlock = !Settings.BrowserPopupBlock;
        State.Save();
        OnPropertyChanged(nameof(PopupBlockEnabled));
        OnPropertyChanged(nameof(PopupLabel));
        StatusText = Settings.BrowserPopupBlock ? "Popup blocking is on." : "Popup blocking is off. New windows are allowed.";
    }

    [RelayCommand]
    private void ToggleDesktopMode()
    {
        Settings.BrowserDesktopMode = !Settings.BrowserDesktopMode;
        State.Save();
        OnPropertyChanged(nameof(DesktopMode));
        OnPropertyChanged(nameof(DesktopLabel));
        StatusText = Settings.BrowserDesktopMode
            ? "Desktop mode is on. The page reloads with a desktop user agent."
            : "Desktop mode is off. The page reloads with the mobile/default user agent.";
        DesktopModeChanged?.Invoke();
    }

    [RelayCommand]
    private void ToggleElementPicker()
    {
        if (IsElementPickerActive)
        {
            IsElementPickerActive = false;
            CancelElementPickerRequested?.Invoke();
            StatusText = "Element picker cancelled.";
            return;
        }
        IsElementPickerActive = true;
        StatusText = "Element picker active. Click an element on the page to hide it. Press Escape to cancel.";
        ElementPickerRequested?.Invoke();
    }

    public void CompleteElementPick(string? selector)
    {
        IsElementPickerActive = false;
        if (string.IsNullOrWhiteSpace(selector))
        {
            StatusText = "Element picker cancelled.";
            return;
        }
        var host = Uri.TryCreate(Address, UriKind.Absolute, out var uri) ? uri.Host : "";
        if (host.Length == 0)
        {
            StatusText = "Cannot save element rule without a page domain.";
            return;
        }
        if (State.App.ElementRules.Add(host, selector))
        {
            StatusText = $"Element hidden on {host}: {selector}";
            Host.ShowSnackbar($"Element hiding rule added for {host}.");
            RefreshElementRuleState();
            ElementRulesChanged?.Invoke();
        }
        else
        {
            StatusText = "This element rule already exists.";
        }
    }

    [RelayCommand]
    private void ClearElementRules()
    {
        if (!HasElementRules) return;
        Host.ShowOverlay(new ConfirmDialogViewModel("Clear element hiding rules",
            "Remove all custom element hiding rules saved in this browser?", "Clear", () =>
            {
                State.App.ElementRules.Clear();
                RefreshElementRuleState();
                ElementRulesChanged?.Invoke();
                Host.ShowSnackbar("Element hiding rules cleared.");
            }));
    }

    [RelayCommand]
    private void ShowElementRules()
    {
        RefreshElementRuleState();
        var message = ElementRuleLines.Count == 0
            ? "No element hiding rules yet. Use Pick element to hide an element on a page."
            : "Saved hiding rules:\n" + string.Join("\n", ElementRuleLines);
        Host.ShowOverlay(new InfoSheetViewModel("Element hiding rules", message));
    }

    [RelayCommand]
    private void FloatVideo()
    {
        FloatVideoRequested?.Invoke();
    }

    public void ReportVideoResult(string? result)
    {
        StatusText = result switch
        {
            "started" => "Video opened in Picture-in-Picture.",
            "closed" => "Picture-in-Picture closed.",
            "unsupported" => "Picture-in-Picture is not supported on this page.",
            "no-video" => "No video found on this page.",
            _ => result ?? "Picture-in-Picture is not available.",
        };
        Host.ShowSnackbar(StatusText);
    }

    [RelayCommand]
    private void ClearBrowsingData()
    {
        Host.ShowOverlay(new ConfirmDialogViewModel("Clear browsing data",
            "Delete cookies, cache, history and site data from the in-app browser?", "Clear", () =>
            {
                ClearDataRequested?.Invoke();
            }));
    }

    public void ReportDataCleared()
    {
        BlockedCount = 0;
        BlockedLines.Clear();
        BlockedCountText = "0 blocked";
        OnPropertyChanged(nameof(HasBlocked));
        OnPropertyChanged(nameof(SidebarVisible));
        StatusText = "Browsing data cleared.";
        Host.ShowSnackbar("Browser cookies, cache, history and site data cleared.");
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
        OnPropertyChanged(nameof(SidebarVisible));
        StatusText = BlockedCountText + " in this window · request blocking works only in this browser window";
    }

    public void ReportPopupBlocked(Uri uri)
    {
        BlockedCount++;
        BlockedCountText = BlockedCount + " blocked";
        BlockedLines.Insert(0, $"Popup blocked: {uri.Host}");
        while (BlockedLines.Count > 12) BlockedLines.RemoveAt(BlockedLines.Count - 1);
        OnPropertyChanged(nameof(HasBlocked));
        OnPropertyChanged(nameof(SidebarVisible));
        StatusText = $"Popup blocked: {uri.Host}";
    }

    public void ReportError(string message)
    {
        IsLoading = false;
        StatusText = message;
        Host.ShowSnackbar(message);
    }

    private void RefreshElementRuleState()
    {
        var rules = State.App.ElementRules.Load();
        _elementRuleCount = rules.Count;
        ElementRuleLines.Clear();
        foreach (var rule in rules.OrderByDescending(r => r.CreatedUtc).Take(50)) ElementRuleLines.Add(rule.Line);
        OnPropertyChanged(nameof(ElementRulesLabel));
        OnPropertyChanged(nameof(HasElementRules));
        OnPropertyChanged(nameof(SidebarVisible));
        OnPropertyChanged(nameof(HasElementRuleLines));
    }

    private IReadOnlyList<string> SelectorsForHost(string host) => State.App.ElementRules.SelectorsForHost(host);

    public string BuildHidingCss(string host)
    {
        var selectors = SelectorsForHost(host);
        if (selectors.Count == 0) return "";
        return string.Join("\n", selectors.Select(s => s + " { display: none !important; visibility: hidden !important; }"));
    }

    private BrowserRequestFilter BuildFilter()
    {
        var rules = BrowserRuleSet.LoadFile(BrowserRuleFile());
        var allRules = State.App.RuleStore.Load();
        var blocked = allRules
            .Where(r => r.Enabled && r.List == RuleListKind.Blocklist && r.Type is "HOST-SUFFIX" or "HOST")
            .Select(r => r.Param);
        var compiled = State.App.Filters.EnabledDomains();
        return new BrowserRequestFilter(rules, blocked, compiled.Domains, compiled.CompiledListCount, allRules);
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
