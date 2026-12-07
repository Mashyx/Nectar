using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Bingo;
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
    private readonly BingoBoardService _bingoBoardService;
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
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private bool _showOnlySelectedGames;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleGames))]
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectionSummary))]
    private int _selectedGameCount;

    [ObservableProperty]
    private int _columnCount = 4;

    private List<GameCardViewModel> _visibleGames = [];

    public LibraryViewModel(
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        BingoBoardService bingoBoardService)
    {
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;
        _bingoBoardService = bingoBoardService;

        ActiveTab = Tabs[0];
        _ = LoadGamesAsync();
    }

    public IReadOnlyList<LibraryTabViewModel> Tabs { get; } =
    [
        new("All games", status: null),
        new("Playing", GameStatus.InProgress),
        new("Completed", GameStatus.Completed),
        new("Not started", GameStatus.NotStarted)
    ];

    public IReadOnlyList<LibrarySortOption> SortOptions => AvailableSortOptions;
    public ObservableCollection<string> GenreOptions { get; } = [AllGenresOption];
    public ObservableCollection<GameCardRowViewModel> VisibleGameRows { get; } = [];

    public bool HasActiveFilters => ShowOnlyGamesWithAchievements || ShowOnlySelectedGames;
    public bool HasNoVisibleGames => !IsLoading && _visibleGames.Count == 0;
    public bool HasSelection => SelectedGameCount > 0;

    public string SelectionSummary =>
        SelectedGameCount == 1 ? "1 game selected" : $"{SelectedGameCount} games selected";

    [RelayCommand]
    private void SelectTab(LibraryTabViewModel tab) => ActiveTab = tab;

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (GameCardViewModel game in _allGames.Where(game => game.IsSelected))
        {
            game.IsSelected = false;
        }
    }

    [RelayCommand]
    private void AddSelectionToBingoBoard()
    {
        List<Game> selectedGames = _allGames
            .Where(game => game.IsSelected)
            .Select(game => game.Game)
            .ToList();

        ClearSelection();
        _bingoBoardService.AddGames(selectedGames);
    }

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
    partial void OnShowOnlySelectedGamesChanged(bool value) => ApplyFilters();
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
            case nameof(GameCardViewModel.IsSelected):
                SelectedGameCount = _allGames.Count(card => card.IsSelected);
                if (ShowOnlySelectedGames)
                    ApplyFilters();
                break;

            case nameof(GameCardViewModel.Genre):
                AddGenreOption(game.Genre);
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

        if (SelectedGenre is not null && SelectedGenre != AllGenresOption && game.Genre != SelectedGenre)
            return false;

        if (ShowOnlyGamesWithAchievements && !game.HasAchievements)
            return false;

        return !ShowOnlySelectedGames || game.IsSelected;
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
