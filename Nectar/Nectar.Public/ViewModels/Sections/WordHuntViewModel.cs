using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views.Sections.WordHunt;
using Nectar.Services;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels.Sections;

public partial class WordHuntViewModel : ViewModelBase<WordHuntView>
{
    private static readonly SemaphoreSlim AchievementLoadLimiter = new(4);

    private readonly ISteamApi _steamApi;
    private List<WordHuntAchievementViewModel> _allAchievements = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements), nameof(IsWaitingForFirstResults))]
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText), nameof(HasNoVisibleAchievements), nameof(IsWaitingForFirstResults))]
    private bool _isRefreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements))]
    private string? _errorText;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _hideUnplayedGames;

    [ObservableProperty]
    private int _unobtainedAchievementCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoadWarningText))]
    private int _failedGameCount;

    public WordHuntViewModel(ISteamApi steamApi)
    {
        _steamApi = steamApi;
        _ = LoadAchievementsAsync();
    }

    public ObservableCollection<WordHuntAchievementViewModel> VisibleAchievements { get; } = [];

    public ObservableCollection<WordHuntLetterFilterViewModel> LetterFilters { get; } = CreateLetterFilters();

    public bool HasVisibleAchievements => VisibleAchievements.Count > 0;

    public bool IsWaitingForFirstResults => (IsLoading || IsRefreshing) && !HasVisibleAchievements;

    public string SummaryText
    {
        get
        {
            if (IsLoading)
                return "Loading achievements from your Steam library...";

            string label = UnobtainedAchievementCount == 1 ? "achievement" : "achievements";
            string summary = $"{UnobtainedAchievementCount:N0} unobtained {label} across your library";
            return IsRefreshing ? $"{summary} · Updating from Steam..." : summary;
        }
    }

    public string? LoadWarningText => FailedGameCount == 0
        ? null
        : $"Could not load achievements for {FailedGameCount} {(FailedGameCount == 1 ? "game" : "games")}.";

    public string EmptyText => _allAchievements.Count == 0
        ? "No unobtained achievements were found in your Steam library."
        : "No achievements match the selected filters.";

    public bool HasNoVisibleAchievements =>
        !IsLoading && !IsRefreshing && ErrorText is null && VisibleAchievements.Count == 0;

    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnHideUnplayedGamesChanged(bool value) => ApplyFilters();

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(SummaryText));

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
            IsRefreshing = gamesToRefresh.Count > 0;
            UpdateAchievements(games, achievementsByGame);
            IsLoading = false;

            var results = await Task.WhenAll(gamesToRefresh.Select(game =>
                LoadGameAchievementsAsync(game, cached.ContainsKey(game.AppId))));

            FailedGameCount = results.Count(result => result.Failed);
            foreach (var result in results)
            {
                if (result.Achievements is not null)
                    achievementsByGame[result.Game.AppId] = result.Achievements;
            }

            UpdateAchievements(games, achievementsByGame);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            ErrorText = "Could not load achievements. Try again later.";
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    private void UpdateAchievements(IReadOnlyList<Game> games, IReadOnlyDictionary<uint, GameAchievementSet> achievementsByGame)
    {
        _allAchievements = games
            .Where(game => achievementsByGame.ContainsKey(game.AppId))
            .SelectMany(game => achievementsByGame[game.AppId].Achievements
                .Where(achievement => !achievement.IsUnlocked)
                .Select((achievement, index) => new WordHuntAchievementViewModel(
                    game.Title,
                    game.PlaytimeInMinutes == 0,
                    new AchievementViewModel(achievement, index))))
            .OrderBy(item => !HasAlphabeticCharacter(item.Achievement.Name))
            .ThenBy(item => GetAlphabeticalSortKey(item.Achievement.Name), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.GameTitle, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        UnobtainedAchievementCount = _allAchievements.Count;
        OnPropertyChanged(nameof(SummaryText));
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
        IEnumerable<WordHuntAchievementViewModel> achievements = _allAchievements;

        if (HideUnplayedGames)
            achievements = achievements.Where(item => !item.IsUnplayed);

        WordHuntLetterFilterViewModel? activeFilter = LetterFilters.FirstOrDefault(filter => filter.IsActive);
        if (activeFilter is { Key: not "All" })
        {
            achievements = activeFilter.Key == "#"
                ? achievements.Where(item => !HasAlphabeticCharacter(item.Achievement.Name))
                : achievements.Where(item => GetAlphabeticalSortKey(item.Achievement.Name)
                    .StartsWith(activeFilter.Key, StringComparison.CurrentCultureIgnoreCase));
        }

        if (search.Length > 0)
        {
            achievements = achievements.Where(item =>
                item.GameTitle.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Achievement.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Achievement.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        VisibleAchievements.Clear();
        foreach (WordHuntAchievementViewModel achievement in achievements)
        {
            VisibleAchievements.Add(achievement);
        }

        OnPropertyChanged(nameof(HasNoVisibleAchievements));
        OnPropertyChanged(nameof(HasVisibleAchievements));
        OnPropertyChanged(nameof(IsWaitingForFirstResults));
        OnPropertyChanged(nameof(EmptyText));
    }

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
