using System.Collections.ObjectModel;
using Sift.Core.SystemIntegration;
using Sift.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace Sift.Desktop.ViewModels.Pages;

public sealed class FirewallAppRow
{
    public FirewallAppRow(InstalledApp app, bool isBlocked)
    {
        App = app;
        IsBlocked = isBlocked;
    }

    public InstalledApp App { get; }
    public bool IsBlocked { get; }
    public string Title => App.Name;
    public string Path => App.Path;
    public string StateText => IsBlocked ? "Blocked (outbound)" : "Allowed";
    public string ActionLabel => IsBlocked ? "Unblock" : "Block";
}

/// <summary>Real per-app firewall rules applied with Windows Firewall/WFP through the admin helper.</summary>
public sealed partial class FirewallViewModel : PageViewModel
{
    private List<InstalledApp> _apps = [];
    private List<FirewallRule> _rules = [];
    private readonly List<InstalledApp> _extraApps = [];
    private bool _masterReady;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedAppTab;

    [ObservableProperty]
    private string _selectedFilter;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEnabled;

    public FirewallViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedAppTab = "User Apps";
        _selectedFilter = "All";
        _rules = state.App.FirewallRules.Load();
        _apps = [];
        IsEnabled = state.App.Settings.FirewallEnabled;
        _masterReady = true;
        Rebuild();
        _ = LoadAppsAsync();
    }

    private async Task LoadAppsAsync(bool refreshRules = false)
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = "Scanning installed programs on this PC…";
        Progress.Start("Loading installed apps", StatusMessage);
        State.App.Activities.Begin("firewall-apps", "Firewall app scan", StatusMessage, isBackground: true);
        try
        {
            var apps = await Task.Run(InstalledAppCatalog.Load);
            if (refreshRules) _rules = State.App.FirewallRules.Load();
            _apps = apps;
            StatusMessage = $"Loaded {apps.Count} installed app(s).";
            Rebuild();
            Progress.Stop();
            State.App.Activities.Complete("firewall-apps", StatusMessage);
        }
        catch (Exception ex)
        {
            StatusMessage = "Could not load installed apps: " + ex.Message;
            Progress.Fail(StatusMessage, "App scan failed");
            State.App.Activities.Fail("firewall-apps", StatusMessage);
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_masterReady) return;
        _ = ApplyMasterAsync(value);
    }

    private async Task ApplyMasterAsync(bool value)
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = value
            ? "Waiting for administrator approval to apply saved firewall rules…"
            : "Waiting for administrator approval to remove Sift firewall rules…";
        Progress.Start(value ? "Enabling firewall protection" : "Disabling firewall protection", StatusMessage);
        State.App.Activities.Begin("firewall", "Windows Firewall", StatusMessage);
        try
        {
            var result = await FirewallSyncService.ApplyMasterAsync(State.App, value);
            StatusMessage = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("firewall", result.Message);
            }
            else
            {
                Progress.Fail(result.Message, "Firewall update failed");
                State.App.Activities.Fail("firewall", result.Message);
            }
            Host.ShowSnackbar(result.Message);
            if (!result.Success)
            {
                _masterReady = false;
                IsEnabled = State.App.Settings.FirewallEnabled;
                _masterReady = true;
            }
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(MasterTitle));
            OnPropertyChanged(nameof(MasterText));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public ObservableCollection<FirewallAppRow> Apps { get; } = [];
    public IReadOnlyList<string> AppTabs { get; } = ["User Apps", "System Apps"];
    public IReadOnlyList<string> Filters { get; } = ["All", "Blocked", "Allowed"];
    public bool HasApps => Apps.Count > 0;
    public bool ShowEmpty => !HasApps;
    public string StatusText => $"Protection {(IsEnabled ? "on" : "off")} · {_rules.Count(r => r.Kind == FirewallActions.App && r.Enabled)} app rule(s), {_rules.Count(r => r.Kind == FirewallActions.Port && r.Enabled)} port rule(s)";
    public string MasterTitle => IsEnabled ? "Firewall protection is on" : "Firewall protection is off";
    public string MasterText => IsEnabled
        ? "Saved rules are applied to Windows Firewall. Turn off to remove Sift rules from Windows Firewall and keep your saved rules."
        : "Saved rules are not applied. Turn on to apply saved app and port rules to Windows Firewall.";
    public string EmptyTitle => SearchText.Trim().Length > 0 ? "No matching apps" : "No apps found";
    public string EmptyText => "Windows Firewall rules created by Sift need administrator approval. Choose another filter or search.";
    public string MobileDataNote => "Windows PCs usually have no mobile data, and firewall rules apply to all Windows network profiles (Domain, Private, Public).";
    public string HowItWorks => "Block adds a Windows Firewall (WFP) outbound block rule for the selected program. Rules persist in Windows Firewall and across reboots. Port Rules block or allow inbound or outbound TCP/UDP ports. Each change asks for administrator approval.";

    partial void OnSearchTextChanged(string value) => Rebuild();
    partial void OnSelectedAppTabChanged(string value) => Rebuild();
    partial void OnSelectedFilterChanged(string value) => Rebuild();

    private void Rebuild()
    {
        var all = _apps.Concat(_extraApps).GroupBy(a => a.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        IEnumerable<InstalledApp> query = all.Where(a => SelectedAppTab == "System Apps" ? a.IsSystem : !a.IsSystem);
        var text = SearchText.Trim();
        if (text.Length > 0)
            query = query.Where(a => a.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || a.Path.Contains(text, StringComparison.OrdinalIgnoreCase));
        var rows = query.Select(a => new FirewallAppRow(a, IsBlocked(a.Path)));
        if (SelectedFilter == "Blocked") rows = rows.Where(r => r.IsBlocked);
        else if (SelectedFilter == "Allowed") rows = rows.Where(r => !r.IsBlocked);
        Apps.Clear();
        foreach (var row in rows.OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase)) Apps.Add(row);
        OnPropertyChanged(nameof(HasApps));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(MasterTitle));
        OnPropertyChanged(nameof(MasterText));
    }

    private bool IsBlocked(string path) => _rules.Any(r =>
        r.Kind == FirewallActions.App && r.Enabled &&
        string.Equals(r.Action, FirewallActions.Block, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(r.ProgramPath, path, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private async Task ToggleBlockAsync(FirewallAppRow? row)
    {
        if (row is null || IsBusy) return;
        IsBusy = true;
        StatusMessage = "Waiting for administrator approval to update Windows Firewall…";
        Progress.Start("Updating Windows Firewall", StatusMessage);
        State.App.Activities.Begin("firewall", "Windows Firewall", StatusMessage);
        try
        {
            var previous = _rules.ToList();
            var next = _rules.ToList();
            var existing = next.FirstOrDefault(r => r.Kind == FirewallActions.App && string.Equals(r.ProgramPath, row.Path, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                next.Remove(existing);
            }
            else
            {
                next.Add(new FirewallRule
                {
                    Id = Guid.NewGuid().ToString("N")[..12],
                    Kind = FirewallActions.App,
                    Name = row.Title,
                    ProgramPath = row.Path,
                    Direction = "Outbound",
                    Action = FirewallActions.Block,
                    Enabled = true,
                });
            }
            var result = await FirewallSyncService.ApplyAsync(State.App, next, previous);
            if (result.Success) _rules = next;
            StatusMessage = result.Message;
            if (result.Success)
            {
                Progress.Stop();
                State.App.Activities.Complete("firewall", result.Message);
            }
            else
            {
                Progress.Fail(result.Message, "Firewall update failed");
                State.App.Activities.Fail("firewall", result.Message);
            }
            Host.ShowSnackbar(result.Message);
            Rebuild();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void BrowseApp()
    {
        var dialog = new OpenFileDialog { Title = "Choose a program for a firewall rule", Filter = "Programs (*.exe)|*.exe" };
        if (dialog.ShowDialog() != true) return;
        _extraApps.Add(new InstalledApp(System.IO.Path.GetFileNameWithoutExtension(dialog.FileName), dialog.FileName,
            dialog.FileName.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)));
        Rebuild();
    }

    [RelayCommand]
    private async Task RefreshAppsAsync()
    {
        await LoadAppsAsync(refreshRules: true);
        Host.ShowSnackbar(StatusMessage);
    }

    [RelayCommand]
    private void OpenPortRules() => Host.Navigate(new PortRulesViewModel(Host, State));
}

public sealed class PortRuleRow
{
    public PortRuleRow(FirewallRule rule) => Rule = rule;
    public FirewallRule Rule { get; }
    public string Title => $"{Rule.Direction} {Rule.Protocol} port {Rule.Port} · {Rule.Action}";
    public string Detail => $"{Rule.Name} · created {Rule.CreatedUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
}

/// <summary>Adds and removes real TCP/UDP port rules applied with Windows Firewall through UAC.</summary>
public sealed partial class PortRulesViewModel : PageViewModel
{
    private List<FirewallRule> _rules;

    [ObservableProperty]
    private string _newPort = "";

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedProtocol;

    [ObservableProperty]
    private string _selectedDirection;

    [ObservableProperty]
    private string _selectedAction;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isBusy;

    public PortRulesViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedProtocol = "TCP";
        _selectedDirection = "Outbound";
        _selectedAction = "Block";
        _rules = state.App.FirewallRules.Load();
        Rebuild();
    }

    public ObservableCollection<PortRuleRow> Rules { get; } = [];
    public IReadOnlyList<string> Protocols { get; } = ["TCP", "UDP"];
    public IReadOnlyList<string> Directions { get; } = ["Outbound", "Inbound"];
    public IReadOnlyList<string> Actions { get; } = ["Block", "Allow"];
    public bool HasRules => Rules.Count > 0;
    public bool ShowEmpty => !HasRules;
    public string EmptyTitle => SearchText.Trim().Length > 0 ? "No matching port rules" : "No port rules yet";
    public string EmptyText => SearchText.Trim().Length > 0
        ? "Try another search term."
        : "Add a TCP or UDP port rule above. Windows Firewall applies it after administrator approval.";

    partial void OnSearchTextChanged(string value) => Rebuild();

    private void Rebuild()
    {
        Rules.Clear();
        var text = SearchText.Trim();
        foreach (var rule in _rules.Where(r => r.Kind == FirewallActions.Port && r.Enabled).OrderByDescending(r => r.CreatedUtc))
        {
            var row = new PortRuleRow(rule);
            if (text.Length == 0 || row.Title.Contains(text, StringComparison.OrdinalIgnoreCase) || row.Detail.Contains(text, StringComparison.OrdinalIgnoreCase))
                Rules.Add(row);
        }
        OnPropertyChanged(nameof(HasRules));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }

    [RelayCommand]
    private async Task AddPortRuleAsync()
    {
        if (IsBusy) return;
        if (!int.TryParse(NewPort.Trim(), out var port) || port is < 1 or > 65535)
        {
            StatusMessage = "Enter a port number from 1 to 65535.";
            return;
        }
        IsBusy = true;
        StatusMessage = "Waiting for administrator approval to update Windows Firewall…";
        Progress.Start("Adding port rule", StatusMessage);
        State.App.Activities.Begin("firewall", "Windows Firewall", StatusMessage);
        try
        {
            var previous = _rules.ToList();
            var next = _rules.ToList();
            next.Add(new FirewallRule
            {
                Id = Guid.NewGuid().ToString("N")[..12],
                Kind = FirewallActions.Port,
                Name = $"{SelectedDirection} {SelectedProtocol} {port}",
                Direction = SelectedDirection,
                Protocol = SelectedProtocol,
                Port = port,
                Action = SelectedAction,
                Enabled = true,
            });
            var result = await FirewallSyncService.ApplyAsync(State.App, next, previous);
            if (result.Success)
            {
                _rules = next;
                NewPort = "";
                Progress.Stop();
                State.App.Activities.Complete("firewall", result.Message);
            }
            else
            {
                Progress.Fail(result.Message, "Port rule failed");
                State.App.Activities.Fail("firewall", result.Message);
            }
            StatusMessage = result.Message;
            Host.ShowSnackbar(result.Message);
            Rebuild();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeletePortRuleAsync(PortRuleRow? row)
    {
        if (row is null || IsBusy) return;
        IsBusy = true;
        StatusMessage = "Waiting for administrator approval to update Windows Firewall…";
        Progress.Start("Deleting port rule", StatusMessage);
        State.App.Activities.Begin("firewall", "Windows Firewall", StatusMessage);
        try
        {
            var previous = _rules.ToList();
            var next = _rules.Where(r => !string.Equals(r.Id, row.Rule.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var result = await FirewallSyncService.ApplyAsync(State.App, next, previous);
            if (result.Success)
            {
                _rules = next;
                Progress.Stop();
                State.App.Activities.Complete("firewall", result.Message);
            }
            else
            {
                Progress.Fail(result.Message, "Port rule failed");
                State.App.Activities.Fail("firewall", result.Message);
            }
            StatusMessage = result.Message;
            Host.ShowSnackbar(result.Message);
            Rebuild();
        }
        finally
        {
            IsBusy = false;
        }
    }
}
