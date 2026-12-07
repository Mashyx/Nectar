using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.Services;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels;

public partial class GameDetailsViewModel : ViewModelBase<GameDetailsView>
{
    private static readonly IReadOnlyList<AchievementSortOption> AvailableSortOptions =
    [
        new("Default order", AchievementSortOrder.Default),
        new("Rarest first", AchievementSortOrder.RarestFirst),
        new("Most common first", AchievementSortOrder.MostCommonFirst),
        new("Recently unlocked", AchievementSortOrder.RecentlyUnlocked)
    ];

    private readonly ISteamApi _steamApi;
    private readonly NavigationService _navigationService;
    private List<AchievementViewModel> _allAchievements = [];

    [ObservableProperty]
    private AchievementTabViewModel? _activeTab;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private AchievementSortOption _selectedSortOption = AvailableSortOptions[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements))]
    private bool _isLoading = true;

    [ObservableProperty]
    private string _syncStatusText = "Steam achievements";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoVisibleAchievements))]
    private string? _errorText;

    public GameDetailsViewModel(
        GameCardViewModel game,
        string returnPageTitle,
        ISteamApi steamApi,
        NavigationService navigationService)
    {
        Game = game;
        ReturnPageTitle = returnPageTitle;
        _steamApi = steamApi;
        _navigationService = navigationService;

        ActiveTab = Tabs[0];
        _ = LoadAchievementsAsync();
    }

    public GameCardViewModel Game { get; }
    public string ReturnPageTitle { get; }

    public IReadOnlyList<AchievementTabViewModel> Tabs { get; } =
    [
        new("All achievements", showUnlocked: null),
        new("Unlocked", showUnlocked: true),
        new("Locked", showUnlocked: false)
    ];

    public IReadOnlyList<AchievementSortOption> SortOptions => AvailableSortOptions;
    public ObservableCollection<AchievementViewModel> VisibleAchievements { get; } = [];

    public string Details =>
        Game.Genres.Count == 0
            ? $"{Game.PlaytimeHours} hours played"
            : $"{string.Join(", ", Game.Genres)} · {Game.PlaytimeHours} hours played";

    public int UnlockedCount => _allAchievements.Count(achievement => achievement.IsUnlocked);
    public int TotalCount => _allAchievements.Count;
    public double CompletionPercentage => TotalCount == 0 ? 0 : UnlockedCount * 100.0 / TotalCount;

    public string AchievementSummary => $"{UnlockedCount} / {TotalCount} achievements";
    public string CompletionText => $"{Math.Floor(CompletionPercentage):0}% complete";

    public string RemainingText
    {
        get
        {
            int remainingCount = TotalCount - UnlockedCount;

            if (TotalCount == 0)
                return "This game has no Steam achievements.";

            if (remainingCount == 0)
                return "Every achievement unlocked. Game completed!";

            return remainingCount == 1
                ? "1 achievement left to complete this game."
                : $"{remainingCount} achievements left to complete this game.";
        }
    }

    public bool HasNoVisibleAchievements => !IsLoading && ErrorText is null && VisibleAchievements.Count == 0;

    public string EmptyText =>
        TotalCount == 0 ? "This game has no Steam achievements." : "No achievements match your search.";

    [RelayCommand]
    private void GoBack() => _navigationService.GoBack();

    [RelayCommand]
    private void SelectTab(AchievementTabViewModel tab) => ActiveTab = tab;

    partial void OnActiveTabChanged(AchievementTabViewModel? oldValue, AchievementTabViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.IsActive = false;

        if (newValue is not null)
            newValue.IsActive = true;

        ApplyFilters();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnSelectedSortOptionChanged(AchievementSortOption value) => ApplyFilters();

    private async Task LoadAchievementsAsync()
    {
        try
        {
            GameAchievementSet? cachedAchievements = await _steamApi.GetCachedGameAchievements(Game.Game.AppId);
            if (cachedAchievements is not null)
            {
                ShowAchievements(cachedAchievements);
            }

            bool cacheIsFresh = cachedAchievements is not null &&
                                DateTimeOffset.UtcNow - cachedAchievements.SyncedAt < ISteamApi.GameAchievementsCacheDuration;

            if (!cacheIsFresh)
            {
                ShowAchievements(await _steamApi.GetGameAchievements(Game.Game.AppId, forceRefresh: true));
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            if (_allAchievements.Count == 0)
            {
                ErrorText = "Could not load achievements from Steam. Try again later.";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ShowAchievements(GameAchievementSet achievementSet)
    {
        _allAchievements = achievementSet.Achievements
            .Select((achievement, index) => new AchievementViewModel(achievement, index))
            .ToList();

        foreach (AchievementTabViewModel tab in Tabs)
        {
            tab.Count = tab.ShowUnlocked is null
                ? TotalCount
                : _allAchievements.Count(achievement => achievement.IsUnlocked == tab.ShowUnlocked);
        }

        SyncStatusText = $"Steam achievements · Last synced {FormatTimeSince(achievementSet.SyncedAt)}";
        Game.SetAchievementCounts(UnlockedCount, TotalCount);

        OnPropertyChanged(nameof(UnlockedCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(CompletionPercentage));
        OnPropertyChanged(nameof(AchievementSummary));
        OnPropertyChanged(nameof(CompletionText));
        OnPropertyChanged(nameof(RemainingText));
        OnPropertyChanged(nameof(EmptyText));

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<AchievementViewModel> achievements = _allAchievements.Where(MatchesFilters);

        VisibleAchievements.Clear();
        foreach (AchievementViewModel achievement in SortAchievements(achievements))
        {
            VisibleAchievements.Add(achievement);
        }

        OnPropertyChanged(nameof(HasNoVisibleAchievements));
    }

    private bool MatchesFilters(AchievementViewModel achievement)
    {
        if (ActiveTab?.ShowUnlocked is { } showUnlocked && achievement.IsUnlocked != showUnlocked)
            return false;

        string search = SearchText.Trim();
        return search.Length == 0 ||
               achievement.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               achievement.Description.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerable<AchievementViewModel> SortAchievements(IEnumerable<AchievementViewModel> achievements) =>
        SelectedSortOption.Order switch
        {
            AchievementSortOrder.RarestFirst => achievements.OrderBy(achievement => achievement.GlobalUnlockPercentage),
            AchievementSortOrder.MostCommonFirst => achievements.OrderByDescending(achievement => achievement.GlobalUnlockPercentage),
            AchievementSortOrder.RecentlyUnlocked => achievements
                .OrderByDescending(achievement => achievement.UnlockedAt ?? DateTimeOffset.MinValue)
                .ThenBy(achievement => achievement.DefaultOrder),
            _ => achievements.OrderBy(achievement => achievement.DefaultOrder)
        };

    private static string FormatTimeSince(DateTimeOffset moment)
    {
        TimeSpan elapsed = DateTimeOffset.UtcNow - moment;

        if (elapsed < TimeSpan.FromMinutes(1))
            return "just now";

        if (elapsed < TimeSpan.FromHours(1))
            return $"{(int)elapsed.TotalMinutes} min ago";

        if (elapsed < TimeSpan.FromDays(1))
            return $"{(int)elapsed.TotalHours} h ago";

        return moment.LocalDateTime.ToString("d MMM yyyy");
    }
}
