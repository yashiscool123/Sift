using System.Collections.ObjectModel;
using System.Windows.Threading;
using Sift.Core.Ml;
using Sift.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class MlClassifierViewModel : PageViewModel
{
    private readonly DispatcherTimer _timer;

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private string _newException = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExceptionError))]
    private string _exceptionError = "";

    public MlClassifierViewModel(IShell host, ShellState state) : base(host, state)
    {
        _isEnabled = Settings.MlEnabled;
        var learned = MlRuleLearner.Learn(State.App.Filters.EnabledDomains(), Settings);
        if (learned > 0) State.Save();
        foreach (var item in Settings.MlExceptions) Exceptions.Add(item);
        foreach (var rule in Settings.MlDynamicRules) DynamicRules.Add(rule);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _timer.Tick += (_, _) => RaisePauseState();
        _timer.Start();
    }

    public ObservableCollection<string> Exceptions { get; } = [];
    public ObservableCollection<MlDynamicRule> DynamicRules { get; } = [];

    public string EngineNote => "On-device domain classifier · dynamic rules are applied to the local DNS engine";
    public string EvaluatedText => "0";
    public string BlockedText => "0";
    public string LatencyText => "—";
    public string MetricsNote => "Rules learned from enabled filter lists run in the local DNS engine.";
    public bool IsPaused => Settings.MlPausedUntilUtc is { } until && until > DateTimeOffset.UtcNow;
    public bool CanResume => IsPaused;
    public string StatusTitle => !IsEnabled ? "Disabled" : IsPaused ? "Paused" : "Enabled";
    public string StatusDescription => IsPaused
        ? $"Paused until {Settings.MlPausedUntilUtc!.Value.ToLocalTime():g}. Custom rules still apply."
        : IsEnabled
            ? "Enabled. Rules learned from enabled filter lists are applied by the local DNS engine."
            : "Turn on to learn and apply ML blocking rules.";
    public string PauseHint => "Pause options";
    public bool NoExceptions => Exceptions.Count == 0;
    public bool HasExceptions => Exceptions.Count > 0;
    public bool HasDynamicRules => DynamicRules.Count > 0;
    public bool NoDynamicRules => DynamicRules.Count == 0;
    public bool HasExceptionError => ExceptionError.Length > 0;

    partial void OnIsEnabledChanged(bool value)
    {
        Settings.MlEnabled = value;
        if (value && IsPaused) Settings.MlPausedUntilUtc = null;
        State.Save();
        RaisePauseState();
    }

    partial void OnNewExceptionChanged(string value)
    {
        if (ExceptionError.Length > 0) ExceptionError = "";
    }

    private void RaisePauseState()
    {
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(CanResume));
        OnPropertyChanged(nameof(StatusTitle));
        OnPropertyChanged(nameof(StatusDescription));
    }

    private void RaiseListState()
    {
        OnPropertyChanged(nameof(NoExceptions));
        OnPropertyChanged(nameof(HasExceptions));
        OnPropertyChanged(nameof(HasDynamicRules));
        OnPropertyChanged(nameof(NoDynamicRules));
    }

    [RelayCommand]
    private void Pause15() => PauseFor(15);

    [RelayCommand]
    private void Pause60() => PauseFor(60);

    [RelayCommand]
    private void Pause1440() => PauseFor(24 * 60);

    private void PauseFor(int minutes)
    {
        Settings.MlPausedUntilUtc = DateTimeOffset.UtcNow.AddMinutes(minutes);
        State.Save();
        RaisePauseState();
        Host.ShowSnackbar($"Classifier paused for {minutes} minutes.");
    }

    [RelayCommand]
    private void Resume()
    {
        Settings.MlPausedUntilUtc = null;
        State.Save();
        RaisePauseState();
        Host.ShowSnackbar("Classifier resumed.");
    }

    [RelayCommand]
    private void AddException()
    {
        var result = MlExceptionValidator.Validate(NewException, Settings.MlExceptions);
        if (!result.Ok)
        {
            ExceptionError = result.Error ?? "Enter a valid domain.";
            return;
        }

        Settings.MlExceptions.Add(result.Domain);
        Exceptions.Add(result.Domain);

        // An exception also removes matching dynamic rules, as in the Android source.
        var removed = Settings.MlDynamicRules.RemoveAll(r =>
            string.Equals(r.Domain, result.Domain, StringComparison.OrdinalIgnoreCase) ||
            r.Domain.EndsWith("." + result.Domain, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
        {
            foreach (var rule in DynamicRules.Where(r =>
                         string.Equals(r.Domain, result.Domain, StringComparison.OrdinalIgnoreCase) ||
                         r.Domain.EndsWith("." + result.Domain, StringComparison.OrdinalIgnoreCase)).ToList())
                DynamicRules.Remove(rule);
        }

        State.Save();
        NewException = "";
        ExceptionError = "";
        RaiseListState();
        Host.ShowSnackbar($"Exception added: {result.Domain}");
    }

    [RelayCommand]
    private void RemoveException(string? domain)
    {
        if (domain is null) return;
        if (Settings.MlExceptions.Remove(domain))
        {
            Exceptions.Remove(domain);
            State.Save();
            RaiseListState();
            Host.ShowSnackbar("Exception removed.");
        }
    }

    [RelayCommand]
    private void AllowRule(MlDynamicRule? rule)
    {
        if (rule is null) return;
        if (!Settings.MlExceptions.Contains(rule.Domain, StringComparer.OrdinalIgnoreCase))
        {
            Settings.MlExceptions.Add(rule.Domain);
            Exceptions.Add(rule.Domain);
        }
        Settings.MlDynamicRules.Remove(rule);
        DynamicRules.Remove(rule);
        State.Save();
        RaiseListState();
        Host.ShowSnackbar("Domain added to exceptions.");
    }

    [RelayCommand]
    private void RemoveRule(MlDynamicRule? rule)
    {
        if (rule is null) return;
        if (Settings.MlDynamicRules.Remove(rule))
        {
            DynamicRules.Remove(rule);
            State.Save();
            RaiseListState();
            Host.ShowSnackbar("Dynamic rule removed.");
        }
    }

    [RelayCommand]
    private void ClearRules()
    {
        if (DynamicRules.Count == 0) return;
        Settings.MlDynamicRules.Clear();
        DynamicRules.Clear();
        State.Save();
        RaiseListState();
        Host.ShowSnackbar("Dynamic rules cleared.");
    }
}
