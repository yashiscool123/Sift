using Sift.Core.Dns;
using Sift.Core.Models;
using Sift.Core.SystemIntegration;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels;

public sealed partial class OnboardingViewModel : ObservableObject
{
    public const int TotalSteps = 7;
    private readonly IShell _host;

    [ObservableProperty]
    private int _currentStep;

    [ObservableProperty]
    private DnsProvider _selectedProvider;

    [ObservableProperty]
    private bool _crashYes;

    [ObservableProperty]
    private bool _crashNo;

    public OnboardingViewModel(IShell host, ShellState state)
    {
        _host = host;
        var settings = state.Settings;
        var systemPrimary = SystemDnsResolver.Resolve().Primary;
        Providers = DnsProviderCatalog.All
            .Select(p => p.Id == "system" ? p with { Address = systemPrimary } : p)
            .ToList();
        _selectedProvider = Providers.FirstOrDefault(p => string.Equals(p.Id, settings.DnsProviderId, StringComparison.OrdinalIgnoreCase))
            ?? Providers[0];
        _crashYes = settings.OnboardingCrashReportsChoice == 1;
        _crashNo = settings.OnboardingCrashReportsChoice == 0;
    }

    public IReadOnlyList<DnsProvider> Providers { get; }
    public int DisplayStep => CurrentStep + 1;
    public bool IsFirst => CurrentStep == 0;
    public bool IsLast => CurrentStep == TotalSteps - 1;
    public bool CanSkip => CurrentStep < 5;
    public string NextLabel => IsLast ? "Get Started" : "Next";
    public bool HasCrashChoice => CrashYes || CrashNo;
    public string CrashChoiceText => CrashYes ? "Selected: Yes, help improve Sift"
        : CrashNo ? "Selected: No, thanks"
        : "No choice yet";

    partial void OnCurrentStepChanged(int value)
    {
        OnPropertyChanged(nameof(DisplayStep));
        OnPropertyChanged(nameof(IsFirst));
        OnPropertyChanged(nameof(IsLast));
        OnPropertyChanged(nameof(CanSkip));
        OnPropertyChanged(nameof(NextLabel));
    }

    partial void OnCrashYesChanged(bool value)
    {
        if (value) CrashNo = false;
        OnPropertyChanged(nameof(HasCrashChoice));
        OnPropertyChanged(nameof(CrashChoiceText));
    }

    partial void OnCrashNoChanged(bool value)
    {
        if (value) CrashYes = false;
        OnPropertyChanged(nameof(HasCrashChoice));
        OnPropertyChanged(nameof(CrashChoiceText));
    }

    [RelayCommand]
    private void Next()
    {
        if (IsLast) Finish();
        else CurrentStep++;
    }

    [RelayCommand]
    private void Back()
    {
        if (CurrentStep > 0) CurrentStep--;
    }

    [RelayCommand]
    private void Skip() => Finish();

    private void Finish()
    {
        var settings = _host.State.Settings;
        settings.DnsProviderId = SelectedProvider.Id;
        settings.AnonymousCrashReporting = CrashYes;
        settings.OnboardingCrashReportsChoice = CrashYes ? 1 : CrashNo ? 0 : -1;
        _host.FinishOnboarding();
    }
}
