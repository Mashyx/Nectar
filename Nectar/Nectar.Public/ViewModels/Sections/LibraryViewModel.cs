using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Public.Services;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels;

public partial class LibraryViewModel : ViewModelBase<LibraryView>
{
    private static readonly IReadOnlyList<LibrarySortOption> AvailableSortOptions =
    [
        new("Recently played", LibrarySortOrder.RecentlyPlayed),
        new("Most played", LibrarySortOrder.MostPlayed),
        new("Title", LibrarySortOrder.Title),
        new("Completion", LibrarySortOrder.Completion)
    ];

    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;
    private readonly NavigationService _navigationService;
    private readonly DispatcherTimer _refreshTimer;
    private List<GameCardViewModel> _allGames = [];
    private int _loadVersion;

    [ObservableProperty]
    private LibraryTabViewModel? _activeTab;

    [ObservableProperty]
    private string _searchText = string.Empty;

    // What is typed in the tag box; the filter only applies once it names a tag.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTagText))]
    private string? _tagText = string.Empty;

    // Every store tag Steam knows, offered in the tag box.
    [ObservableProperty]
    private IReadOnlyList<string> _tagCatalog = [];

    private string? _selectedTag;

    [ObservableProperty]
    private LibrarySortOption _selectedSortOption = AvailableSortOptions[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private bool _showOnlyGamesWithAchievements;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleGames))]
    private bool _isLoading = true;

    [ObservableProperty]
    private int _columnCount = 4;

    private List<GameCardViewModel> _visibleGames = [];

    public LibraryViewModel(
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        NavigationService navigationService)
    {
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;
        _navigationService = navigationService;

        // Game details arrive one by one while loading; the timer folds them into one refresh per interval
        // instead of filtering, sorting and rebuilding the rows for every single game.
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            ApplyFilters();
        };

        // Loading starts when the view is shown (see Reload), so a visit always picks up the latest data.
        ActiveTab = Tabs[0];
        RestorePreferences();
    }

    // True until the saved choices are read, so setting the defaults in the constructor does not overwrite them.
    private bool _isRestoringPreferences = true;

    // The tab, tag, sort order and filter of the last visit.
    private void RestorePreferences()
    {
        if (LibraryPreferences.Load() is not { } preferences)
        {
            _isRestoringPreferences = false;
            return;
        }

        try
        {
            ActiveTab = Tabs.FirstOrDefault(tab => tab.Title == preferences.Tab) ?? Tabs[0];
            SelectedSortOption = AvailableSortOptions.FirstOrDefault(option => option.Title == preferences.Sort) ?? AvailableSortOptions[0];
            ShowOnlyGamesWithAchievements = preferences.OnlyWithAchievements;

            // Set after the text: the catalog the text is matched against is not loaded yet.
            TagText = preferences.Tag ?? string.Empty;
            _selectedTag = preferences.Tag;
        }
        finally
        {
            _isRestoringPreferences = false;
        }
    }

    private void SavePreferences()
    {
        if (_isRestoringPreferences)
            return;

        new LibraryPreferences(ActiveTab?.Title, _selectedTag, SelectedSortOption.Title, ShowOnlyGamesWithAchievements).Save();
    }

    public IReadOnlyList<LibraryTabViewModel> Tabs { get; } =
    [
        new("All games", status: null),
        new("In progress", GameStatus.InProgress),
        new("Completed", GameStatus.Completed),
        new("Not started", GameStatus.NotStarted)
    ];

    /// <summary>Where the game list was scrolled to; the view is built anew on every visit and scrolls back here.</summary>
    public Vector ScrollOffset { get; set; }

    public IReadOnlyList<LibrarySortOption> SortOptions => AvailableSortOptions;
    public ObservableCollection<GameCardRowViewModel> VisibleGameRows { get; } = [];

    public bool HasActiveFilters => ShowOnlyGamesWithAchievements;
    public bool HasTagText => !string.IsNullOrEmpty(TagText);
    public bool HasNoVisibleGames => !IsLoading && _visibleGames.Count == 0;

    [RelayCommand]
    private void SelectTab(LibraryTabViewModel tab) => ActiveTab = tab;

    [RelayCommand]
    private void OpenGameDetails(GameCardViewModel game) =>
        _navigationService.OpenPage(new GameDetailsViewModel(game, "Library", _steamApi, _navigationService));

    partial void OnActiveTabChanged(LibraryTabViewModel? oldValue, LibraryTabViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.IsActive = false;

        if (newValue is not null)
            newValue.IsActive = true;

        ApplyFilters();
        SavePreferences();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilters();

    partial void OnTagTextChanged(string? value)
    {
        string? tag = TagCatalog.FirstOrDefault(known => string.Equals(known, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (tag == _selectedTag)
            return;

        _selectedTag = tag;
        ApplyFilters();
        SavePreferences();
    }

    [RelayCommand]
    private void ClearTag() => TagText = string.Empty;

    private async Task LoadTagCatalogAsync()
    {
        if (TagCatalog.Count > 0)
            return;

        try
        {
            TagCatalog = await _steamApi.GetAllStoreTags();
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    partial void OnSelectedSortOptionChanged(LibrarySortOption value)
    {
        ApplyFilters();
        SavePreferences();
    }

    partial void OnShowOnlyGamesWithAchievementsChanged(bool value)
    {
        ApplyFilters();
        SavePreferences();
    }
    partial void OnColumnCountChanged(int value) => UpdateRows();

    /// <summary>
    /// Brings the library up to date. The view calls this every time it is shown: this page lives for the whole
    /// session, so a visit after a sync, an account change or an hour of playing must still show current data.
    /// Cards that are already there are kept; only what changed is updated.
    /// </summary>
    public void Reload()
    {
        _ = LoadTagCatalogAsync();
        _ = LoadGamesAsync();
    }

    private async Task LoadGamesAsync()
    {
        int loadVersion = ++_loadVersion;
        IsLoading = _allGames.Count == 0;

        try
        {
            List<Game> games = await _steamApi.GetUserLibrary();

            // A newer reload started while this one waited; its result wins.
            if (loadVersion != _loadVersion)
                return;

            if (HasLibraryChanged(games))
                ReplaceGames(games);

            List<GameCardViewModel> currentGames = _allGames;
            IReadOnlyDictionary<uint, CachedGameData> cachedData =
                await _steamApi.GetCachedGameData(currentGames.Select(game => game.Game.AppId).ToList());

            if (loadVersion != _loadVersion)
                return;

            // Cached values are applied before the first filter pass, so the cards appear sorted and counted once.
            foreach (GameCardViewModel game in currentGames)
            {
                cachedData.TryGetValue(game.Game.AppId, out CachedGameData? data);

                if (data is not null)
                    game.ApplyCachedData(data);

                // Artwork is loaded by each card once it is shown. The data used for tabs, filters and sorting is
                // fetched here for every game whose cached values are missing or expired.
                if (data is not { IsFresh: true })
                    _ = game.LoadDataAsync(data);
            }

            _refreshTimer.Stop();
            ApplyFilters();
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
        finally
        {
            if (loadVersion == _loadVersion)
                IsLoading = false;
        }
    }

    private bool HasLibraryChanged(List<Game> games) =>
        games.Count != _allGames.Count ||
        games.Where((game, index) =>
        {
            Game current = _allGames[index].Game;
            return game.AppId != current.AppId ||
                   game.Title != current.Title ||
                   game.PlaytimeInMinutes != current.PlaytimeInMinutes ||
                   game.RecentPlaytimeInMinutes != current.RecentPlaytimeInMinutes ||
                   game.LastPlayedAt != current.LastPlayedAt;
        }).Any();

    private void ReplaceGames(List<Game> games)
    {
        foreach (GameCardViewModel game in _allGames)
        {
            game.PropertyChanged -= OnGameCardPropertyChanged;
        }

        _allGames = games
            .Select(game => new GameCardViewModel(game, _iconCacheService, _steamApi)
            {
                OpenCommand = OpenGameDetailsCommand
            })
            .ToList();

        foreach (GameCardViewModel game in _allGames)
        {
            game.PropertyChanged += OnGameCardPropertyChanged;
        }
    }

    private void OnGameCardPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (sender is not GameCardViewModel game)
            return;

        switch (eventArguments.PropertyName)
        {
            case nameof(GameCardViewModel.Tags):
            case nameof(GameCardViewModel.Status):
                ScheduleRefresh();
                break;
        }
    }

    private void ScheduleRefresh()
    {
        if (!_refreshTimer.IsEnabled)
            _refreshTimer.Start();
    }

    // Each tab shows how many games it would list with the current search, tag and filter.
    private void UpdateTabCounts(List<GameCardViewModel> matchingGames)
    {
        foreach (LibraryTabViewModel tab in Tabs)
        {
            tab.Count = tab.Status is null
                ? matchingGames.Count
                : matchingGames.Count(game => game.Status == tab.Status);
        }
    }

    private void ApplyFilters()
    {
        List<GameCardViewModel> matchingGames = _allGames.Where(MatchesFilters).ToList();
        UpdateTabCounts(matchingGames);

        List<GameCardViewModel> filteredGames = SortGames(matchingGames.Where(IsOnActiveTab)).ToList();

        if (filteredGames.SequenceEqual(_visibleGames))
            return;

        _visibleGames = filteredGames;
        UpdateRows();
        OnPropertyChanged(nameof(HasNoVisibleGames));
    }

    // Rows and the cards in them are updated in place: a card whose game stays at the same spot is kept,
    // so a filter or sort change only builds the cards that actually moved.
    private void UpdateRows()
    {
        int columnCount = Math.Max(1, ColumnCount);
        GameCardViewModel[][] rows = _visibleGames.Chunk(columnCount).ToArray();

        for (int index = 0; index < rows.Length; index++)
        {
            if (index < VisibleGameRows.Count)
                VisibleGameRows[index].Update(rows[index], columnCount);
            else
                VisibleGameRows.Add(new GameCardRowViewModel(rows[index], columnCount));
        }

        while (VisibleGameRows.Count > rows.Length)
        {
            VisibleGameRows.RemoveAt(VisibleGameRows.Count - 1);
        }
    }

    private bool IsOnActiveTab(GameCardViewModel game) =>
        ActiveTab?.Status is not { } status || game.Status == status;

    // Everything but the tab, which only picks from these games.
    private bool MatchesFilters(GameCardViewModel game)
    {
        if (!string.IsNullOrWhiteSpace(SearchText) &&
            !game.Title.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        if (_selectedTag is not null && !game.Tags.Contains(_selectedTag))
            return false;

        return !ShowOnlyGamesWithAchievements || game.HasAchievements;
    }

    private IEnumerable<GameCardViewModel> SortGames(IEnumerable<GameCardViewModel> games) =>
        SelectedSortOption.Order switch
        {
            LibrarySortOrder.MostPlayed => games
                .OrderByDescending(game => game.PlaytimeInMinutes)
                .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase),
            LibrarySortOrder.Title => games
                .OrderBy(game => game.Title, StringComparer.OrdinalIgnoreCase),
            LibrarySortOrder.Completion => games
                .OrderByDescending(game => game.AchievementProgress)
                .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase),
            _ => games
                .OrderByDescending(game => game.LastPlayedAt ?? DateTimeOffset.MinValue)
                .ThenByDescending(game => game.PlaytimeInMinutes)
                .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
        };
}
