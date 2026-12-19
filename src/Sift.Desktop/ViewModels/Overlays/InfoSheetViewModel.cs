using Sift.Core.Models;
using Sift.Desktop.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Overlays;

public sealed class InfoSheetViewModel : OverlayViewModel
{
    public InfoSheetViewModel(string title, string message, string icon = Glyphs.Info, string buttonLabel = "OK")
    {
        Title = title;
        Message = message;
        Icon = icon;
        ButtonLabel = buttonLabel;
    }

    public override string Title { get; }
    public string Message { get; }
    public string Icon { get; }
    public string ButtonLabel { get; }
}

public sealed partial class ConfirmDialogViewModel : OverlayViewModel
{
    private readonly Action _onConfirm;

    public ConfirmDialogViewModel(string title, string message, string confirmLabel, Action onConfirm, bool isDanger = true)
    {
        Title = title;
        Message = message;
        ConfirmLabel = confirmLabel;
        _onConfirm = onConfirm;
        IsDanger = isDanger;
    }

    public override string Title { get; }
    public string Message { get; }
    public string ConfirmLabel { get; }
    public bool IsDanger { get; }
    public string CancelLabel => "Cancel";

    [RelayCommand]
    private void Confirm()
    {
        _onConfirm();
        RequestClose();
    }
}

public sealed partial class DnsResponseSheetViewModel : OverlayViewModel
{
    private readonly IShell _host;
    private readonly ShellState _state;

    [ObservableProperty]
    private DnsResponseType _option;

    [ObservableProperty]
    private string _customIp = "";

    [ObservableProperty]
    private string _errorText = "";

    public DnsResponseSheetViewModel(IShell host, ShellState state)
    {
        _host = host;
        _state = state;
        _option = state.Settings.DnsResponseType;
        _customIp = state.Settings.CustomBlockIp;
    }

    public override string Title => "DNS response type";
    public bool HasError => ErrorText.Length > 0;
    public bool IsCustom => Option == DnsResponseType.CustomIp;
    public string CustomIpLabel => "Blocked IP address";

    public bool IsNxdomain
    {
        get => Option == DnsResponseType.Nxdomain;
        set { if (value) Option = DnsResponseType.Nxdomain; }
    }

    public bool IsRefused
    {
        get => Option == DnsResponseType.Refused;
        set { if (value) Option = DnsResponseType.Refused; }
    }

    public bool IsCustomOption
    {
        get => Option == DnsResponseType.CustomIp;
        set { if (value) Option = DnsResponseType.CustomIp; }
    }

    partial void OnOptionChanged(DnsResponseType value)
    {
        OnPropertyChanged(nameof(IsNxdomain));
        OnPropertyChanged(nameof(IsRefused));
        OnPropertyChanged(nameof(IsCustomOption));
        OnPropertyChanged(nameof(IsCustom));
        ErrorText = "";
    }

    partial void OnErrorTextChanged(string value) => OnPropertyChanged(nameof(HasError));

    [RelayCommand]
    private void Save()
    {
        if (Option == DnsResponseType.CustomIp)
        {
            var ip = CustomIp.Trim();
            if (!System.Net.IPAddress.TryParse(ip, out var address) ||
                address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                ErrorText = "Enter a valid IPv4 address, for example 0.0.0.0.";
                return;
            }
            Settings.CustomBlockIp = ip;
        }
        Settings.DnsResponseType = Option;
        _state.Save();
        _host.ShowSnackbar("DNS response type saved.");
        _state.App.RefreshEngineInBackground();
        RequestClose();
    }

    private AppSettings Settings => _state.Settings;
}
