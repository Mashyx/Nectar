using System.Globalization;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Services;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels.Components;

public partial class GameCardViewModel : ObservableObject
{
    private readonly SteamIconCacheService _iconCacheService;
    private readonly ISteamApi _steamApi;

    // A large library starts hundreds of loads at once; the limits keep Steam, the disk cache and the
    // thread pool from being flooded so the games on screen finish first.
    private static readonly SemaphoreSlim ImageLoadLimiter = new(6);
    private static readonly SemaphoreSlim DataLoadLimiter = new(8);

    private Task? _imageLoad;
    private Task? _dataLoad;

    [ObservableProperty]
    private Bitmap? _image;

    // Steam lists labels such as "Indie" next to real genres; the card shows a real genre when there is one.
    private static readonly string[] LabelsThatAreNotGenres = ["Indie", "Free To Play", "Early Access"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrimaryGenre), nameof(Details))]
    private IReadOnlyList<string> _genres = [];

    public GameCardViewModel(Game game, SteamIconCacheService iconCacheService, ISteamApi steamApi)
    {
        Game = game;
        _iconCacheService = iconCacheService;
        _steamApi = steamApi;
    }

    public Game Game { get; }

    /// <summary>What clicking the card does; set by the page that shows it.</summary>
    public ICommand? OpenCommand { get; init; }

    public string Title => Game.Title;
    public string Platform => "Steam";
    public int PlaytimeInMinutes => Game.PlaytimeInMinutes;
    public int RecentPlaytimeInMinutes => Game.RecentPlaytimeInMinutes;
    public DateTimeOffset? LastPlayedAt => Game.LastPlayedAt;

    public string PlaytimeHours => (PlaytimeInMinutes / 60.0).ToString("0.#", CultureInfo.InvariantCulture);
    public string PlaytimeText => $"{PlaytimeHours} h played";

    public string PrimaryGenre =>
        Genres.FirstOrDefault(genre => !LabelsThatAreNotGenres.Contains(genre)) ?? Genres.FirstOrDefault() ?? string.Empty;

    public string Details => string.IsNullOrEmpty(PrimaryGenre) ? PlaytimeText : $"{PrimaryGenre} · {PlaytimeText}";

    public int UnlockedAchievementCount => Game.AchievementCount;
    public int TotalAchievementCount => Game.TotalAchievements;
    public bool HasAchievements => TotalAchievementCount > 0;

    public double AchievementProgress =>
        HasAchievements ? UnlockedAchievementCount * 100.0 / TotalAchievementCount : 0;

    public string AchievementPercentageText => $"{Math.Floor(AchievementProgress):0}%";
    public string AchievementCountText => $"{UnlockedAchievementCount} / {TotalAchievementCount}";

    public string StatusDetails => HasAchievements ? AchievementCountText : Platform;

    public string AchievementSummary =>
        HasAchievements ? $"{AchievementCountText} achievements" : "No Steam achievements";

    public GameStatus Status
    {
        get
        {
            if (HasAchievements && UnlockedAchievementCount == TotalAchievementCount)
                return GameStatus.Completed;

            return PlaytimeInMinutes > 0 ? GameStatus.InProgress : GameStatus.NotStarted;
        }
    }

    public string StatusText => Status switch
    {
        GameStatus.Completed => "Completed",
        GameStatus.InProgress => "In progress",
        _ => "Not started"
    };

    public bool IsCompleted => Status == GameStatus.Completed;
    public bool IsInProgress => Status == GameStatus.InProgress;
    public bool IsNotStarted => Status == GameStatus.NotStarted;

    public Geometry StatusIcon => Status switch
    {
        GameStatus.Completed => AppIcons.Check,
        GameStatus.InProgress => AppIcons.FilledCircle,
        _ => AppIcons.OutlinedCircle
    };

    /// <summary>Loads the artwork and the data together, for places that show only a few cards.</summary>
    public Task LoadDetailsAsync() => Task.WhenAll(EnsureImageLoadedAsync(), LoadDataAsync());

    /// <summary>Loads the card artwork once; later calls return the same load.</summary>
    public Task EnsureImageLoadedAsync() => _imageLoad ??= LoadImageAsync();

    private async Task LoadImageAsync()
    {
        await ImageLoadLimiter.WaitAsync();
        try
        {
            Image = await _iconCacheService.GetCardArtworkAsync(Game.AppId);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
        finally
        {
            ImageLoadLimiter.Release();
        }
    }

    /// <summary>Shows values read from the cache right away, before anything is fetched.</summary>
    public void ApplyCachedData(CachedGameData data)
    {
        if (data.UnlockedAchievements is not null && data.TotalAchievements is not null)
            SetAchievementCounts(data.UnlockedAchievements.Value, data.TotalAchievements.Value);

        if (data.Genres is not null)
            SetGenres(data.Genres.Value);
    }

    /// <summary>
    /// Loads the achievement counts and genres, which tabs, filters and sorting depend on. With cached data given,
    /// fresh values are kept as they are and expired ones are fetched from Steam directly; without it, the cache
    /// decides. A load that is still running is reused.
    /// </summary>
    public Task LoadDataAsync(CachedGameData? cached = null)
    {
        if (_dataLoad is { IsCompleted: false })
            return _dataLoad;

        return _dataLoad = LoadDataCoreAsync(cached);
    }

    private async Task LoadDataCoreAsync(CachedGameData? cached)
    {
        await DataLoadLimiter.WaitAsync();
        try
        {
            uint appId = Game.AppId;
            Task<int> unlockedCount = LoadValue(cached?.UnlockedAchievements,
                forceRefresh => _steamApi.GetUserAchievementsForGame(appId, forceRefresh));
            Task<int> totalCount = LoadValue(cached?.TotalAchievements,
                forceRefresh => _steamApi.GetTotalAchievementsForGame(appId, forceRefresh));
            Task<List<string>> genres = LoadValue(cached?.Genres,
                forceRefresh => _steamApi.GetGenresForGame(appId, forceRefresh));

            try
            {
                await Task.WhenAll(unlockedCount, totalCount, genres);
            }
            catch (Exception exception)
            {
                Console.WriteLine(exception);
            }

            // One failed call should not hide what the other calls found.
            if (unlockedCount.IsCompletedSuccessfully && totalCount.IsCompletedSuccessfully)
                SetAchievementCounts(unlockedCount.Result, totalCount.Result);

            if (genres.IsCompletedSuccessfully)
                SetGenres(genres.Result);
        }
        finally
        {
            DataLoadLimiter.Release();
        }
    }

    // An expired value is fetched with a forced refresh: the cache would otherwise hand back the expired value
    // and refresh in the background, and this long-lived card would never see the new one.
    private static Task<T> LoadValue<T>(CachedValue<T>? cached, Func<bool, Task<T>> fetch) =>
        cached is { IsFresh: true }
            ? Task.FromResult(cached.Value)
            : fetch(cached is not null);

    private void SetGenres(IReadOnlyList<string> genres)
    {
        if (!genres.SequenceEqual(Genres))
            Genres = genres;
    }

    public void SetAchievementCounts(int unlockedCount, int totalCount)
    {
        if (Game.AchievementCount == unlockedCount && Game.TotalAchievements == totalCount)
            return;

        Game.AchievementCount = unlockedCount;
        Game.TotalAchievements = totalCount;

        OnPropertyChanged(nameof(UnlockedAchievementCount));
        OnPropertyChanged(nameof(TotalAchievementCount));
        OnPropertyChanged(nameof(HasAchievements));
        OnPropertyChanged(nameof(AchievementProgress));
        OnPropertyChanged(nameof(AchievementPercentageText));
        OnPropertyChanged(nameof(AchievementCountText));
        OnPropertyChanged(nameof(StatusDetails));
        OnPropertyChanged(nameof(AchievementSummary));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsInProgress));
        OnPropertyChanged(nameof(IsNotStarted));
        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(Status));
    }
}
