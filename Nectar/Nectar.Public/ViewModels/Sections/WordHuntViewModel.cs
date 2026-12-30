using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views.Sections.WordHunt;
using Nectar.Services;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels.Sections;

public partial class WordHuntViewModel : ViewModelBase<WordHuntView>
{
    private static readonly SemaphoreSlim AchievementLoadLimiter = new(4);
    private static readonly IReadOnlyList<AchievementSortOption> AvailableSortOptions =
    [
        new("Name", AchievementSortOrder.Default),
        new("Rarest first", AchievementSortOrder.RarestFirst),
        new("Most common first", AchievementSortOrder.MostCommonFirst)
    ];

    private readonly ISteamApi _steamApi;
    private List<WordHuntAchievementViewModel> _allAchievements = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements), nameof(IsWaitingForFirstResults))]
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements))]
    private string? _errorText;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private AchievementTabViewModel? _activeTab;

    [ObservableProperty]
    private AchievementSortOption _selectedSortOption = AvailableSortOptions[0];

    [ObservableProperty]
    private WordHuntWeekViewModel? _selectedWeek;

    [ObservableProperty]
    private string _wordToCheck = string.Empty;

    [ObservableProperty]
    private bool _hideUnplayedGames;

    [ObservableProperty]
    private int _unobtainedAchievementCount;

    [ObservableProperty]
    private int _obtainedAchievementCount;

    public WordHuntViewModel(ISteamApi steamApi)
    {
        _steamApi = steamApi;
        InitializeWeekOptions();
        ActiveTab = Tabs[0];
        _ = LoadAchievementsAsync();
    }

    public ObservableCollection<WordHuntAchievementViewModel> VisibleAchievements { get; } = [];

    public ObservableCollection<WordHuntWordLetterViewModel> WordLetters { get; } = [];

    public ObservableCollection<AchievementTabViewModel> Tabs { get; } =
    [
        new("Unobtained", showUnlocked: false),
        new("Obtained", showUnlocked: true)
    ];

    public ObservableCollection<WordHuntWeekViewModel> WeekOptions { get; } = [];

    public ObservableCollection<WordHuntLetterFilterViewModel> LetterFilters { get; } = CreateLetterFilters();

    public IReadOnlyList<AchievementSortOption> SortOptions => AvailableSortOptions;

    public bool HasVisibleAchievements => VisibleAchievements.Count > 0;

    public bool HasWordToCheck => WordToCheck.Any(char.IsLetter);

    public bool IsWaitingForFirstResults => (IsLoading) && !HasVisibleAchievements;
    
    public string EmptyText
    {
        get
        {
            if (!_allAchievements.Any(achievement => achievement.IsUnlocked == (ActiveTab?.ShowUnlocked ?? false)))
                return ActiveTab?.ShowUnlocked == true
                    ? "No obtained achievements were found in your Steam library."
                    : "No unobtained achievements were found in your Steam library.";

            return "No achievements match the selected filters.";
        }
    }

    public bool IsShowingObtained => ActiveTab?.ShowUnlocked == true;

    public bool HasNoVisibleAchievements =>
        !IsLoading && ErrorText is null && VisibleAchievements.Count == 0;

    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnSelectedSortOptionChanged(AchievementSortOption value) => ApplyFilters();
    partial void OnHideUnplayedGamesChanged(bool value) => ApplyFilters();
    partial void OnSelectedWeekChanged(WordHuntWeekViewModel? value)
    {
        UpdateWordLetters();
        ApplyFilters();
    }
    partial void OnWordToCheckChanged(string value)
    {
        OnPropertyChanged(nameof(HasWordToCheck));
        UpdateWordLetters();
    }

    partial void OnActiveTabChanged(AchievementTabViewModel? oldValue, AchievementTabViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.IsActive = false;
        if (newValue is not null)
            newValue.IsActive = true;
        
        OnPropertyChanged(nameof(IsShowingObtained));
        ApplyFilters();
    }

    [RelayCommand]
    private void SelectTab(AchievementTabViewModel tab) => ActiveTab = tab;

    [RelayCommand]
    private void SelectLetterFilter(WordHuntLetterFilterViewModel selectedFilter)
    {
        foreach (WordHuntLetterFilterViewModel filter in LetterFilters)
        {
            filter.IsActive = filter == selectedFilter;
        }

        ApplyFilters();
    }

    [RelayCommand]
    private void ToggleUnplayedGames() => HideUnplayedGames = !HideUnplayedGames;

    private async Task LoadAchievementsAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary();
            IReadOnlyDictionary<uint, CachedValue<GameAchievementSet>> cached =
                await _steamApi.GetManyCachedGameAchievements(games.Select(game => game.AppId).ToArray());

            Dictionary<uint, GameAchievementSet> achievementsByGame = cached
                .ToDictionary(entry => entry.Key, entry => entry.Value.Value);
            List<Game> gamesToRefresh = games
                .Where(game => !cached.TryGetValue(game.AppId, out CachedValue<GameAchievementSet>? value) ||
                               !value.IsFresh)
                .ToList();
            UpdateAchievements(games, achievementsByGame);
            IsLoading = false;

            List<Task<(Game Game, GameAchievementSet? Achievements, bool Failed)>> pendingLoads =
                gamesToRefresh
                    .Select(game => LoadGameAchievementsAsync(game, cached.ContainsKey(game.AppId)))
                    .ToList();
            int completedSinceUpdate = 0;
            int completedLoads = 0;

            while (pendingLoads.Count > 0)
            {
                Task<(Game Game, GameAchievementSet? Achievements, bool Failed)> completedLoad =
                    await Task.WhenAny(pendingLoads);
                pendingLoads.Remove(completedLoad);
                var result = await completedLoad;

                completedLoads++;
                completedSinceUpdate++;

                if (result.Achievements is not null)
                    achievementsByGame[result.Game.AppId] = result.Achievements;

                if (completedLoads == 1 || completedSinceUpdate >= 5 || pendingLoads.Count == 0)
                {
                    UpdateAchievements(games, achievementsByGame);
                    completedSinceUpdate = 0;
                }
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            ErrorText = "Could not load achievements. Try again later.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateAchievements(IReadOnlyList<Game> games, IReadOnlyDictionary<uint, GameAchievementSet> achievementsByGame)
    {
        _allAchievements = games
            .Where(game => achievementsByGame.ContainsKey(game.AppId))
            .SelectMany(game => achievementsByGame[game.AppId].Achievements
                .Select((achievement, index) => new WordHuntAchievementViewModel(
                    game.Title,
                    game.PlaytimeInMinutes > 0,
                    new AchievementViewModel(achievement, index))))
            .OrderBy(item => item.IsUnlocked)
            .ThenBy(item => !HasAlphabeticCharacter(item.Achievement.Name))
            .ThenBy(item => GetAlphabeticalSortKey(item.Achievement.Name), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.GameTitle, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        UnobtainedAchievementCount = _allAchievements.Count(item => !item.IsUnlocked);
        ObtainedAchievementCount = _allAchievements.Count(item => item.IsUnlocked);
        OnPropertyChanged(nameof(EmptyText));
        UpdateWordLetters();
        ApplyFilters();
    }

    private async Task<(Game Game, GameAchievementSet? Achievements, bool Failed)> LoadGameAchievementsAsync(
        Game game,
        bool hasCachedAchievements)
    {
        await AchievementLoadLimiter.WaitAsync();
        try
        {
            GameAchievementSet achievements = await _steamApi.GetGameAchievements(
                game.AppId,
                forceRefresh: hasCachedAchievements);
            return (game, achievements, false);
        }
        catch (Exception exception)
        {
            Console.WriteLine($"Could not load achievements for {game.Title} ({game.AppId}): {exception}");
            return (game, null, true);
        }
        finally
        {
            AchievementLoadLimiter.Release();
        }
    }

    private void ApplyFilters()
    {
        string search = SearchText.Trim();
        bool showObtained = ActiveTab?.ShowUnlocked ?? false;
        IEnumerable<WordHuntAchievementViewModel> achievements =
            _allAchievements.Where(item => item.IsUnlocked == showObtained);

        if (HideUnplayedGames)
            achievements = achievements.Where(item => item.IsPlayed);

        if (showObtained)
        {
            if (SelectedWeek?.StartDate is { } weekStart)
            {
                DateTime weekEnd = weekStart.AddDays(7);
                achievements = achievements.Where(item =>
                {
                    if (item.UnlockedAt is not { } unlockedAt)
                        return false;

                    DateTime localDate = unlockedAt.ToLocalTime().Date;
                    return localDate >= weekStart && localDate < weekEnd;
                });
            }
        }
        else
        {
            WordHuntLetterFilterViewModel? activeFilter = LetterFilters.FirstOrDefault(filter => filter.IsActive);
            if (activeFilter is { Key: not "All" })
            {
                achievements = activeFilter.Key == "#"
                    ? achievements.Where(item => !HasAlphabeticCharacter(item.Achievement.Name))
                    : achievements.Where(item => GetAlphabeticalSortKey(item.Achievement.Name)
                        .StartsWith(activeFilter.Key, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        if (search.Length > 0)
        {
            achievements = achievements.Where(item =>
                item.GameTitle.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Achievement.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Achievement.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        VisibleAchievements.Clear();
        IEnumerable<WordHuntAchievementViewModel> visibleAchievements = showObtained
            ? achievements
            : SortUnobtainedAchievements(achievements);
        foreach (WordHuntAchievementViewModel achievement in visibleAchievements)
        {
            VisibleAchievements.Add(achievement);
        }

        OnPropertyChanged(nameof(HasNoVisibleAchievements));
        OnPropertyChanged(nameof(HasVisibleAchievements));
        OnPropertyChanged(nameof(IsWaitingForFirstResults));
        OnPropertyChanged(nameof(EmptyText));
    }

    private IEnumerable<WordHuntAchievementViewModel> SortUnobtainedAchievements(
        IEnumerable<WordHuntAchievementViewModel> achievements) =>
        SelectedSortOption.Order switch
        {
            AchievementSortOrder.RarestFirst => achievements
                .OrderBy(item => item.Achievement.GlobalUnlockPercentage)
                .ThenBy(item => !HasAlphabeticCharacter(item.Achievement.Name))
                .ThenBy(item => GetAlphabeticalSortKey(item.Achievement.Name), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.GameTitle, StringComparer.CurrentCultureIgnoreCase),
            AchievementSortOrder.MostCommonFirst => achievements
                .OrderByDescending(item => item.Achievement.GlobalUnlockPercentage)
                .ThenBy(item => !HasAlphabeticCharacter(item.Achievement.Name))
                .ThenBy(item => GetAlphabeticalSortKey(item.Achievement.Name), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.GameTitle, StringComparer.CurrentCultureIgnoreCase),
            _ => achievements
        };

    private void UpdateWordLetters()
    {
        WordLetters.Clear();

        List<WordHuntAchievementViewModel> weeklyAchievements = _allAchievements
            .Where(item => item.IsUnlocked && IsInSelectedWeek(item))
            .ToList();
        HashSet<WordHuntAchievementViewModel> usedAchievements = [];

        foreach (char letter in WordToCheck.Where(char.IsLetter).Select(char.ToUpperInvariant))
        {
            WordHuntAchievementViewModel? source = weeklyAchievements.FirstOrDefault(item =>
                !usedAchievements.Contains(item) &&
                GetAlphabeticalSortKey(item.Achievement.Name)
                    .StartsWith(letter.ToString(), StringComparison.OrdinalIgnoreCase));

            if (source is not null)
                usedAchievements.Add(source);

            WordLetters.Add(new WordHuntWordLetterViewModel(letter, source));
        }
    }

    private bool IsInSelectedWeek(WordHuntAchievementViewModel achievement)
    {
        if (SelectedWeek?.StartDate is not { } weekStart || achievement.UnlockedAt is not { } unlockedAt)
            return false;

        DateTime localDate = unlockedAt.ToLocalTime().Date;
        return localDate >= weekStart && localDate < weekStart.AddDays(7);
    }

    private void InitializeWeekOptions()
    {
        DateTime currentWeekStart = GetWeekStart(DateTime.Today);
        DateTime lastWeekStart = currentWeekStart.AddDays(-7);

        WeekOptions.Add(CreateWeekOption("Current week", currentWeekStart));
        WeekOptions.Add(CreateWeekOption("Last week", lastWeekStart));
        SelectedWeek = WeekOptions[0];
    }

    private static WordHuntWeekViewModel CreateWeekOption(string label, DateTime weekStart)
    {
        DateTime weekEnd = weekStart.AddDays(6);
        return new WordHuntWeekViewModel(
            $"{label} ({weekStart:ddd, d MMM} – {weekEnd:ddd, d MMM yyyy})",
            weekStart);
    }

    private static DateTime GetWeekStart(DateTime date) =>
        date.AddDays(-(int)date.DayOfWeek).Date;

    private static bool HasAlphabeticCharacter(string value) =>
        value.Any(char.IsLetter);

    private static string GetAlphabeticalSortKey(string value)
    {
        for (int index = 0; index < value.Length; index++)
        {
            if (char.IsLetter(value[index]))
                return value[index..];
        }

        return value;
    }

    private static ObservableCollection<WordHuntLetterFilterViewModel> CreateLetterFilters()
    {
        ObservableCollection<WordHuntLetterFilterViewModel> filters =
        [
            new("All", "All")
        ];

        foreach (char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        {
            filters.Add(new WordHuntLetterFilterViewModel(letter.ToString(), letter.ToString()));
        }

        filters.Add(new WordHuntLetterFilterViewModel("#", "#"));
        filters[0].IsActive = true;
        return filters;
    }
}
