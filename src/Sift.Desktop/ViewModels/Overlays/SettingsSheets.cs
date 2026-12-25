using System.Collections.ObjectModel;
using Sift.Core;
using Sift.Core.Engine;
using Sift.Core.Models;
using Sift.Core.Rules;
using Sift.Desktop.ViewModels;
using Sift.Desktop.ViewModels.Pages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Overlays;

public sealed record ChoiceOption(string Title, string Subtitle, bool IsSelected)
{
    public override string ToString() => Title;
}

/// <summary>Single-select option sheet used by settings choices.</summary>
public sealed partial class ChoiceSheetViewModel : OverlayViewModel
{
    private readonly Action<string> _onChoose;

    public ChoiceSheetViewModel(string title, string message, IEnumerable<ChoiceOption> options, Action<string> onChoose)
    {
        Title = title;
        Message = message;
        _onChoose = onChoose;
        foreach (var option in options) Options.Add(option);
    }

    public override string Title { get; }
    public string Message { get; }
    public ObservableCollection<ChoiceOption> Options { get; } = [];

    [RelayCommand]
    private void Choose(ChoiceOption? option)
    {
        if (option is null) return;
        _onChoose(option.Title);
        RequestClose();
    }
}

/// <summary>Passphrase prompt for encrypted backup export and import.</summary>
public sealed partial class PassphraseSheetViewModel : OverlayViewModel
{
    private readonly Action<string> _onConfirm;
    private readonly bool _allowEmpty;

    [ObservableProperty]
    private string _passphrase = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = "";

    public PassphraseSheetViewModel(string title, string message, string confirmLabel, bool allowEmpty, Action<string> onConfirm)
    {
        Title = title;
        Message = message;
        ConfirmLabel = confirmLabel;
        _allowEmpty = allowEmpty;
        _onConfirm = onConfirm;
    }

    public override string Title { get; }
    public string Message { get; }
    public string ConfirmLabel { get; }
    public string PassphraseLabel => _allowEmpty ? "PASSPHRASE (OPTIONAL)" : "PASSPHRASE";
    public bool HasError => ErrorText.Length > 0;

    partial void OnPassphraseChanged(string value) => ErrorText = "";

    [RelayCommand]
    private void Confirm()
    {
        if (!_allowEmpty && string.IsNullOrWhiteSpace(Passphrase))
        {
            ErrorText = "Enter a passphrase, or choose Cancel and export without encryption.";
            return;
        }
        _onConfirm(Passphrase);
        RequestClose();
    }
}

/// <summary>One-line text prompt used for small settings values.</summary>
public sealed partial class TextPromptSheetViewModel : OverlayViewModel
{
    private readonly Action<string> _onConfirm;

    [ObservableProperty]
    private string _value;

    public TextPromptSheetViewModel(string title, string message, string initial, Action<string> onConfirm)
    {
        Title = title;
        Message = message;
        _value = initial;
        _onConfirm = onConfirm;
    }

    public override string Title { get; }
    public string Message { get; }

    [RelayCommand]
    private void Confirm()
    {
        _onConfirm((Value ?? "").Trim());
        RequestClose();
    }
}

public sealed record PresetRow(RulePreset Preset, string Title, string Description, string RuleCount);

/// <summary>Quick rule preset list. Presets add real blocklist rules to Domain Rules.</summary>
public sealed partial class PresetsSheetViewModel : OverlayViewModel
{
    private readonly DomainRulesViewModel _owner;

    public PresetsSheetViewModel(DomainRulesViewModel owner)
    {
        _owner = owner;
        foreach (var preset in RulePresets.All)
            Items.Add(new PresetRow(preset, preset.Name, preset.Description, $"{preset.Rules.Count} rules"));
    }

    public override string Title => "Quick Rule Presets";
    public ObservableCollection<PresetRow> Items { get; } = [];
    public string Note => RulePresets.UnsupportedNote;

    [RelayCommand]
    private void Add(PresetRow? row)
    {
        if (row is null) return;
        _owner.AddPreset(row.Preset);
    }
}

/// <summary>Searchable rule guide.</summary>
public sealed partial class RuleGuideSheetViewModel : OverlayViewModel
{
    [ObservableProperty]
    private string _searchText = "";

    public RuleGuideSheetViewModel() => Refresh();

    public override string Title => "Rule Guide";
    public ObservableCollection<string> Entries { get; } = [];
    public bool HasEntries => Entries.Count > 0;
    public string Note => RuleGuideDocs.EnforcementNote;
    public string EmptyText => "No guide entry matches your search.";

    partial void OnSearchTextChanged(string value) => Refresh();

    private void Refresh()
    {
        var text = SearchText.Trim();
        Entries.Clear();
        foreach (var doc in RuleGuideDocs.All)
        {
            if (text.Length > 0 &&
                !doc.Name.Contains(text, StringComparison.OrdinalIgnoreCase) &&
                !doc.Category.Contains(text, StringComparison.OrdinalIgnoreCase) &&
                !doc.Description.Contains(text, StringComparison.OrdinalIgnoreCase))
                continue;
            var heading = doc.Name.EndsWith($" ({doc.Category})", StringComparison.OrdinalIgnoreCase)
                ? doc.Name
                : $"{doc.Name} ({doc.Category})";
            Entries.Add($"{heading}\n{doc.Description}\nSyntax: {doc.Syntax}\nMatches: {doc.Matches}\nUse: {doc.Usage}");
        }
        OnPropertyChanged(nameof(HasEntries));
    }
}

/// <summary>Log entry details with actions to block or whitelist the domain.</summary>
public sealed partial class LogDetailSheetViewModel : OverlayViewModel
{
    private readonly IShell _host;
    private readonly ShellState _state;
    private readonly string _domain;

    public LogDetailSheetViewModel(IShell host, ShellState state, QueryRecord record)
    {
        _host = host;
        _state = state;
        _domain = record.Domain;
        Lines.Add($"Status: {(record.Blocked ? "Blocked" : "Allowed")}");
        Lines.Add($"Time: {record.Time.LocalDateTime:yyyy-MM-dd HH:mm:ss}");
        Lines.Add($"Query type: {Sift.Core.Logs.LogExportService.QueryTypeName(record.QType)}");
        Lines.Add($"Response time: {record.Ms} ms");
        Lines.Add($"App: System (Windows DNS test client)");
        Lines.Add($"Resolved IP: {(record.Ip.Length > 0 ? record.Ip : "-")}");
        Lines.Add(record.Blocked
            ? $"Blocked by: {QuerySession.BlockReasonLabel(record.BlockedBy)}"
            : "Blocked by: -");
    }

    public override string Title => _domain;
    public ObservableCollection<string> Lines { get; } = [];
    public bool CanBlock => _domain.Trim().Length > 0;

    [RelayCommand]
    private void BlockDomain() => AddRule(RuleListKind.Blocklist, "REJECT", "Domain added to the blocklist.");

    [RelayCommand]
    private void WhitelistDomain() => AddRule(RuleListKind.Whitelist, "DIRECT", "Domain added to the whitelist.");

    private void AddRule(RuleListKind list, string policy, string success)
    {
        var domain = DomainRuleValidator.SanitizeDomain(_domain);
        if (!DomainRuleValidator.IsValidDomain(domain))
        {
            _host.ShowSnackbar("This entry is not a domain name. No rule was added.");
            return;
        }
        var rules = _state.RuleStore.Load();
        if (rules.Any(r => r.List == list && r.Type == "HOST-SUFFIX" &&
                           string.Equals(r.Param, domain, StringComparison.OrdinalIgnoreCase)))
        {
            _host.ShowSnackbar("This domain is already in that list.");
            return;
        }
        rules.Add(new DomainRule { List = list, Type = "HOST-SUFFIX", Param = domain, Policy = policy });
        _state.RuleStore.Save(rules);
        _state.App.RefreshEngineInBackground();
        _host.ShowSnackbar(success);
        RequestClose();
    }
}
