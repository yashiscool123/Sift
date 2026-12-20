using System.Collections.ObjectModel;
using Sift.Core.Vpn;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Overlays;

public sealed partial class VpnPurgeItem : ObservableObject
{
    private readonly Action _selectionChanged;

    public VpnPurgeItem(VpnServer server, Action selectionChanged)
    {
        Server = server;
        _selectionChanged = selectionChanged;
    }

    public VpnServer Server { get; }
    public string Title => $"{Server.CountryLong} · {Server.IP}";
    public string Detail => Server.IsMissingFromCatalog
        ? Server.LastCheckedUtc is null
            ? $"{Server.CatalogNote} · not scanned yet"
            : $"{Server.CatalogNote} · last scan: {Server.IsOnline switch { true => "online", false => "offline", _ => "not checked yet" }}"
        : string.IsNullOrWhiteSpace(Server.ScanNote)
            ? "Scan: offline"
            : $"Scan: offline · {Server.ScanNote}";

    [ObservableProperty]
    private bool _isSelected = true;

    partial void OnIsSelectedChanged(bool value) => _selectionChanged();
}

public sealed partial class VpnPurgeDialogViewModel : OverlayViewModel
{
    private readonly Action<IReadOnlyList<VpnServer>> _onConfirm;

    public VpnPurgeDialogViewModel(IReadOnlyList<VpnServer> nonWorking, Action<IReadOnlyList<VpnServer>> onConfirm)
    {
        _onConfirm = onConfirm;
        foreach (var server in nonWorking)
            Items.Add(new VpnPurgeItem(server, NotifySelectionChanged));
    }

    public override string Title => "Purge non-working servers";
    public ObservableCollection<VpnPurgeItem> Items { get; } = [];
    public string Message => $"{Items.Count} server(s) are non-working: scanned offline or not in the latest VPN Gate list. Choose the servers to remove from the saved VPN database.";
    public string SelectedCountText => $"{Items.Count(i => i.IsSelected)} of {Items.Count} selected";
    public bool HasSelection => Items.Any(i => i.IsSelected);
    public string ConfirmLabel => "Purge selected";

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in Items) item.IsSelected = true;
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var item in Items) item.IsSelected = false;
    }

    [RelayCommand]
    private void Confirm()
    {
        var selected = Items.Where(i => i.IsSelected).Select(i => i.Server).ToList();
        if (selected.Count == 0) return;
        _onConfirm(selected);
        RequestClose();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedCountText));
        OnPropertyChanged(nameof(HasSelection));
    }
}
