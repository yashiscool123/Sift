using System.Collections.ObjectModel;
using Sift.Core;
using Sift.Core.Models;
using Sift.Core.Rules;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class DomainRulesViewModel : PageViewModel
{
    private readonly List<DomainRule> _allRules;

    [ObservableProperty]
    private string _selectedTab;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private bool _isReordering;

    public DomainRulesViewModel(IShell host, ShellState state) : base(host, state)
    {
        _allRules = state.RuleStore.Load();
        _selectedTab = "Blocklist";
        Refresh();
    }

    public IReadOnlyList<string> Tabs { get; } = ["Whitelist", "Blocklist", "SNI Proxy"];
    public ObservableCollection<DomainRule> VisibleRules { get; } = [];

    public bool IsSniTab => SelectedTab == "SNI Proxy";
    public bool ShowList => !IsSniTab;
    public bool IsSearchVisible => ShowList;
    public string CountText => IsSniTab ? "" : $"{VisibleRules.Count} rule{(VisibleRules.Count == 1 ? "" : "s")}";
    public bool ShowEmpty => ShowList && VisibleRules.Count == 0;
    public bool ShowRules => ShowList && VisibleRules.Count > 0;
    public string EmptyText => SearchText.Trim().Length > 0
        ? "No matches."
        : CurrentList == RuleListKind.Whitelist ? "No whitelist rules yet." : "No blocklist rules yet.";
    public string EmptyHint => SearchText.Trim().Length > 0
        ? "Clear the search to see all rules."
        : "Use Add to create a rule, or Import to paste a list. Rules are saved on this PC.";
    public string SniTitle => "SNI proxy rules";
    public string SniText => "SNI proxy rules are Android-only. They need a TLS routing tunnel that routes connections by SNI. The Windows local DNS engine does not route TLS connections, so no SNI rule is stored. Use HTTPS Filtering for a local HTTP/HTTPS proxy on Windows.";

    private RuleListKind CurrentList => SelectedTab == "Whitelist" ? RuleListKind.Whitelist : RuleListKind.Blocklist;

    partial void OnSelectedTabChanged(string value) => Refresh();
    partial void OnSearchTextChanged(string value) => Refresh();

    private void Refresh()
    {
        VisibleRules.Clear();
        if (!IsSniTab)
        {
            var query = SearchText.Trim();
            var list = CurrentList;
            foreach (var rule in _allRules.Where(r => r.List == list))
            {
                if (query.Length == 0 || rule.Param.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    rule.RuleLine.Contains(query, StringComparison.OrdinalIgnoreCase))
                    VisibleRules.Add(rule);
            }
        }
        OnPropertyChanged(nameof(IsSniTab));
        OnPropertyChanged(nameof(ShowList));
        OnPropertyChanged(nameof(IsSearchVisible));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowRules));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(EmptyHint));
    }

    [RelayCommand]
    private void Add()
    {
        if (IsSniTab)
        {
            Host.ShowOverlay(new InfoSheetViewModel(SniTitle, SniText));
            return;
        }
        Host.ShowOverlay(new AddRuleSheetViewModel(this, CurrentList, null));
    }

    [RelayCommand]
    private void Edit(DomainRule? rule)
    {
        if (rule is null) return;
        Host.ShowOverlay(new AddRuleSheetViewModel(this, rule.List, rule));
    }

    [RelayCommand]
    private void Delete(DomainRule? rule)
    {
        if (rule is null) return;
        Host.ShowOverlay(new ConfirmDialogViewModel("Delete rule", $"Delete the rule {rule.RuleLine}?", "Delete", () =>
        {
            if (_allRules.RemoveAll(r => r.Id == rule.Id) > 0)
            {
                Persist();
                Host.ShowSnackbar("Rule deleted.");
            }
        }));
    }

    [RelayCommand]
    private void Import()
    {
        if (IsSniTab)
        {
            Host.ShowOverlay(new InfoSheetViewModel(SniTitle, SniText));
            return;
        }
        Host.ShowOverlay(new ImportSheetViewModel(this, CurrentList));
    }

    [RelayCommand]
    private void Presets() => Host.ShowOverlay(new PresetsSheetViewModel(this));

    [RelayCommand]
    private void Reorder()
    {
        IsReordering = !IsReordering;
        Host.ShowSnackbar(IsReordering ? "Use Up and Down to change rule priority." : "Rule priority saved.");
    }

    [RelayCommand]
    private void MoveUp(DomainRule? rule) => Move(rule, -1);

    [RelayCommand]
    private void MoveDown(DomainRule? rule) => Move(rule, 1);

    [RelayCommand]
    private void Guide() => Host.ShowOverlay(new RuleGuideSheetViewModel());

    /// <summary>Adds each rule of a preset to the blocklist, skipping duplicates.</summary>
    public void AddPreset(RulePreset preset)
    {
        var added = 0;
        foreach (var spec in preset.Rules)
        {
            var duplicate = _allRules.Any(r =>
                r.List == preset.List && r.Type == spec.Type &&
                string.Equals(r.Param, spec.Param, StringComparison.OrdinalIgnoreCase));
            if (duplicate) continue;
            _allRules.Add(new DomainRule
            {
                List = preset.List,
                Type = spec.Type,
                Param = spec.Param,
                Policy = spec.Policy,
            });
            added++;
        }
        if (added == 0)
        {
            Host.ShowSnackbar("All rules in this preset already exist.");
            return;
        }
        Persist();
        Host.ShowSnackbar($"Added {added} rule{(added == 1 ? "" : "s")} from {preset.Name}.");
    }

    private void Move(DomainRule? rule, int delta)
    {
        if (rule is null) return;
        var sameList = _allRules.Where(r => r.List == rule.List).ToList();
        var position = sameList.FindIndex(r => r.Id == rule.Id);
        var target = position + delta;
        if (position < 0 || target < 0 || target >= sameList.Count) return;
        var from = _allRules.IndexOf(sameList[position]);
        var to = _allRules.IndexOf(sameList[target]);
        var temp = _allRules[from];
        _allRules[from] = _allRules[to];
        _allRules[to] = temp;
        Persist();
    }

    /// <summary>Saves a new or edited rule. Returns an error message, or null on success.</summary>
    public string? SaveRule(DomainRule rule, bool isNew)
    {
        var duplicate = _allRules.Any(r =>
            r.List == rule.List && r.Type == rule.Type && r.Id != rule.Id &&
            string.Equals(r.Param, rule.Param, StringComparison.OrdinalIgnoreCase));
        if (duplicate) return "This rule already exists.";

        if (isNew)
        {
            _allRules.Add(rule);
        }
        else
        {
            var index = _allRules.FindIndex(r => r.Id == rule.Id);
            if (index >= 0) _allRules[index] = rule;
            else _allRules.Add(rule);
        }
        Persist();
        Host.ShowSnackbar(isNew ? "Rule saved." : "Rule updated.");
        return null;
    }

    /// <summary>Imports rules from text. Returns an error message, or null on success.</summary>
    public string? ImportRules(RuleListKind list, string type, string policy, string text)
    {
        var existingKeys = _allRules.Where(r => r.List == list).Select(RuleImportParser.DuplicateKey);
        var result = RuleImportParser.Parse(text, list, type, policy, existingKeys);

        if (result.Errors.Count > 0)
        {
            var first = result.Errors[0];
            return $"{result.Errors.Count} line(s) are not valid. First error on line {first.LineNumber}: \"{first.Text}\" — {first.Error}";
        }
        if (result.Rules.Count == 0)
            return result.DuplicateCount > 0 ? "All domains are already in this list." : "No domains found.";

        _allRules.AddRange(result.Rules);
        Persist();
        var message = $"Imported {result.Rules.Count} rule{(result.Rules.Count == 1 ? "" : "s")}.";
        if (result.DuplicateCount > 0) message += $" Skipped {result.DuplicateCount} duplicate{(result.DuplicateCount == 1 ? "" : "s")}.";
        Host.ShowSnackbar(message);
        return null;
    }

    private void Persist()
    {
        State.RuleStore.Save(_allRules);
        Refresh();
        _ = RestartEngineAsync();
    }

    private async Task RestartEngineAsync()
    {
        if (State.App.Engine.State != Sift.Core.Engine.EngineState.Running) return;
        try
        {
            var ok = await State.App.RefreshEngineIfRunningAsync();
            if (ok) Host.ShowSnackbar("Local filtering restarted with new rules.");
            else if (State.App.Engine.State == Sift.Core.Engine.EngineState.Faulted)
                Host.ShowSnackbar("Local filtering could not restart: " + (State.App.Engine.LastError ?? "unknown error"));
        }
        catch (Exception ex)
        {
            Host.ShowSnackbar("Local filtering could not restart: " + ex.Message);
        }
    }
}
