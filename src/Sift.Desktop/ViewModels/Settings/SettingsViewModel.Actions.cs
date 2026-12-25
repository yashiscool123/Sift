using System.IO;
using Sift.Core.Backup;
using Sift.Core.Filters;
using Sift.Core.Updates;
using Sift.Core.Vpn;
using Sift.Desktop.Services;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels;

public sealed partial class SettingsViewModel
{
    private const string BackupFilter = "Sift backup (*.json)|*.json|All files (*.*)|*.*";
    private static readonly (string Label, int Days)[] RetentionChoices =
    [
        ("Keep all", 0),
        ("1 day", 1),
        ("3 days", 3),
        ("7 days", 7),
        ("30 days", 30),
    ];

    private string RetentionLabel()
    {
        var match = RetentionChoices.FirstOrDefault(c => c.Days == Settings.LogRetentionDays);
        return match.Label ?? $"{Settings.LogRetentionDays} days";
    }

    private void OpenFrequency()
    {
        var options = FilterAutoUpdateOptions();
        Host.ShowOverlay(new ChoiceSheetViewModel("Update frequency",
            "How often Sift updates all enabled filter lists when Enable auto-update is on. Updates run at app startup and then at this interval.",
            options, choice =>
            {
                Settings.FilterUpdateFrequency = choice;
                State.Save();
                UpdateDynamicRows();
                Host.ShowSnackbar($"Update frequency: {choice}.");
            }));
    }

    private IReadOnlyList<ChoiceOption> FilterAutoUpdateOptions() =>
        FilterAutoUpdate.Frequencies
            .Select(f => new ChoiceOption(f, f == "Manual" ? "Only update when you press Update" : $"Update enabled lists every {f}",
                string.Equals(f, Settings.FilterUpdateFrequency, StringComparison.OrdinalIgnoreCase)))
            .ToList();

    private void OpenVpnFrequency()
    {
        var options = VpnAutoUpdate.Frequencies
            .Select(f => new ChoiceOption(f, f == "Manual" ? "Only update when you press Refresh" : $"Update VPN servers every {f}",
                string.Equals(f, Settings.VpnUpdateFrequency, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        Host.ShowOverlay(new ChoiceSheetViewModel("VPN update frequency",
            "How often Sift refreshes the VPN and proxy catalogs when Enable VPN auto-update is on. Updates run at app start, on the app timer and from a background Windows task.",
            options, choice =>
            {
                Settings.VpnUpdateFrequency = choice;
                State.Save();
                UpdateDynamicRows();
                Host.ShowSnackbar($"VPN update frequency: {choice}.");
            }));
    }

    private void OpenRetention()
    {
        var options = RetentionChoices
            .Select(c => new ChoiceOption(c.Label, c.Days == 0 ? "Keep saved logs until you clear them" : $"Remove logs older than {c.Label}",
                c.Days == Settings.LogRetentionDays))
            .ToList();
        Host.ShowOverlay(new ChoiceSheetViewModel("Auto-delete old logs",
            "Query logs are saved on this PC. Sift drops entries older than the chosen window.",
            options, choice =>
            {
                var days = RetentionChoices.FirstOrDefault(c => c.Label == choice).Days;
                Settings.LogRetentionDays = days;
                State.Save();
                State.App.PruneQueryHistory();
                UpdateDynamicRows();
                Host.ShowSnackbar($"Log retention: {choice}.");
            }));
    }

    private void OpenUpdateChannel()
    {
        var options = UpdateCheckService.Channels
            .Select(c => new ChoiceOption(c, ChannelDescription(c), string.Equals(c, Settings.UpdateChannel, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        Host.ShowOverlay(new ChoiceSheetViewModel("Update channel",
            "Choose which public releases the update check looks at.",
            options, choice =>
            {
                Settings.UpdateChannel = choice;
                State.Save();
                UpdateDynamicRows();
                Host.ShowSnackbar($"Update channel: {choice}.");
            }));
    }

    private static string ChannelDescription(string channel) => channel switch
    {
        "Beta" => "Pre-release builds with beta, pre, or rc in the tag",
        "Nightly" => "Nightly builds",
        _ => "Stable public releases",
    };

    private void ViewDebugLog()
    {
        var lines = State.App.DebugLogTail(120);
        var text = lines.Count == 0
            ? "No debug log entries yet. Turn on Local Debug Logging, use Sift, then check again."
            : string.Join(Environment.NewLine, lines);
        Info("Local debug log", text);
    }

    private void ExportLogs()
    {
        var message = LogFileExporter.ExportWithDialog(Host, State);
        if (message.Length > 0) Host.ShowSnackbar(message);
    }

    private void ClearLogs() =>
        Host.ShowOverlay(new ConfirmDialogViewModel("Clear logs", "Delete all query logs from this session? This cannot be undone.", "Clear", () =>
        {
            State.App.ClearQueryHistory();
            Host.ShowSnackbar("Logs cleared.");
        }));

    private void ExportBackup() =>
        Host.ShowOverlay(new PassphraseSheetViewModel("Export backup",
            "Enter an optional passphrase to encrypt the backup file (AES-256-GCM). Leave it empty to save plain JSON.",
            "Choose file", allowEmpty: true, passphrase => SaveBackup(passphrase)));

    private void SaveBackup(string passphrase)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Sift backup",
            FileName = $"sift_backup_{DateTime.Now:yyyyMMdd_HHmmss}.json",
            Filter = BackupFilter,
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var backup = new SiftBackup
            {
                Settings = Settings.Clone(),
                Rules = State.RuleStore.Load(),
                FirewallRules = State.App.FirewallRules.Load(),
                FilterLists = State.App.Filters.Load(),
                VpnServers = State.App.VpnStore.Load().Select(s => new VpnServerBackup
                {
                    Id = s.Id,
                    Name = s.ProfileName.Length > 0 ? s.ProfileName : (s.HostName.Length > 0 ? s.HostName : s.IP),
                    Host = s.OpenVpnRemote.Length > 0 ? s.OpenVpnRemote : (s.IP.Length > 0 ? s.IP : s.HostName),
                    Port = s.OpenVpnPort,
                    Protocol = s.SupportsWireGuard ? "wireguard" : (s.SupportsOpenVpn ? "openvpn" : "vpn"),
                    Country = s.CountryLong,
                    CountryCode = s.CountryShort,
                    OpenVpnConfig = s.OpenVpnConfig,
                    WireGuardConfig = s.WireGuardConfig,
                }).ToList(),
            };
            var payload = SiftBackupService.Serialize(backup, passphrase);
            File.WriteAllText(dialog.FileName, payload);
            var kind = string.IsNullOrWhiteSpace(passphrase) ? "plain" : "encrypted";
            Host.ShowSnackbar($"Backup saved ({kind}) to {dialog.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Host.ShowSnackbar("Could not save backup: " + ex.Message);
        }
    }

    private void ImportBackup()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Sift backup",
            Filter = BackupFilter,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true) return;
        string payload;
        try
        {
            payload = File.ReadAllText(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Info("Import backup", "Could not read the backup file: " + ex.Message);
            return;
        }
        if (SiftBackupService.IsEncrypted(payload))
        {
            Host.ShowOverlay(new PassphraseSheetViewModel("Import backup",
                "This backup is encrypted. Enter its passphrase.", "Unlock", allowEmpty: false,
                passphrase => ParseAndConfirmBackup(payload, passphrase)));
            return;
        }
        ParseAndConfirmBackup(payload, null);
    }

    private void ParseAndConfirmBackup(string payload, string? passphrase)
    {
        var result = SiftBackupService.Parse(payload, passphrase);
        if (result.Backup is null)
        {
            Info("Import backup", result.Error ?? "The backup file could not be read.");
            return;
        }
        var backup = result.Backup;
        var created = backup.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        Host.ShowOverlay(new ConfirmDialogViewModel("Import backup",
            $"Restore {backup.Rules.Count} domain rule(s), {backup.FirewallRules.Count} firewall rule(s), {backup.FilterLists.Count} filter list(s), and {backup.VpnServers.Count} VPN server(s) from {created}? Current settings and saved lists are replaced.",
            "Import", () =>
            {
                State.App.ApplyBackup(backup);
                BuildItems();
                Detail = null;
                Host.ShowSnackbar("Backup imported.");
            }, isDanger: false));
    }

    private async void CheckForUpdates()
    {
        const string id = "update-check";
        Host.ShowSnackbar("Checking for updates…");
        State.App.Activities.Begin(id, "Update check", "Checking GitHub releases…");
        try
        {
            var result = await UpdateCheckService.CheckAsync(Settings.UpdateChannel, AppVersion.Current);
            State.App.Activities.Complete(id, "Update check finished.");
            Info("Check for updates", result.Message);
        }
        catch (Exception ex)
        {
            State.App.Activities.Fail(id, "Update check failed: " + ex.Message);
            Info("Check for updates", "Update check failed: " + ex.Message);
        }
    }
}
