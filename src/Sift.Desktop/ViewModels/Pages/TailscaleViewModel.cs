using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Sift.Core.Tailscale;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Real Tailscale module that drives the installed tailscale.exe CLI.</summary>
public sealed partial class TailscaleViewModel : PageViewModel
{
    private TailscaleStatus _status = new();

    [ObservableProperty]
    private string _statusTitle = "Tailscale";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _selfText = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isInstalled;

    public TailscaleViewModel(IShell host, ShellState state) : base(host, state)
    {
        _ = RefreshAsync();
    }

    public ObservableCollection<TailscalePeer> Peers { get; } = [];
    public bool HasPeers => Peers.Count > 0;
    public bool ShowPeerEmpty => !HasPeers && IsInstalled;
    public bool ShowInstallHelp => !IsInstalled;
    public string PeerEmptyText => _status.CliAvailable
        ? "No peers reported. Sign in to Tailscale in the Tailscale app, then refresh."
        : "tailscale.exe was not found. Install Tailscale for Windows to use this module.";
    public string InstallHelp => "Tailscale for Windows is not installed on this PC. Install it from tailscale.com/download/windows and sign in. Sift uses the installed tailscale.exe CLI for status, connect, disconnect, logout and exit nodes. It does not bundle Tailscale or change its service.";
    public string HowItWorks => "This module is a front end for the real Tailscale CLI. Connect runs tailscale up, Disconnect runs tailscale down, Logout runs tailscale logout. Exit node buttons run tailscale set --exit-node=<ip>. Ping runs tailscale ping and Send file runs tailscale file cp (Taildrop). Sign-in and account management stay in Tailscale.";

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Progress.Start("Refreshing Tailscale", "Reading status from tailscale.exe…");
        State.App.Activities.Begin("tailscale", "Tailscale status", "Reading status from tailscale.exe…");
        try
        {
            var client = State.App.Tailscale;
            var status = await client.GetStatusAsync();
            RunOnUi(() => Apply(status));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            Message = "Tailscale refresh failed: " + ex.Message;
            Progress.Fail(Message, "Tailscale refresh failed");
            State.App.Activities.Fail("tailscale", Message);
            IsBusy = false;
        }
    }

    private void Apply(TailscaleStatus status)
    {
        _status = status;
        IsInstalled = status.Installed && status.CliAvailable;
        StatusTitle = !status.Installed ? "Tailscale is not installed"
            : status.IsConnected ? "Tailscale is connected"
            : "Tailscale is " + (string.IsNullOrWhiteSpace(status.BackendState) ? "not connected" : status.BackendState);
        StatusText = status.Summary;
        if (!string.IsNullOrWhiteSpace(status.Error)) StatusText += " " + status.Error;
        SelfText = status.IsConnected ? $"This PC: {status.SelfName} {status.SelfIp}".Trim() : "";
        Peers.Clear();
        foreach (var peer in status.Peers) Peers.Add(peer);
        OnPropertyChanged(nameof(HasPeers));
        OnPropertyChanged(nameof(ShowPeerEmpty));
        OnPropertyChanged(nameof(ShowInstallHelp));
        OnPropertyChanged(nameof(PeerEmptyText));
        Progress.Stop();
        State.App.Activities.Complete("tailscale", "Tailscale status refreshed.");
        IsBusy = false;
    }

    [RelayCommand]
    private Task ConnectAsync() => RunCommandAsync("Connect", client => client.UpAsync());

    [RelayCommand]
    private Task DisconnectAsync() => RunCommandAsync("Disconnect", client => client.DownAsync());

    [RelayCommand]
    private Task LogoutAsync() => RunCommandAsync("Logout", client => client.LogoutAsync());

    [RelayCommand]
    private Task ToggleExitNodeAsync(TailscalePeer? peer)
    {
        if (peer is null) return Task.CompletedTask;
        return RunCommandAsync(peer.ActiveExitNode ? "Stop exit node" : "Use exit node", client =>
            client.SetExitNodeAsync(peer.ActiveExitNode ? null : peer.Ip));
    }

    private async Task RunCommandAsync(string label, Func<TailscaleClient, Task<(bool Success, string Output)>> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = label + "…";
        Progress.Start($"Tailscale {label}", Message);
        State.App.Activities.Begin("tailscale-cmd", $"Tailscale {label}", Message);
        try
        {
            var result = await action(State.App.Tailscale);
            Message = result.Success ? $"{label}: done. {result.Output}".Trim() : $"{label} failed: {result.Output}";
            if (result.Success)
            {
                Progress.Update("Refreshing Tailscale status…", indeterminate: true);
                State.App.Activities.Complete("tailscale-cmd", Message);
            }
            else
            {
                Progress.Fail(Message, $"Tailscale {label} failed");
                State.App.Activities.Fail("tailscale-cmd", Message);
            }
            Host.ShowSnackbar(Message);
            IsBusy = false;
            await RefreshAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            Message = $"{label} failed: {ex.Message}";
            Progress.Fail(Message, $"Tailscale {label} failed");
            State.App.Activities.Fail("tailscale-cmd", Message);
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task PingPeerAsync(TailscalePeer? peer)
    {
        if (peer is null || !IsInstalled) return Task.CompletedTask;
        var target = peer.Ip.Length > 0 ? peer.Ip : peer.Name;
        return RunCommandAsync("Ping " + peer.Name, client => client.PingAsync(target));
    }

    [RelayCommand]
    private Task SendFileAsync(TailscalePeer? peer)
    {
        if (peer is null || !IsInstalled) return Task.CompletedTask;
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Send file with Taildrop" };
        if (dialog.ShowDialog() != true) return Task.CompletedTask;
        var target = peer.Ip.Length > 0 ? peer.Ip : peer.Name;
        return RunCommandAsync("Taildrop send", client => client.SendFileAsync(target, dialog.FileName));
    }

    [RelayCommand]
    private void OpenDownload()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://tailscale.com/download/windows") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Host.ShowSnackbar("Could not open the download page: " + ex.Message);
        }
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }
}
