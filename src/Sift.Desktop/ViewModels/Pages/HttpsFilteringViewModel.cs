using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Controls the local HTTPS filtering proxy, root certificate and Windows proxy settings.</summary>
public sealed partial class HttpsFilteringViewModel : PageViewModel
{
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

    public HttpsFilteringViewModel(IShell host, ShellState state) : base(host, state)
    {
        Refresh();
    }

    public string HowItWorks => "HTTPS filtering starts a local HTTP/HTTPS proxy on 127.0.0.1. Windows Internet Settings (proxy) is backed up and pointed to the proxy. Sift creates a local root CA in your CurrentUser trusted root store, signs per-site certificates, and blocks matching requests by URL. Blocked requests return a 403 page. URL filtering uses browser rules (ad domains and ad path patterns), enabled compiled filter lists, and Domain Rules blocklist entries. Apps that ignore the Windows proxy, use their own VPN, or pin certificates can bypass or fail. Turning filtering off restores your saved Windows proxy settings. Removing the certificate removes Sift from your trusted root store.";

    private void Refresh()
    {
        var status = State.App.HttpsFiltering.GetStatus();
        IsEnabled = status.Enabled;
        StatusTitle = status.Enabled ? "HTTPS filtering is on" : "HTTPS filtering is off";
        StatusText = status.Status;
        CertText = status.CertInstalled
            ? $"Root certificate: trusted for current user (thumbprint {status.Thumbprint[..Math.Min(12, status.Thumbprint.Length)]}…)"
            : "Root certificate: not installed in current user trusted root store.";
        CountText = $"Proxy port {status.Port} · {status.RequestCount} requests · {status.BlockedCount} blocked · Windows proxy {(status.SystemProxySet ? "set to Sift" : "not set to Sift")}";
    }

    [RelayCommand]
    private async Task EnableAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = "Starting HTTPS filtering. Windows may ask you to trust the Sift root certificate…";
        try
        {
            var result = await State.App.HttpsFiltering.EnableAsync();
            Message = result.Message;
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
}
