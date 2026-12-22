using System.Collections.ObjectModel;
using System.Windows.Threading;
using Sift.Core.Engine;
using Sift.Core.Ml;
using Sift.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class MlClassifierViewModel : PageViewModel
{
    private readonly DispatcherTimer _timer;
    private int _lastRuleSignature;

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
        State.App.LearnMlRulesNow();
        foreach (var item in Settings.MlExceptions) Exceptions.Add(item);
        SyncDynamicRules();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) =>
        {
            RaiseMetrics();
            RaisePauseState();
            SyncDynamicRules();
        };
        _timer.Start();
    }

    public ObservableCollection<string> Exceptions { get; } = [];
    public ObservableCollection<MlDynamicRule> DynamicRules { get; } = [];

    public string EngineNote => "On-device ML domain classifier runs inside the local DNS engine";
    public string EvaluatedText => State.App.MlEvaluated.ToString("N0");
    public string BlockedText => State.App.MlBlocked.ToString("N0");
    public string LatencyText => State.App.MlEvaluated == 0 ? "—" : $"{State.App.MlAverageMicros:0.#} µs";
    public string MetricsNote => "Live counters from the local DNS engine. Rules learned from filter lists also apply.";
    public bool IsPaused => Settings.MlPausedUntilUtc is { } until && until > DateTimeOffset.UtcNow;
    public bool CanResume => IsPaused;
    public string StatusTitle => !IsEnabled ? "Disabled" : IsPaused ? "Paused" : "Enabled";
    public string StatusDescription => IsPaused
        ? $"Paused until {Settings.MlPausedUntilUtc!.Value.ToLocalTime():g}. Custom rules still apply."
        : IsEnabled
            ? "Enabled. The DNS engine classifies domains live and blocks matching requests."
            : "Turn on to run the ML classifier and blocking rules in the DNS engine.";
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
        if (value)
        {
            State.App.LearnMlRulesNow();
            SyncDynamicRules(force: true);
        }
        State.Save();
        RefreshEngine();
        RaisePauseState();
    }

    partial void OnNewExceptionChanged(string value)
    {
        if (ExceptionError.Length > 0) ExceptionError = "";
    }

    private void RefreshEngine()
    {
        if (State.App.Engine.State == EngineState.Running) State.App.RefreshEngineInBackground();
    }

    private void RaiseMetrics()
    {
        OnPropertyChanged(nameof(EvaluatedText));
        OnPropertyChanged(nameof(BlockedText));
        OnPropertyChanged(nameof(LatencyText));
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

    private void SyncDynamicRules(bool force = false)
    {
        var signature = Settings.MlDynamicRules.Count == 0 ? 0 :
            HashCode.Combine(Settings.MlDynamicRules.Count, Settings.MlDynamicRules[^1].Domain, Settings.MlDynamicRules[^1].CreatedUtc);
        if (!force && signature == _lastRuleSignature) return;
        _lastRuleSignature = signature;
        DynamicRules.Clear();
        foreach (var rule in Settings.MlDynamicRules.OrderByDescending(r => r.CreatedUtc)) DynamicRules.Add(rule);
        RaiseListState();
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
        RefreshEngine();
        RaisePauseState();
        Host.ShowSnackbar($"Classifier paused for {minutes} minutes.");
    }

    [RelayCommand]
    private void Resume()
    {
        Settings.MlPausedUntilUtc = null;
        State.Save();
        RefreshEngine();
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
        if (!Settings.MlDismissedDomains.Contains(result.Domain, StringComparer.OrdinalIgnoreCase))
            Settings.MlDismissedDomains.Add(result.Domain);

        // An exception also removes matching dynamic rules, as in the Android source.
        var matches = Settings.MlDynamicRules.Where(r => MatchesDomainOrSubdomain(r.Domain, result.Domain)).ToList();
        foreach (var rule in matches)
        {
            Settings.MlDynamicRules.Remove(rule);
            DynamicRules.Remove(rule);
        }

        State.Save();
        RefreshEngine();
        NewException = "";
        ExceptionError = "";
        RaiseListState();
        Host.ShowSnackbar($"Exception added: {result.Domain}");
    }

    private static bool MatchesDomainOrSubdomain(string domain, string exception) =>
        string.Equals(domain, exception, StringComparison.OrdinalIgnoreCase) ||
        domain.EndsWith("." + exception, StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void RemoveException(string? domain)
    {
        if (domain is null) return;
        if (Settings.MlExceptions.Remove(domain))
        {
            Exceptions.Remove(domain);
            State.Save();
            RefreshEngine();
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
        if (!Settings.MlDismissedDomains.Contains(rule.Domain, StringComparer.OrdinalIgnoreCase))
            Settings.MlDismissedDomains.Add(rule.Domain);
        Settings.MlDynamicRules.Remove(rule);
        DynamicRules.Remove(rule);
        State.Save();
        RefreshEngine();
        RaiseListState();
        Host.ShowSnackbar("Domain added to exceptions.");
    }

    [RelayCommand]
    private void RemoveRule(MlDynamicRule? rule)
    {
        if (rule is null) return;
        if (Settings.MlDynamicRules.Remove(rule))
        {
            if (!Settings.MlDismissedDomains.Contains(rule.Domain, StringComparer.OrdinalIgnoreCase))
                Settings.MlDismissedDomains.Add(rule.Domain);
            DynamicRules.Remove(rule);
            State.Save();
            RefreshEngine();
            RaiseListState();
            Host.ShowSnackbar("Dynamic rule removed.");
        }
    }

    [RelayCommand]
    private void ClearRules()
    {
        if (DynamicRules.Count == 0) return;
        foreach (var rule in Settings.MlDynamicRules)
            if (!Settings.MlDismissedDomains.Contains(rule.Domain, StringComparer.OrdinalIgnoreCase))
                Settings.MlDismissedDomains.Add(rule.Domain);
        Settings.MlDynamicRules.Clear();
        DynamicRules.Clear();
        State.Save();
        RefreshEngine();
        RaiseListState();
        Host.ShowSnackbar("Dynamic rules cleared.");
    }
}
