using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sift.Desktop.Infrastructure;

/// <summary>One visible background or foreground task with real progress state.</summary>
public sealed partial class AppActivity : ObservableObject
{
    public AppActivity(string id, string title, string detail, bool indeterminate, bool isBackground)
    {
        Id = id;
        _title = title;
        _detail = detail;
        _isIndeterminate = indeterminate;
        _isBackground = isBackground;
    }

    public string Id { get; }

    [ObservableProperty]
    private string _title;

    [ObservableProperty]
    private string _detail;

    [ObservableProperty]
    private double _percent;

    [ObservableProperty]
    private bool _isIndeterminate;

    [ObservableProperty]
    private bool _isRunning = true;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private bool _isBackground;

    public int CompletionVersion { get; set; }
    public bool IsVisible => IsRunning || IsCompleted;
    public string PercentText => IsVisible && !IsIndeterminate && !IsError ? $"{Percent:0}%" : "";

    partial void OnIsRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(PercentText));
    }

    partial void OnIsCompletedChanged(bool value) => OnPropertyChanged(nameof(IsVisible));

    partial void OnIsIndeterminateChanged(bool value) => OnPropertyChanged(nameof(PercentText));

    partial void OnIsErrorChanged(bool value) => OnPropertyChanged(nameof(PercentText));

    partial void OnPercentChanged(double value) => OnPropertyChanged(nameof(PercentText));
}

/// <summary>Thread-safe, UI-dispatched list of running tasks. Keeps finished tasks visible briefly.</summary>
public sealed class ActivityCenter : ObservableObject
{
    private readonly System.Windows.Threading.Dispatcher? _dispatcher = Application.Current?.Dispatcher;

    public ObservableCollection<AppActivity> Activities { get; } = [];
    public bool HasActivities => Activities.Count > 0;

    public void Begin(string id, string title, string detail = "", bool indeterminate = true, bool isBackground = false)
    {
        Post(() =>
        {
            var existing = Activities.FirstOrDefault(a => a.Id == id);
            if (existing is null)
            {
                Activities.Insert(0, new AppActivity(id, title, detail, indeterminate, isBackground));
                OnPropertyChanged(nameof(HasActivities));
                return;
            }
            existing.Title = title;
            existing.Detail = detail;
            existing.IsIndeterminate = indeterminate;
            existing.IsBackground = isBackground;
            existing.IsError = false;
            existing.IsCompleted = false;
            existing.IsRunning = true;
            if (indeterminate) existing.Percent = 0;
        });
    }

    public void Report(string id, double percent, string? detail = null)
    {
        Post(() =>
        {
            var item = Find(id);
            if (item is null) return;
            item.IsIndeterminate = false;
            item.Percent = Math.Clamp(percent, 0, 100);
            item.IsRunning = true;
            item.IsCompleted = false;
            item.IsError = false;
            if (detail is not null) item.Detail = detail;
        });
    }

    public void ReportIndeterminate(string id, string? detail = null)
    {
        Post(() =>
        {
            var item = Find(id);
            if (item is null) return;
            item.IsIndeterminate = true;
            item.IsRunning = true;
            item.IsCompleted = false;
            item.IsError = false;
            if (detail is not null) item.Detail = detail;
        });
    }

    public void Complete(string id, string? detail = null) => Finish(id, detail, failed: false);

    public void Fail(string id, string detail) => Finish(id, detail, failed: true);

    public void Remove(string id) => Post(() =>
    {
        var item = Find(id);
        if (item is null) return;
        Activities.Remove(item);
        OnPropertyChanged(nameof(HasActivities));
    });

    private void Finish(string id, string? detail, bool failed)
    {
        var stayMs = failed ? 8000 : 4500;
        Post(() =>
        {
            var item = Find(id);
            if (item is null) return;
            item.IsRunning = false;
            item.IsCompleted = true;
            item.IsError = failed;
            item.IsIndeterminate = false;
            if (detail is not null) item.Detail = detail;
            item.Percent = failed ? 0 : 100;
            item.CompletionVersion++;
            var version = item.CompletionVersion;
            _ = Task.Delay(stayMs).ContinueWith(_ => Post(() =>
            {
                if (item.CompletionVersion != version || item.IsRunning) return;
                if (Activities.Remove(item)) OnPropertyChanged(nameof(HasActivities));
            }), TaskScheduler.Default);
        });
    }

    private AppActivity? Find(string id) => Activities.FirstOrDefault(a => a.Id == id);

    private void Post(Action action)
    {
        var dispatcher = _dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess())
        {
            action();
            return;
        }
        try
        {
            dispatcher.BeginInvoke(action);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TaskCanceledException)
        {
            // The window is closing; late progress updates are not needed.
        }
    }
}

/// <summary>Page-local progress strip. Runs beside the shared activity strip for manual tasks.</summary>
public sealed partial class PageProgress : ObservableObject
{
    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _detail = "";

    [ObservableProperty]
    private double _percent;

    [ObservableProperty]
    private bool _isIndeterminate = true;

    [ObservableProperty]
    private bool _isError;

    public string PercentText => IsVisible && !IsIndeterminate && !IsError ? $"{Percent:0}%" : "";

    partial void OnIsVisibleChanged(bool value) => OnPropertyChanged(nameof(PercentText));
    partial void OnIsIndeterminateChanged(bool value) => OnPropertyChanged(nameof(PercentText));
    partial void OnIsErrorChanged(bool value) => OnPropertyChanged(nameof(PercentText));
    partial void OnPercentChanged(double value) => OnPropertyChanged(nameof(PercentText));

    public void Start(string title, string detail = "", bool indeterminate = true)
    {
        Title = title;
        Detail = detail;
        Percent = 0;
        IsIndeterminate = indeterminate;
        IsError = false;
        IsVisible = true;
    }

    public void Report(double percent, string? detail = null)
    {
        IsIndeterminate = false;
        IsError = false;
        Percent = Math.Clamp(percent, 0, 100);
        if (detail is not null) Detail = detail;
    }

    public void Update(string detail, bool indeterminate = false)
    {
        Detail = detail;
        IsIndeterminate = indeterminate;
        IsError = false;
    }

    public void Fail(string detail, string title = "Failed")
    {
        Title = title;
        Detail = detail;
        Percent = 0;
        IsIndeterminate = false;
        IsError = true;
        IsVisible = true;
    }

    public void Stop()
    {
        IsVisible = false;
        IsIndeterminate = false;
        IsError = false;
        Detail = "";
        Percent = 0;
    }
}
