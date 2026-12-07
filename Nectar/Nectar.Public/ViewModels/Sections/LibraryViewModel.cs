using System.Collections.ObjectModel;
using System.ComponentModel;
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
    private const string AllGenresOption = "All genres";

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
    private List<GameCardViewModel> _allGames = [];

    [ObservableProperty]
    private LibraryTabViewModel? _activeTab;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string? _selectedGenre = AllGenresOption;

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

        ActiveTab = Tabs[0];
        _ = LoadGamesAsync();
    }

    public IReadOnlyList<LibraryTabViewModel> Tabs { get; } =
    [
        new("All games", status: null),
        new("In progress", GameStatus.InProgress),
        new("Completed", GameStatus.Completed),
        new("Not started", GameStatus.NotStarted)
    ];

    public IReadOnlyList<LibrarySortOption> SortOptions => AvailableSortOptions;
    public ObservableCollection<string> GenreOptions { get; } = [AllGenresOption];
    public ObservableCollection<GameCardRowViewModel> VisibleGameRows { get; } = [];

    public bool HasActiveFilters => ShowOnlyGamesWithAchievements;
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
    }

    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnSelectedGenreChanged(string? value) => ApplyFilters();
    partial void OnSelectedSortOptionChanged(LibrarySortOption value) => ApplyFilters();
    partial void OnShowOnlyGamesWithAchievementsChanged(bool value) => ApplyFilters();
    partial void OnColumnCountChanged(int value) => RebuildRows();

    private async Task LoadGamesAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary();
            _allGames = games
                .Select(game => new GameCardViewModel(game, _iconCacheService, _steamApi))
                .ToList();

            foreach (GameCardViewModel game in _allGames)
            {
                game.PropertyChanged += OnGameCardPropertyChanged;
            }

            UpdateTabCounts();
            ApplyFilters();

            foreach (GameCardViewModel game in _allGames)
            {
                _ = game.LoadDetailsAsync();
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OnGameCardPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (sender is not GameCardViewModel game)
            return;

        switch (eventArguments.PropertyName)
        {
            case nameof(GameCardViewModel.Genres):
                foreach (string genre in game.Genres)
                {
                    AddGenreOption(genre);
                }

                ApplyFilters();
                break;

            case nameof(GameCardViewModel.Status):
                UpdateTabCounts();
                ApplyFilters();
                break;
        }
    }

    private void AddGenreOption(string genre)
    {
        if (string.IsNullOrEmpty(genre) || GenreOptions.Contains(genre))
            return;

        int insertIndex = 1;
        while (insertIndex < GenreOptions.Count &&
               string.Compare(GenreOptions[insertIndex], genre, StringComparison.OrdinalIgnoreCase) < 0)
        {
            insertIndex++;
        }

        GenreOptions.Insert(insertIndex, genre);
    }

    private void UpdateTabCounts()
    {
        foreach (LibraryTabViewModel tab in Tabs)
        {
            tab.Count = tab.Status is null
                ? _allGames.Count
                : _allGames.Count(game => game.Status == tab.Status);
        }
    }

    private void ApplyFilters()
    {
        List<GameCardViewModel> filteredGames = SortGames(_allGames.Where(MatchesFilters)).ToList();

        if (filteredGames.SequenceEqual(_visibleGames))
            return;

        _visibleGames = filteredGames;
        RebuildRows();
        OnPropertyChanged(nameof(HasNoVisibleGames));
    }

    private void RebuildRows()
    {
        int columnCount = Math.Max(1, ColumnCount);

        VisibleGameRows.Clear();
        foreach (GameCardViewModel[] rowGames in _visibleGames.Chunk(columnCount))
        {
            VisibleGameRows.Add(new GameCardRowViewModel(rowGames));
        }
    }

    private bool MatchesFilters(GameCardViewModel game)
    {
        if (ActiveTab?.Status is { } status && game.Status != status)
            return false;

        if (!string.IsNullOrWhiteSpace(SearchText) &&
            !game.Title.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        if (SelectedGenre is not null && SelectedGenre != AllGenresOption && !game.Genres.Contains(SelectedGenre))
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
                .OrderByDescending(game => game.RecentPlaytimeInMinutes)
                .ThenByDescending(game => game.PlaytimeInMinutes)
                .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
        };
}
