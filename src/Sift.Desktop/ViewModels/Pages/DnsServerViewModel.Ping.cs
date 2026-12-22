using CommunityToolkit.Mvvm.Input;
using Sift.Core.Dns;
using Sift.Desktop.ViewModels.Overlays;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class DnsServerViewModel
{
    partial void OnSortByPingChanged(bool value)
    {
        OnPropertyChanged(nameof(SortButtonLabel));
        ApplySort();
    }

    [RelayCommand]
    private void ToggleSortByPing() => SortByPing = !SortByPing;

    private void SyncSelectedRow()
    {
        var row = ProviderRows.FirstOrDefault(r => r.Provider.Id == SelectedProvider.Id);
        if (ReferenceEquals(_selectedRow, row)) return;
        _selectedRow = row;
        OnPropertyChanged(nameof(SelectedRow));
    }

    private void ApplySort()
    {
        var ordered = SortByPing
            ? _defaultOrder.OrderBy(r => r.SortKey).ToList()
            : _defaultOrder.ToList();
        if (ProviderRows.SequenceEqual(ordered)) return;
        var selected = SelectedRow;
        ProviderRows.Clear();
        foreach (var row in ordered) ProviderRows.Add(row);
        if (selected is not null && !ReferenceEquals(SelectedRow, selected))
        {
            _selectedRow = selected;
            OnPropertyChanged(nameof(SelectedRow));
        }
    }

    private int PingableProviderCount() => ProviderRows.Count(r => r.CanPing);

    private async Task<IReadOnlyList<DnsPingResult>> PingProvidersAsync(string title, string activityId)
    {
        var rowsById = ProviderRows.Where(r => r.CanPing).ToDictionary(r => r.Provider.Id);
        foreach (var row in rowsById.Values) row.MarkTesting();
        var total = rowsById.Count;
        PingNote = "Testing DNS servers…";
        Progress.Start(title, $"Testing 0/{total} DNS servers…", indeterminate: false);
        State.App.Activities.Begin(activityId, title, $"Testing 0/{total} DNS servers…", indeterminate: false);
        var pingProgress = new Progress<int>(done => RunOnUi(() =>
        {
            var detail = $"Testing DNS servers… {done}/{total}";
            PingNote = detail;
            var percent = total == 0 ? 0 : done * 100.0 / total;
            Progress.Report(percent, detail);
            State.App.Activities.Report(activityId, percent, detail);
        }));
        try
        {
            var results = await DnsPinger.PingAllAsync(
                rowsById.Values.Select(r => r.Provider),
                progress: pingProgress,
                onResult: result => RunOnUi(() =>
                {
                    if (rowsById.TryGetValue(result.Provider.Id, out var row))
                        row.ApplyResult(result.LatencyMs);
                }));
            Progress.Stop();
            State.App.Activities.Complete(activityId, "DNS server test complete.");
            ApplySort();
            return results;
        }
        catch (Exception ex)
        {
            Progress.Fail(ex.Message, "DNS server test failed");
            State.App.Activities.Fail(activityId, ex.Message);
            throw;
        }
    }

    [RelayCommand]
    private async Task PingAllAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        try
        {
            var results = await PingProvidersAsync("Testing DNS servers", "dns-ping");
            PingNote = $"Tested {results.Count} DNS servers. Ping times show next to each server. Sort by ping time to rank them.";
            Host.ShowSnackbar("DNS ping test complete.");
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or System.IO.IOException or InvalidOperationException)
        {
            PingNote = "";
            Host.ShowSnackbar("Ping all DNS failed: " + ex.Message);
        }
        finally
        {
            IsPinging = false;
        }
    }

    [RelayCommand]
    private async Task FastestDnsAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        try
        {
            var results = await PingProvidersAsync("Finding fastest DNS", "dns-ping");
            var fastest = DnsPinger.Fastest(results);
            if (fastest is null)
            {
                Host.ShowOverlay(new InfoSheetViewModel("Fastest DNS",
                    "No DNS server replied. Check the network connection and try again. No setting was changed."));
                return;
            }
            SelectedProvider = fastest.Provider;
            Host.ShowSnackbar($"Fastest DNS: {fastest.Provider.Name} ({fastest.LatencyMs} ms).");
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or System.IO.IOException or InvalidOperationException)
        {
            Host.ShowSnackbar("Fastest DNS failed: " + ex.Message);
        }
        finally
        {
            IsPinging = false;
            PingNote = "";
        }
    }
}
