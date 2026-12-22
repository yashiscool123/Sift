using System.Windows;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Manages the local named-pipe automation endpoint and its bearer token.</summary>
public sealed partial class AutomationViewModel : PageViewModel
{
    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private string _token = "";

    [ObservableProperty]
    private string _message = "";

    public AutomationViewModel(IShell host, ShellState state) : base(host, state)
    {
        EnsureToken();
        _isEnabled = Settings.AutomationEnabled;
        _token = Settings.AutomationToken;
    }

    public string StatusTitle => IsEnabled ? "Automation control is on" : "Automation control is off";
    public string StatusText => IsEnabled
        ? "External scripts can send commands through the local Sift.Automation named pipe with the bearer token."
        : "Turn on to allow authenticated local scripts to start, stop or toggle Sift filtering.";
    public string UsageText => "Pipe: Sift.Automation. Protocol: one line \"<COMMAND> <TOKEN>\" then read one response line. Commands: STATUS, START, STOP, TOGGLE, START_PROXY, STOP_PROXY, TOGGLE_PROXY. Local PowerShell example: scripts\\sift-automation.ps1 START <token>. The pipe accepts only the current Windows user.";
    public string TokenLabel => "BEARER TOKEN";
    public bool HasToken => Token.Length > 0;

    partial void OnIsEnabledChanged(bool value)
    {
        Settings.AutomationEnabled = value;
        EnsureToken();
        Token = Settings.AutomationToken;
        State.Save();
        OnPropertyChanged(nameof(StatusTitle));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(HasToken));
        Host.ShowSnackbar(value ? "Automation control enabled." : "Automation control disabled.");
    }

    partial void OnTokenChanged(string value) => OnPropertyChanged(nameof(HasToken));

    private void EnsureToken()
    {
        if (!string.IsNullOrWhiteSpace(Settings.AutomationToken)) return;
        Settings.AutomationToken = AutomationService.GenerateToken();
        State.Save();
    }

    [RelayCommand]
    private void CopyToken()
    {
        if (Token.Length == 0) return;
        try
        {
            Clipboard.SetText(Token);
            Message = "Automation token copied.";
            Host.ShowSnackbar("Automation token copied.");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Message = "Could not copy the token: " + ex.Message;
        }
    }

    [RelayCommand]
    private void Regenerate()
    {
        Settings.AutomationToken = AutomationService.GenerateToken();
        Token = Settings.AutomationToken;
        State.Save();
        Message = "Token regenerated. The old token no longer works.";
        Host.ShowSnackbar("Automation token regenerated.");
    }
}
