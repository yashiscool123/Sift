using System.Collections.ObjectModel;
using Sift.Core;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Controls the local HTTPS filtering proxy, root certificate and Windows proxy settings.</summary>
public sealed partial class HttpsFilteringViewModel : PageViewModel
{
    private bool _loading;

    [ObservableProperty]
    private string _statusTitle = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _certText = "";

    [ObservableProperty]
    private string _countText = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _useBuiltInRules = true;

    public HttpsFilteringViewModel(IShell host, ShellState state) : base(host, state)
    {
        Refresh();
    }

    public ObservableCollection<string> SkippedDomains { get; } = [];
    public ObservableCollection<string> DebugLines { get; } = [];
    public bool HasSkipped => SkippedDomains.Count > 0;
    public bool ShowSkippedEmpty => SkippedDomains.Count == 0;
    public bool HasDebug => DebugLines.Count > 0;
    public bool ShowDebugEmpty => DebugLines.Count == 0;
    public string SkippedHint => "Skipped domains connect directly without HTTPS decryption or URL filtering. Add a domain to bypass filtering for banking, captive portals, or apps with pinned certificates.";
    public string DebugHint => "Recent proxy events. Enable Local Debug Logging in Settings to also save these lines to the debug log file.";
    public string BuiltInLabel => UseBuiltInRules ? "Built-in HTTPS rules: on" : "Built-in HTTPS rules: off";

    public string HowItWorks => "HTTPS filtering starts a local HTTP/HTTPS proxy on 127.0.0.1. Windows Internet Settings (proxy) is backed up and pointed to the proxy. Sift creates a local root CA in your CurrentUser trusted root store, signs per-site certificates, and blocks matching requests by URL. Blocked requests return a 403 page. URL filtering uses browser rules (when enabled), enabled compiled filter lists, and Domain Rules for every rule type. Whitelist rules win over blocks. Skipped domains are tunnelled without decryption. Apps that ignore the Windows proxy, use their own VPN, or pin certificates can bypass or fail. Turning filtering off restores your saved Windows proxy settings. Removing the certificate removes Sift from your trusted root store.";

    partial void OnUseBuiltInRulesChanged(bool value)
    {
        if (_loading) return;
        var result = State.App.HttpsFiltering.SetUseBuiltInRules(value);
        Message = result.Message;
        OnPropertyChanged(nameof(BuiltInLabel));
        RefreshDebug();
    }

    private void Refresh()
    {
        _loading = true;
        var status = State.App.HttpsFiltering.GetStatus();
        var config = State.App.HttpsFiltering.LoadConfig();
        IsEnabled = status.Enabled;
        UseBuiltInRules = config.UseBuiltInRules;
        _loading = false;
        StatusTitle = status.Enabled ? "HTTPS filtering is on" : "HTTPS filtering is off";
        StatusText = status.Status;
        CertText = status.CertInstalled
            ? $"Root certificate: trusted for current user (thumbprint {status.Thumbprint[..Math.Min(12, status.Thumbprint.Length)]}…)"
            : "Root certificate: not installed in current user trusted root store.";
        CountText = $"Proxy port {status.Port} · {status.RequestCount} requests · {status.BlockedCount} blocked · Windows proxy {(status.SystemProxySet ? "set to Sift" : "not set to Sift")}";
        SkippedDomains.Clear();
        foreach (var domain in config.SkippedDomains) SkippedDomains.Add(domain);
        OnPropertyChanged(nameof(HasSkipped));
        OnPropertyChanged(nameof(ShowSkippedEmpty));
        OnPropertyChanged(nameof(BuiltInLabel));
        RefreshDebug();
    }

    private void RefreshDebug()
    {
        DebugLines.Clear();
        foreach (var line in State.App.HttpsFiltering.DebugLines) DebugLines.Add(line);
        OnPropertyChanged(nameof(HasDebug));
        OnPropertyChanged(nameof(ShowDebugEmpty));
    }

    [RelayCommand]
    private async Task EnableAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = "Starting HTTPS filtering. Windows may ask you to trust the Sift root certificate…";
        Progress.Start("Starting HTTPS filtering", Message);
        State.App.Activities.Begin("https", "HTTPS filtering", Message);
        try
        {
            var result = await State.App.HttpsFiltering.EnableAsync();
            Message = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("https", "HTTPS filtering started.");
            }
            else
            {
                Progress.Fail(result.Message, "HTTPS filtering failed");
                State.App.Activities.Fail("https", result.Message);
            }
            Host.ShowSnackbar(result.Message);
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Disable()
    {
        var result = State.App.HttpsFiltering.Disable();
        Message = result.Message;
        Host.ShowSnackbar(result.Message);
        Refresh();
    }

    [RelayCommand]
    private void RemoveCertificate()
    {
        var result = State.App.HttpsFiltering.RemoveCertificate();
        Message = result.Message;
        Host.ShowSnackbar(result.Message);
        Refresh();
    }

    [RelayCommand]
    private void RefreshStatus()
    {
        Refresh();
        Host.ShowSnackbar("HTTPS filtering status refreshed.");
    }

    [RelayCommand]
    private void AddSkipped()
    {
        Host.ShowOverlay(new TextPromptSheetViewModel("Skip HTTPS domain",
            "Enter a domain to pass through without decryption or URL filtering, for example bank.example.com. Subdomains are included.",
            "",
            value =>
            {
                var domain = Sift.Core.Browser.BrowserElementRuleStore.NormalizeDomain(value);
                if (domain.Length == 0 || !DomainRuleValidator.IsValidDomain(domain))
                {
                    Host.ShowSnackbar("Enter a valid domain, for example example.com.");
                    return;
                }
                var list = State.App.HttpsFiltering.LoadConfig().SkippedDomains.ToList();
                if (list.Contains(domain, StringComparer.OrdinalIgnoreCase))
                {
                    Host.ShowSnackbar("This domain is already skipped.");
                    return;
                }
                list.Add(domain);
                var result = State.App.HttpsFiltering.SetSkippedDomains(list);
                Message = result.Message;
                Host.ShowSnackbar(result.Message);
                Refresh();
            }));
    }

    [RelayCommand]
    private void RemoveSkipped(string? domain)
    {
        if (domain is null) return;
        var list = State.App.HttpsFiltering.LoadConfig().SkippedDomains
            .Where(d => !string.Equals(d, domain, StringComparison.OrdinalIgnoreCase)).ToList();
        var result = State.App.HttpsFiltering.SetSkippedDomains(list);
        Message = result.Message;
        Host.ShowSnackbar("Domain removed from skipped list.");
        Refresh();
    }

    [RelayCommand]
    private void ClearSkipped()
    {
        if (SkippedDomains.Count == 0) return;
        State.App.HttpsFiltering.SetSkippedDomains([]);
        Host.ShowSnackbar("Skipped domains cleared.");
        Refresh();
    }

    [RelayCommand]
    private void ReloadDebug() => RefreshDebug();
}
