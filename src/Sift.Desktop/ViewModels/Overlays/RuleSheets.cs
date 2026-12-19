using Sift.Core;
using Sift.Core.Models;
using Sift.Desktop.ViewModels;
using Sift.Desktop.ViewModels.Pages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Overlays;

public sealed partial class AddRuleSheetViewModel : OverlayViewModel
{
    private readonly DomainRulesViewModel _owner;
    private readonly DomainRule? _existing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    [NotifyPropertyChangedFor(nameof(CanEditParam))]
    private RuleTypeInfo _selectedType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private string _selectedPolicy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private string _param = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = "";

    public AddRuleSheetViewModel(DomainRulesViewModel owner, RuleListKind list, DomainRule? existing)
    {
        _owner = owner;
        _existing = existing;
        List = existing?.List ?? list;
        _selectedType = Sift.Core.Models.RuleTypes.All.FirstOrDefault(t => t.Type == (existing?.Type ?? "HOST-SUFFIX")) ?? Sift.Core.Models.RuleTypes.All[0];
        _selectedPolicy = existing?.Policy ?? (List == RuleListKind.Whitelist ? "DIRECT" : "REJECT");
        _param = existing?.Param ?? "";
    }

    public RuleListKind List { get; }
    public IReadOnlyList<RuleTypeInfo> RuleTypes => Core.Models.RuleTypes.All;
    public IReadOnlyList<string> Policies => Core.Models.RuleTypes.Policies;
    public override string Title => _existing is null ? $"Add {List} Rule" : "Edit Rule";
    public bool HasError => ErrorText.Length > 0;
    public bool CanEditParam => SelectedType.Type != "FINAL";
    public string TargetAppText => "All apps (Global)";
    public string Preview => DomainRuleValidator.BuildPreview(SelectedType.Type, Param, SelectedPolicy);

    partial void OnSelectedTypeChanged(RuleTypeInfo value) => ErrorText = "";
    partial void OnSelectedPolicyChanged(string value) => ErrorText = "";
    partial void OnParamChanged(string value) => ErrorText = "";

    [RelayCommand]
    private void Save()
    {
        var result = DomainRuleValidator.Validate(SelectedType.Type, Param, SelectedPolicy);
        if (!result.IsValid)
        {
            ErrorText = result.Error ?? "Invalid rule.";
            return;
        }

        var rule = _existing ?? new DomainRule { List = List };
        rule.Type = SelectedType.Type;
        rule.Param = result.Normalized;
        rule.Policy = SelectedPolicy;

        var error = _owner.SaveRule(rule, isNew: _existing is null);
        if (error is not null)
        {
            ErrorText = error;
            return;
        }
        RequestClose();
    }
}

public sealed partial class ImportSheetViewModel : OverlayViewModel
{
    private readonly DomainRulesViewModel _owner;

    [ObservableProperty]
    private RuleListKind _importList;

    [ObservableProperty]
    private RuleTypeInfo _selectedType;

    [ObservableProperty]
    private string _selectedPolicy;

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = "";

    public ImportSheetViewModel(DomainRulesViewModel owner, RuleListKind initialList)
    {
        _owner = owner;
        _importList = initialList;
        _selectedType = Sift.Core.Models.RuleTypes.All[0];
        _selectedPolicy = initialList == RuleListKind.Whitelist ? "DIRECT" : "REJECT";
    }

    public IReadOnlyList<RuleListKind> Lists { get; } = [RuleListKind.Whitelist, RuleListKind.Blocklist];
    public IReadOnlyList<RuleTypeInfo> RuleTypes => Core.Models.RuleTypes.All;
    public IReadOnlyList<string> Policies => Core.Models.RuleTypes.Policies;
    public override string Title => "Import domains";
    public bool HasError => ErrorText.Length > 0;
    public string Hint => "Paste one domain per line. Lines that start with # or ! are comments.";

    partial void OnImportListChanged(RuleListKind value)
    {
        SelectedPolicy = value == RuleListKind.Whitelist ? "DIRECT" : "REJECT";
        ErrorText = "";
    }

    partial void OnTextChanged(string value) => ErrorText = "";
    partial void OnSelectedPolicyChanged(string value) => ErrorText = "";

    [RelayCommand]
    private void Import()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            ErrorText = "Paste at least one domain.";
            return;
        }
        var error = _owner.ImportRules(ImportList, SelectedType.Type, SelectedPolicy, Text);
        if (error is not null)
        {
            ErrorText = error;
            return;
        }
        RequestClose();
    }
}
