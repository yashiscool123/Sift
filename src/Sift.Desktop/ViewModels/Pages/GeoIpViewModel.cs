using System.Windows;
using Sift.Core.GeoIp;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Shows and updates the real on-device GeoIP country database.</summary>
public sealed partial class GeoIpViewModel : PageViewModel
{
    private readonly GeoIpService _geoIp;

    [ObservableProperty]
    private string _availabilityText = "";

    [ObservableProperty]
    private string _detailsText = "";

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isBusy;

    public GeoIpViewModel(IShell host, ShellState state) : base(host, state)
    {
        _geoIp = state.App.GeoIp;
        WeakEventManager<GeoIpService, EventArgs>.AddHandler(_geoIp, nameof(GeoIpService.Changed), OnGeoIpChanged);
        Refresh();
    }

    public string SourceNote => $"Source: sapics/ip-location-db user-country IPv4 CSV ({GeoIpService.SourceLicense}). Attribution: {GeoIpService.SourceAttribution}.";

    private void OnGeoIpChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) Refresh();
        else dispatcher.BeginInvoke(Refresh);
    }

    private void Refresh()
    {
        var status = _geoIp.GetStatus();
        AvailabilityText = status.Available ? "Database ready" : "Database not downloaded";
        DetailsText = status.Available
            ? $"{status.RecordCount:N0} IPv4 country ranges · {status.FileSizeBytes / 1024d / 1024d:0.0} MB · updated {status.UpdatedUtc?.ToLocalTime():yyyy-MM-dd HH:mm}"
            : "Traffic Destinations stays empty until the GeoIP database is downloaded.";
    }

    [RelayCommand]
    private async Task UpdateAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "Downloading GeoIP database from sapics/ip-location-db…";
        try
        {
            var result = await _geoIp.UpdateAsync();
            StatusMessage = result.Message;
            Refresh();
            Host.ShowSnackbar(result.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
