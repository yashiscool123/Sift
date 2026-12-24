using System.Collections.ObjectModel;
using System.Windows;
using Sift.Core.Engine;
using Sift.Core.Filters;
using Sift.Desktop.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

public sealed partial class FilterRow : ObservableObject
{
    private readonly Action<FilterRow> _onToggle;
    private bool _enabled;

    public FilterRow(FilterListInfo info, Action<FilterRow> onToggle)
    {
        Info = info;
        _enabled = info.Enabled;
        _onToggle = onToggle;
    }

    public FilterListInfo Info { get; }
    public string Title => Info.Name;
    public string Category => Info.Category;
    public string Url => Info.Url;
    public bool HasError => Info.Error.Length > 0;
    public string Error => Info.Error;
    public string UpdateLabel => Info.LastUpdatedUtc is null ? "Download" : "Update";
    public string StarLabel => Info.Starred ? "Unstar" : "Star";
    public bool CanDelete => !Info.IsBuiltIn;
    public string Detail => Info.LastUpdatedUtc is null
        ? "Not downloaded yet"
        : $"{Info.RuleCount:N0} rules · updated {Info.LastUpdatedUtc.Value.ToLocalTime():yyyy-MM-dd HH:mm}";

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (SetProperty(ref _enabled, value))
            {
                Info.Enabled = value;
                _onToggle(this);
            }
        }
    }
}

/// <summary>Manages real filter list downloads, parallel compilation and engine reload.</summary>
public sealed partial class FilterViewModel : PageViewModel
{
    private readonly FilterListService _filters;
    private readonly SemaphoreSlim _downloadGate = new(4);
    private List<FilterListInfo> _all = [];

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedChip;

    [ObservableProperty]
    private string _newFilterUrl = "";

    [ObservableProperty]
    private string _statusMessage = "Loading saved filter lists…";

    [ObservableProperty]
    private string _autoUpdateNote = "";

    [ObservableProperty]
    private bool _isBusy = true;

    public FilterViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedChip = "All";
        _filters = state.App.Filters;
        WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            state.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
        WeakEventManager<AppState, EventArgs>.AddHandler(
            state.App, nameof(AppState.FilterListsChanged), OnFilterListsChanged);
        BuildChips();
        _ = InitializeAsync();
    }

    public ObservableCollection<FilterRow> Lists { get; } = [];
    public ObservableCollection<string> Chips { get; } = ["All", "Starred", "Enabled"];
    public IReadOnlyList<RecommendedFilter> Recommended => FilterListService.Recommended;
    public bool HasLists => Lists.Count > 0;
    public bool ShowEmpty => Lists.Count == 0;
    public bool IsSearching => SearchText.Trim().Length > 0;
    public bool HasAutoUpdateNote => AutoUpdateNote.Length > 0;
    public string EmptyTitle => IsSearching || SelectedChip != "All" ? "No matches" : "No filter lists yet";
    public string EmptyText => IsSearching || SelectedChip != "All"
        ? "No filter list matches your search or filter."
        : "Add a recommended list or paste a URL below. Sift downloads the list and compiles it with the local Go engine for DNS filtering.";
    public string ServiceNote => State.App.Engine.State switch
    {
        EngineState.Running => $"Engine: local filtering on 127.0.0.1:{State.App.Engine.Port} · {_filters.EnabledArtifacts(_all).Count} compiled list(s) active",
        EngineState.Starting => "Engine: starting local filtering…",
        EngineState.Faulted => "Engine: error",
        _ => $"Engine: not running · {_filters.EnabledArtifacts(_all).Count} compiled list(s) ready",
    };

    partial void OnSearchTextChanged(string value) => Rebuild();

    partial void OnSelectedChipChanged(string value) => Rebuild();

    partial void OnAutoUpdateNoteChanged(string value) => OnPropertyChanged(nameof(HasAutoUpdateNote));

    private async Task InitializeAsync()
    {
        Progress.Start("Loading filter lists", "Reading saved lists from this PC…");
        try
        {
            _all = await Task.Run(() => _filters.Load());
        }
        catch (Exception)
        {
            _all = [];
        }
        RunOnUi(() =>
        {
            IsBusy = false;
            StatusMessage = "";
            Progress.Stop();
            BuildChips();
            ApplyAutoUpdateNote();
            Rebuild();
        });
    }

    private void OnFilterListsChanged(object? sender, EventArgs e)
    {
        _ = ReloadAfterAutoUpdateAsync();
    }

    private async Task ReloadAfterAutoUpdateAsync()
    {
        try
        {
            var latest = await Task.Run(() => _filters.Load());
            RunOnUi(() =>
            {
                _all = latest;
                ApplyAutoUpdateNote();
                Rebuild();
            });
        }
        catch (Exception)
        {
            // The next refresh shows the real error.
        }
    }

    private void ApplyAutoUpdateNote()
    {
        AutoUpdateNote = State.App.LastFilterAutoUpdateError.Length > 0
            ? "Auto-update error: " + State.App.LastFilterAutoUpdateError
            : "";
    }

    private void BuildChips()
    {
        var current = SelectedChip;
        var categories = _all
            .Select(f => f.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase);
        Chips.Clear();
        Chips.Add("All");
        Chips.Add("Starred");
        Chips.Add("Enabled");
        foreach (var category in categories) Chips.Add(category);
        SelectedChip = Chips.Contains(current) ? current : "All";
    }

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) OnPropertyChanged(nameof(ServiceNote));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(ServiceNote)));
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    private void Rebuild()
    {
        var text = SearchText.Trim();
        IEnumerable<FilterListInfo> query = _all;
        if (SelectedChip == "Enabled") query = query.Where(f => f.Enabled);
        else if (SelectedChip != "All") query = query.Where(f => string.Equals(f.Category, SelectedChip, StringComparison.OrdinalIgnoreCase));
        if (text.Length > 0)
        {
            query = query.Where(f =>
                f.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                f.Url.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                f.Category.Contains(text, StringComparison.OrdinalIgnoreCase));
        }
        if (SelectedChip == "Starred") query = query.Where(f => f.Starred);
        Lists.Clear();
        foreach (var info in query
            .OrderByDescending(f => f.Enabled)
            .ThenByDescending(f => f.Starred)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            Lists.Add(new FilterRow(info, OnRowToggled));
        OnPropertyChanged(nameof(HasLists));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ServiceNote));
    }

    private void OnRowToggled(FilterRow row) => _ = ApplyToggleAsync(row);

    private async Task ApplyToggleAsync(FilterRow row)
    {
        if (!row.Enabled)
        {
            _filters.Delete(row.Info.Id);
            row.Info.RuleCount = 0;
            row.Info.LastUpdatedUtc = null;
            row.Info.Error = "";
            _filters.Save(_all);
            Rebuild();
            _ = Task.Run(() => State.App.LearnMlRulesNow());
            State.App.RefreshEngineInBackground();
            StatusMessage = $"{row.Title}: disabled. Downloaded files were deleted.";
            Host.ShowSnackbar(StatusMessage);
            return;
        }
        Progress.Start("Downloading and compiling filter lists", $"Waiting to download {row.Title}…");
        State.App.Activities.Begin("filters-manual", "Filter update", $"Waiting to download {row.Title}…");
        await _downloadGate.WaitAsync();
        try
        {
            StatusMessage = $"Downloading {row.Title}…";
            var filterProgress = new Progress<FilterUpdateProgress>(p => RunOnUi(() =>
            {
                if (p.Percent is { } percent)
                {
                    Progress.Report(percent, p.Detail);
                    State.App.Activities.Report("filters-manual", percent, $"{row.Title}: {p.Detail}");
                }
                else
                {
                    Progress.Update(p.Detail, indeterminate: true);
                    State.App.Activities.ReportIndeterminate("filters-manual", $"{row.Title}: {p.Detail}");
                }
                StatusMessage = $"{row.Title}: {p.Detail}";
            }));
            var updated = await _filters.AddOrUpdateAsync(row.Info, progress: filterProgress);
            if (updated.Error.Length > 0)
            {
                updated.Enabled = false;
                _filters.Delete(updated.Id);
                updated.RuleCount = 0;
                updated.LastUpdatedUtc = null;
                StatusMessage = $"{updated.Name}: {updated.Error}";
                Progress.Fail(StatusMessage, "Filter update failed");
                State.App.Activities.Fail("filters-manual", StatusMessage);
                Host.ShowSnackbar(StatusMessage);
            }
            else
            {
                StatusMessage = $"{updated.Name}: compiled {updated.RuleCount:N0} rules.";
                Progress.Stop();
                State.App.Activities.Complete("filters-manual", StatusMessage);
                Host.ShowSnackbar($"{row.Title}: enabled. {updated.RuleCount:N0} rules are active.");
            }
            _filters.Save(_all);
            Rebuild();
            await Task.Run(() => State.App.LearnMlRulesNow());
            State.App.RefreshEngineInBackground();
        }
        finally
        {
            _downloadGate.Release();
        }
    }

    [RelayCommand]
    private async Task AddRecommendedAsync(RecommendedFilter? recommended)
    {
        if (recommended is null || IsBusy) return;
        var existing = _all.FirstOrDefault(f => string.Equals(f.Url, recommended.Url, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Enabled = true;
            await UpdateInfoAsync(existing, $"Enabling and compiling {existing.Name}…");
            return;
        }
        var info = _filters.CreateRecommended(recommended);
        _all.Add(info);
        await UpdateInfoAsync(info, $"Downloading and compiling {info.Name}…");
    }

    [RelayCommand]
    private async Task AddCustomAsync()
    {
        if (IsBusy) return;
        var url = NewFilterUrl.Trim();
        if (url.Length == 0)
        {
            Host.ShowSnackbar("Enter a filter list URL.");
            return;
        }
        if (_all.Any(f => string.Equals(f.Url, url, StringComparison.OrdinalIgnoreCase)))
        {
            Host.ShowSnackbar("This filter list is already in your list.");
            return;
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            Host.ShowSnackbar("Enter a valid http:// or https:// URL.");
            return;
        }
        var info = _filters.CreateCustom("", url);
        _all.Add(info);
        NewFilterUrl = "";
        await UpdateInfoAsync(info, $"Downloading and compiling {info.Name}…");
    }

    [RelayCommand]
    private Task UpdateFilterAsync(FilterRow? row) => row is null ? Task.CompletedTask : UpdateInfoAsync(row.Info, $"Updating {row.Title}…");

    private async Task UpdateInfoAsync(FilterListInfo info, string progress)
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = progress;
        Progress.Start($"Updating {info.Name}", progress);
        State.App.Activities.Begin("filters-manual", "Filter update", progress);
        try
        {
            _filters.Save(_all);
            var filterProgress = new Progress<FilterUpdateProgress>(p => RunOnUi(() =>
            {
                if (p.Percent is { } percent)
                {
                    Progress.Report(percent, p.Detail);
                    State.App.Activities.Report("filters-manual", percent, $"{info.Name}: {p.Detail}");
                }
                else
                {
                    Progress.Update(p.Detail, indeterminate: true);
                    State.App.Activities.ReportIndeterminate("filters-manual", $"{info.Name}: {p.Detail}");
                }
                StatusMessage = $"{info.Name}: {p.Detail}";
            }));
            var updated = await _filters.AddOrUpdateAsync(info, progress: filterProgress);
            _filters.Save(_all);
            Rebuild();
            if (updated.Error.Length > 0)
            {
                StatusMessage = $"{updated.Name}: {updated.Error}";
                Progress.Fail(StatusMessage, "Filter update failed");
                State.App.Activities.Fail("filters-manual", StatusMessage);
                Host.ShowSnackbar(StatusMessage);
                if (!updated.Enabled)
                {
                    _ = Task.Run(() => State.App.LearnMlRulesNow());
                    State.App.RefreshEngineInBackground();
                }
                return;
            }
            StatusMessage = $"{updated.Name}: compiled {updated.RuleCount:N0} rules.";
            Progress.Stop();
            State.App.Activities.Complete("filters-manual", StatusMessage);
            Host.ShowSnackbar(StatusMessage);
            State.App.RefreshEngineInBackground();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UpdateAllAsync()
    {
        if (IsBusy) return;
        var target = _all.Where(f => f.Enabled).ToList();
        if (target.Count == 0)
        {
            Host.ShowSnackbar("No enabled filter lists to update. Enable a list first.");
            return;
        }
        IsBusy = true;
        var total = target.Count;
        Progress.Start("Updating filter lists", $"Updating {total} enabled list(s) in parallel…");
        State.App.Activities.Begin("filters-manual", "Filter update", $"Updating {total} enabled list(s) in parallel…");
        await State.App.FilterUpdateGate.WaitAsync();
        try
        {
            StatusMessage = $"Updating {total} filter list(s) in parallel…";
            var progress = new Progress<int>(done => RunOnUi(() =>
            {
                StatusMessage = $"Updating {total} filter list(s) in parallel · {done}/{total} done…";
                Progress.Report(total == 0 ? 0 : done * 100.0 / total, $"Updating {done}/{total} list(s) in parallel…");
                State.App.Activities.Report("filters-manual", total == 0 ? 0 : done * 100.0 / total,
                    $"Updating {done}/{total} list(s) in parallel…");
            }));
            var results = await _filters.UpdateManyAsync(target, maxParallel: 4, progress: progress);
            var failed = results.Where(r => r.Error.Length > 0).ToList();
            _filters.Save(_all);
            Rebuild();
            if (results.Any(r => r.Error.Length == 0 || !r.Enabled)) await Task.Run(() => State.App.LearnMlRulesNow());
            var updated = results.Count - failed.Count;
            if (failed.Count == 0)
            {
                StatusMessage = $"Updated {updated} filter list(s) in parallel.";
                AutoUpdateNote = "";
                Progress.Stop();
                State.App.Activities.Complete("filters-manual", StatusMessage);
            }
            else
            {
                var detail = string.Join("; ", failed.Select(f => $"{f.Name}: {f.Error}"));
                StatusMessage = $"Updated {updated} list(s), {failed.Count} failed. {detail}";
                AutoUpdateNote = "Update errors: " + detail;
                Progress.Stop();
                State.App.Activities.Fail("filters-manual", StatusMessage);
                var names = string.Join(", ", failed.Select(f => f.Name).Take(4));
                Host.ShowSnackbar($"Failed to update {failed.Count} filter list(s): {names}. {failed[0].Name}: {failed[0].Error}");
            }
            if (failed.Count == 0) Host.ShowSnackbar(StatusMessage);
            State.App.RefreshEngineInBackground();
        }
        finally
        {
            State.App.FilterUpdateGate.Release();
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ToggleStar(FilterRow? row)
    {
        if (row is null) return;
        row.Info.Starred = !row.Info.Starred;
        _filters.Save(_all);
        Rebuild();
        Host.ShowSnackbar($"{row.Title}: {(row.Info.Starred ? "starred" : "unstarred")}.");
    }

    [RelayCommand]
    private void DeleteFilter(FilterRow? row)
    {
        if (row is null || row.Info.IsBuiltIn) return;
        _filters.Delete(row.Info.Id);
        _all.Remove(row.Info);
        _filters.Save(_all);
        Rebuild();
        State.App.RefreshEngineInBackground();
        Host.ShowSnackbar($"{row.Title} deleted.");
    }

    [RelayCommand]
    private void AddFilter() => StatusMessage = "Use a recommended list or paste a URL below.";
}
