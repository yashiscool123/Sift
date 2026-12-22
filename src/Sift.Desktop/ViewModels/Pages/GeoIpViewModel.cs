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
        Progress.Start("Downloading GeoIP database", StatusMessage);
        State.App.Activities.Begin("geoip", "GeoIP database update", StatusMessage);
        try
        {
            var progress = new Progress<GeoIpUpdateProgress>(p =>
            {
                if (p.Percent is { } percent)
                {
                    Progress.Report(percent, p.Detail);
                    State.App.Activities.Report("geoip", percent, p.Detail);
                }
                else
                {
                    Progress.Update(p.Detail, indeterminate: true);
                    State.App.Activities.ReportIndeterminate("geoip", p.Detail);
                }
                StatusMessage = p.Detail;
            });
            var result = await _geoIp.UpdateAsync(progress: progress);
            StatusMessage = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("geoip", result.Message);
            }
            else
            {
                Progress.Fail(result.Message, "GeoIP update failed");
                State.App.Activities.Fail("geoip", result.Message);
            }
            Refresh();
            Host.ShowSnackbar(result.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
