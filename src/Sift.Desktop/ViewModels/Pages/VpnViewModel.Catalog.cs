using System.IO;
using Sift.Core.Vpn;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class VpnViewModel
{
    private void UpdateCatalogNote()
    {
        var custom = _all.Count(s => s.IsCustomProfile);
        var publicConfigs = _all.Count(s => s.IsPublicConfig);
        var gate = _all.Where(s => !s.IsImportedProfile && s.Source == VpnServer.VpnGateSource).ToList();
        var publicListCount = _all.Count(s => !s.IsImportedProfile &&
            (s.Source == VpnServer.PublicVpnListSource || s.Source == VpnServer.PublicVpnListAllSource));
        var proxyFreeOnlyCount = _all.Count(s => !s.IsImportedProfile && s.Source == VpnServer.ProxyFreeOnlySource);
        var publicFeedCount = _all.Count(s => !s.IsImportedProfile && s.Source == VpnServer.PublicProxyFeedSource);
        var sstp = gate.Count(s => s.SupportsSstp && VpnProtocolPlanner.SstpHost(s).Length > 0);
        var l2tp = gate.Count(s => s.SupportsL2tp);
        var openVpn = gate.Count(s => s.SupportsOpenVpn || s.HasOpenVpnConfig);
        var softEther = gate.Count(s => s.SupportsSoftEther);
        var customNote = custom > 0 ? $" · {custom} custom profile(s)" : "";
        var publicNote = publicConfigs > 0 ? $" · {publicConfigs} public config(s)" : "";
        var publicListNote = publicListCount > 0 ? $" · {publicListCount} PublicVPNList" : "";
        var proxyFreeOnlyNote = proxyFreeOnlyCount > 0 ? $" · {proxyFreeOnlyCount} ProxyFreeOnly" : "";
        var publicFeedNote = publicFeedCount > 0 ? $" · {publicFeedCount} public proxy feeds" : "";
        CatalogNote = $"{gate.Count} VPN Gate servers · {sstp} SSTP · {l2tp} L2TP · {openVpn} OpenVPN · {softEther} SSL-VPN{customNote}{publicNote}{publicListNote}{proxyFreeOnlyNote}{publicFeedNote}";
    }

    [RelayCommand]
    private async Task ImportPublicConfigsAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ScanNote = "Downloading public .ovpn and .conf files…";
        Progress.Start("Importing public VPN configs", "Reading the public config list…");
        State.App.Activities.Begin("vpn-public", "Public VPN config import", "Reading the public config list…");
        var previous = _all.ToList();
        try
        {
            var configProgress = new Progress<PublicVpnConfigProgress>(p => RunOnUi(() =>
            {
                if (p.Stage == "listing")
                {
                    Progress.Update("Reading the public config list…", indeterminate: true);
                    State.App.Activities.ReportIndeterminate("vpn-public", "Reading the public config list…");
                    return;
                }
                var detail = p.Stage == "download"
                    ? $"Downloading public configs… {p.Done}/{p.Total}"
                    : $"Checking reachability… {p.Done}/{p.Total}";
                var percent = p.Total > 0 ? p.Done * 100.0 / p.Total : 0;
                Progress.Report(percent, detail);
                State.App.Activities.Report("vpn-public", percent, detail);
                ScanNote = detail;
            }));
            var result = await _publicConfigs.FetchAsync(progress: configProgress);
            if (result.Servers.Count == 0)
            {
                CatalogError = result.Error ?? "No public VPN configs were found.";
                Progress.Fail(CatalogError, "Import failed");
                State.App.Activities.Fail("vpn-public", CatalogError);
                Host.ShowSnackbar(CatalogError);
                return;
            }
            CatalogError = result.SourcesFailed > 0 ? $"{result.SourcesFailed} public config source(s) failed." : "";
            Progress.Update("Saving reachable configs…", indeterminate: true);
            State.App.Activities.ReportIndeterminate("vpn-public", "Saving reachable configs…");
            var added = 0;
            var replaced = 0;
            var fetchedIds = result.Servers.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var removedDead = _all.RemoveAll(s => s.IsPublicConfig && !fetchedIds.Contains(s.Id));
            foreach (var server in result.Servers)
            {
                var index = _all.FindIndex(s => s.Id == server.Id);
                if (index >= 0) { _all[index] = server; replaced++; }
                else { _all.Add(server); added++; }
            }
            if (!SaveCatalog())
            {
                _all = previous;
                Progress.Fail(ScanNote, "Import failed");
                State.App.Activities.Fail("vpn-public", ScanNote);
                Host.ShowSnackbar(ScanNote);
                return;
            }
            ApplyFilter();
            UpdateCatalogNote();
            var deadNote = result.UnreachableCount + removedDead > 0 ? $" · {result.UnreachableCount + removedDead} dead removed" : "";
            ScanNote = $"Public configs: {added} added, {replaced} updated, reachable only{deadNote} · {DateTime.Now:HH:mm}";
            Progress.Stop();
            State.App.Activities.Complete("vpn-public", ScanNote);
            var failed = result.SourcesFailed > 0 ? $" {result.SourcesFailed} source(s) failed." : "";
            Host.ShowSnackbar($"Imported {result.Servers.Count} reachable public VPN config(s).{deadNote}. Traffic is shared with the VPN server when connected.{failed}");
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    [RelayCommand]
    private void ImportProfile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import VPN profile",
            Filter = "VPN profiles (*.conf;*.ovpn)|*.conf;*.ovpn|WireGuard profile (*.conf)|*.conf|OpenVPN profile (*.ovpn)|*.ovpn",
            Multiselect = true,
        };
        if (dialog.ShowDialog() != true) return;
        var previous = _all.ToList();
        var added = 0;
        var replaced = 0;
        string? firstError = null;
        foreach (var path in dialog.FileNames)
        {
            var result = CustomVpnProfileParser.ImportFile(path);
            if (result.Profile is null)
            {
                firstError ??= Path.GetFileName(path) + ": " + result.Error;
                continue;
            }
            var index = _all.FindIndex(s => s.Id == result.Profile.Id);
            if (index >= 0)
            {
                _all[index] = result.Profile;
                replaced++;
            }
            else
            {
                _all.Add(result.Profile);
                added++;
            }
        }
        if (added + replaced > 0 && !SaveCatalog())
        {
            _all = previous;
            ApplyFilter();
            UpdateCatalogNote();
            Host.ShowSnackbar(ScanNote);
            return;
        }
        if (added + replaced > 0)
        {
            ApplyFilter();
            UpdateCatalogNote();
        }
        if (firstError is not null) Host.ShowSnackbar(firstError);
        else if (added + replaced > 0) Host.ShowSnackbar($"Imported {added} and replaced {replaced} profile(s).");
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;
        await RefreshCatalogAsync();
    }

    private async Task RefreshCatalogAsync()
    {
        IsBusy = true;
        CatalogNote = "Downloading VPN Gate, PublicVPNList, ProxyFreeOnly, public proxy feeds and X4BNet lists…";
        Progress.Start("Refreshing VPN servers", "Downloading VPN Gate, PublicVPNList, ProxyFreeOnly, public proxy feeds and X4BNet lists…");
        var saved = false;
        try
        {
            var result = await State.App.UpdateVpnCatalogAsync();
            if (!result.Success)
            {
                CatalogError = result.Message;
                Progress.Fail(result.Message, "VPN update failed");
                if (_all.Count > 0)
                {
                    UpdateCatalogNote();
                    Host.ShowSnackbar(result.Message);
                }
                else
                {
                    CatalogNote = result.Message;
                }
                return;
            }
            CatalogError = "";
            Progress.Update("Loading the updated server list…", indeterminate: true);
            var latest = await Task.Run(() => _store.Load());
            RunOnUi(() =>
            {
                _all = latest;
                ApplyFilter();
                UpdateCatalogNote();
                AutoUpdateNote = State.App.LastVpnAutoUpdateNote;
            });
            Progress.Stop();
            saved = true;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
        if (saved) OfferPurgeNonWorking();
    }

    [RelayCommand]
    private async Task ScanAllAsync()
    {
        if (IsBusy || _all.Count == 0) return;
        IsBusy = true;
        var total = _all.Count;
        ScanNote = $"Scanning 0/{total} servers…";
        Progress.Start("Scanning VPN servers", $"Scanning 0/{total} servers…", indeterminate: false);
        State.App.Activities.Begin("vpn-scan", "VPN server scan", $"Scanning 0/{total} servers…", indeterminate: false);
        var saved = false;
        try
        {
            var progress = new Progress<int>(done => RunOnUi(() =>
            {
                var detail = $"Scanning {done}/{total} servers…";
                ScanNote = detail;
                var percent = total == 0 ? 0 : done * 100.0 / total;
                Progress.Report(percent, detail);
                State.App.Activities.Report("vpn-scan", percent, detail);
            }));
            var scanned = await VpnServerScanner.ScanAsync(_all, progress);
            var previous = _all;
            _all = scanned.ToList();
            Progress.Update("Saving scan results…", indeterminate: true);
            saved = SaveCatalog();
            if (!saved) _all = previous;
            ApplyFilter();
            if (!saved)
            {
                Progress.Fail(ScanNote, "Scan failed");
                State.App.Activities.Fail("vpn-scan", ScanNote);
                return;
            }
            var online = _all.Count(s => !s.IsImportedProfile && s.IsOnline == true);
            var imported = _all.Count(s => s.IsImportedProfile);
            var gateCount = _all.Count - imported;
            ScanNote = $"Scan done: {online} online, {gateCount - online} offline" + (imported > 0 ? $" · {imported} imported profile(s) kept" : "") + $" · {DateTime.Now:HH:mm}";
            Progress.Stop();
            State.App.Activities.Complete("vpn-scan", ScanNote);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not save scan results: " + ex.Message;
            Progress.Fail(ScanNote, "Scan failed");
            State.App.Activities.Fail("vpn-scan", ScanNote);
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
        if (saved) OfferPurgeNonWorking();
    }

    private void OfferPurgeNonWorking()
    {
        var nonWorking = _all.Where(s => !s.IsImportedProfile && s.IsNonWorking).ToList();
        if (nonWorking.Count == 0) return;
        Host.ShowOverlay(new VpnPurgeDialogViewModel(nonWorking, PurgeServers));
    }

    private void PurgeServers(IReadOnlyList<VpnServer> servers)
    {
        try
        {
            var removed = _store.PurgeNonWorking(servers.SelectMany(s => new[] { s.Id, s.IP }));
            if (removed == 0)
            {
                Host.ShowSnackbar("No non-working servers were removed.");
                return;
            }
            _all = _store.Load();
            ApplyFilter();
            UpdateCatalogNote();
            ScanNote = $"Purged {removed} non-working server(s) · {_all.Count} servers kept";
            Host.ShowSnackbar($"Purged {removed} non-working VPN server(s).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not purge VPN servers: " + ex.Message;
            Host.ShowSnackbar(ScanNote);
        }
    }

    private bool SaveCatalog()
    {
        try
        {
            _store.Save(_all);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanNote = "Could not save the VPN server list: " + ex.Message;
            return false;
        }
    }
}
