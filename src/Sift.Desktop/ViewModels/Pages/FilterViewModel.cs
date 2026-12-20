using System.Collections.ObjectModel;
using System.Windows;
using Sift.Core.Engine;
using Sift.Core.Filters;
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

/// <summary>Manages real filter list downloads, compilation and engine reload.</summary>
public sealed partial class FilterViewModel : PageViewModel
{
    private readonly FilterListService _filters;
    private List<FilterListInfo> _all;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedChip;

    [ObservableProperty]
    private string _newFilterUrl = "";

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isBusy;

    public FilterViewModel(IShell host, ShellState state) : base(host, state)
    {
        _selectedChip = "All";
        _filters = state.App.Filters;
        _all = _filters.Load();
        WeakEventManager<EngineProcessHost, EventArgs>.AddHandler(
            state.App.Engine, nameof(EngineProcessHost.StateChanged), OnEngineChanged);
        foreach (var category in _all
                     .Select(f => f.Category)
                     .Where(c => !string.IsNullOrWhiteSpace(c))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
            Chips.Add(category);
        Rebuild();
    }

    public ObservableCollection<FilterRow> Lists { get; } = [];
    public ObservableCollection<string> Chips { get; } = ["All", "Starred", "Enabled"];
    public IReadOnlyList<RecommendedFilter> Recommended => FilterListService.Recommended;
    public bool HasLists => Lists.Count > 0;
    public bool ShowEmpty => Lists.Count == 0;
    public bool IsSearching => SearchText.Trim().Length > 0;
    public string EmptyTitle => IsSearching || SelectedChip != "All" ? "No matches" : "No filter lists yet";
    public string EmptyText => IsSearching || SelectedChip != "All"
        ? "No filter list matches your search or filter."
        : "Add a recommended list or paste a URL below. Sift downloads the list and compiles it with the local Go engine for DNS filtering.";
    public string ServiceNote => State.App.Engine.State switch
    {
        EngineState.Running => $"Engine: local test mode on 127.0.0.1:{State.App.Engine.Port} · {_filters.EnabledArtifacts(_all).Count} compiled list(s) active",
        EngineState.Starting => "Engine: starting local test mode…",
        EngineState.Faulted => "Engine: error",
        _ => $"Engine: not running · {_filters.EnabledArtifacts(_all).Count} compiled list(s) ready",
    };

    partial void OnSearchTextChanged(string value) => Rebuild();

    partial void OnSelectedChipChanged(string value) => Rebuild();

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) OnPropertyChanged(nameof(ServiceNote));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(ServiceNote)));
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
        foreach (var info in query.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            Lists.Add(new FilterRow(info, OnRowToggled));
        OnPropertyChanged(nameof(HasLists));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ServiceNote));
    }

    private void OnRowToggled(FilterRow row)
    {
        _filters.Save(_all);
        Rebuild();
        State.App.RefreshEngineInBackground();
        Host.ShowSnackbar($"{row.Title}: {(row.Enabled ? "enabled" : "disabled")}.");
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
        try
        {
            _filters.Save(_all);
            var updated = await _filters.AddOrUpdateAsync(info);
            _filters.Save(_all);
            Rebuild();
            if (updated.Error.Length > 0)
            {
                StatusMessage = updated.Error;
                Host.ShowSnackbar(updated.Error);
                return;
            }
            StatusMessage = $"{updated.Name}: compiled {updated.RuleCount:N0} rules.";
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
        if (_all.Count == 0)
        {
            Host.ShowSnackbar("No filter lists to update. Add one first.");
            return;
        }
        IsBusy = true;
        try
        {
            var failures = 0;
            for (var i = 0; i < _all.Count; i++)
            {
                StatusMessage = $"Updating {i + 1}/{_all.Count}: {_all[i].Name}…";
                var updated = await _filters.AddOrUpdateAsync(_all[i]);
                if (updated.Error.Length > 0) failures++;
            }
            _filters.Save(_all);
            Rebuild();
            StatusMessage = failures == 0 ? $"Updated {_all.Count} filter list(s)." : $"Updated {_all.Count - failures} list(s), {failures} failed.";
            Host.ShowSnackbar(StatusMessage);
            State.App.RefreshEngineInBackground();
        }
        finally
        {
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
