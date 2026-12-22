using System.IO;
using System.Text.Json;
using System.Windows;
using Sift.Core.Engine;
using Sift.Core.Storage;
using Sift.Core.SystemIntegration;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Controls the UAC-installed Windows service, system DNS and reboot recovery.</summary>
public sealed partial class SystemProtectionViewModel : PageViewModel
{
    [ObservableProperty]
    private string _statusTitle = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _dnsText = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEnabled;

    public SystemProtectionViewModel(IShell host, ShellState state) : base(host, state)
    {
        Refresh();
    }

    public string WhatItDoes => "System protection installs a Windows service that runs at boot (SiftProtection). It starts the local Go DNS engine on 127.0.0.1:53, saves your current IPv4 DNS settings, and points active physical adapters to 127.0.0.1. Windows then sends DNS queries through Sift for every app that uses system DNS. Disable restores your saved DNS. Reboot recovery keeps the saved backup and the service reapplies it after startup. Built-in DoH in some apps and browsers can bypass system DNS.";

    private void Refresh()
    {
        var config = JsonFileStore.Load(MachinePaths.ServiceConfigFile, () => new ServiceConfig { ProtectionEnabled = false });
        var status = JsonFileStore.Load(MachinePaths.ServiceStatusFile, () => new ServiceStatus { State = "Missing", Message = "Service is not installed or has not run." });
        var backup = DnsManager.TryLoadBackup();
        IsEnabled = config.ProtectionEnabled && status.State == "Running";
        StatusTitle = status.State switch
        {
            "Running" => "System protection is on",
            "Error" => "Service error",
            "Stopped" => "Service stopped",
            _ => "System protection is off",
        };
        StatusText = status.State == "Missing"
            ? "The SiftProtection service is not installed."
            : $"{status.Message} (updated {status.UpdatedUtc.ToLocalTime():HH:mm:ss})";
        DnsText = backup is null
            ? "DNS backup: none saved."
            : $"DNS backup: {backup.Adapters.Count} adapter(s) saved at {backup.CapturedUtc.ToLocalTime():yyyy-MM-dd HH:mm}.";
    }

    [RelayCommand]
    private async Task EnableAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = "Preparing system protection and waiting for administrator approval…";
        Progress.Start("Enabling system protection", Message);
        State.App.Activities.Begin("system-protection", "System protection", Message);
        try
        {
            var engine = EngineProcessHost.FindEngine();
            if (engine is null)
            {
                Message = "DNS engine file not found. Build native/sift-engine first.";
                Progress.Fail(Message, "System protection failed");
                State.App.Activities.Fail("system-protection", Message);
                return;
            }
            var options = await Task.Run(() =>
            {
                var extra = new List<string>(Sift.Core.Ml.MlRuleFile.FormatLines(Settings.MlDynamicRules, Settings.MlExceptions));
                foreach (var raw in Settings.MlExceptions)
                {
                    var domain = Sift.Core.DomainRuleValidator.SanitizeDomain(raw);
                    if (domain.StartsWith("*.", StringComparison.Ordinal)) domain = domain[2..];
                    if (domain.Length > 0) extra.Add($"ML-EXCEPTION,{domain},PASS");
                }
                EngineRuleFile.Write(AppPaths.EngineRulesFile, State.App.RuleStore.Load(), extra);
                var artifacts = State.App.Filters.EnabledArtifacts();
                return EngineOptions.FromSettings(Settings, AppPaths.EngineRulesFile, 53,
                    artifacts.Select(a => a.Trie), artifacts.Select(a => a.Bloom));
            });
            var config = new ServiceConfig
            {
                ProtectionEnabled = true,
                Engine = options,
                EngineExePath = engine,
                UpdatedUtc = DateTimeOffset.UtcNow,
            };
            var configFile = Path.Combine(Path.GetTempPath(), "sift-service-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                await File.WriteAllTextAsync(configFile, JsonSerializer.Serialize(config));
                var result = await AdminLauncher.RunAsync($"system-enable \"{configFile}\"");
                Message = result.Message;
                if (result.Success)
                {
                    Progress.Stop();
                    State.App.Activities.Complete("system-protection", "System protection is on.");
                }
                else
                {
                    Progress.Fail(result.Message, "System protection failed");
                    State.App.Activities.Fail("system-protection", result.Message);
                }
                Host.ShowSnackbar(result.Message);
            }
            finally
            {
                try { if (File.Exists(configFile)) File.Delete(configFile); } catch (Exception) { }
            }
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DisableAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = "Stopping the service and restoring your saved DNS…";
        Progress.Start("Disabling system protection", Message);
        State.App.Activities.Begin("system-protection", "System protection", Message);
        try
        {
            var result = await AdminLauncher.RunAsync("system-disable");
            Message = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("system-protection", "System protection is off.");
            }
            else
            {
                Progress.Fail(result.Message, "System protection failed");
                State.App.Activities.Fail("system-protection", result.Message);
            }
            Host.ShowSnackbar(result.Message);
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UninstallAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Message = "Removing the service and restoring DNS…";
        Progress.Start("Uninstalling system protection", Message);
        State.App.Activities.Begin("system-protection", "System protection", Message);
        try
        {
            var result = await AdminLauncher.RunAsync("service-uninstall");
            Message = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("system-protection", "System protection service removed.");
            }
            else
            {
                Progress.Fail(result.Message, "Service uninstall failed");
                State.App.Activities.Fail("system-protection", result.Message);
            }
            Host.ShowSnackbar(result.Message);
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RefreshStatus()
    {
        Refresh();
        Host.ShowSnackbar("System protection status refreshed.");
    }
}
