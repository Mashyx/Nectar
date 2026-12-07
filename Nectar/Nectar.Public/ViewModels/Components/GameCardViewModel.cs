using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Domain.Models;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels.Components;

public partial class GameCardViewModel : ObservableObject
{
    private readonly SteamIconCacheService _iconCacheService;
    private readonly ISteamApi _steamApi;

    [ObservableProperty]
    private Bitmap? _image;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    private string _genre = string.Empty;

    public GameCardViewModel(Game game, SteamIconCacheService iconCacheService, ISteamApi steamApi)
    {
        Game = game;
        _iconCacheService = iconCacheService;
        _steamApi = steamApi;
    }

    public Game Game { get; }

    public string Title => Game.Title;
    public string Platform => "Steam";
    public int PlaytimeInMinutes => Game.PlaytimeInMinutes;
    public int RecentPlaytimeInMinutes => Game.RecentPlaytimeInMinutes;

    public string PlaytimeHours => (PlaytimeInMinutes / 60.0).ToString("0.#", CultureInfo.InvariantCulture);
    public string PlaytimeText => $"{PlaytimeHours} h played";

    public string Details => string.IsNullOrEmpty(Genre) ? PlaytimeText : $"{Genre} · {PlaytimeText}";

    public int UnlockedAchievementCount => Game.AchievementCount;
    public int TotalAchievementCount => Game.TotalAchievements;
    public bool HasAchievements => TotalAchievementCount > 0;

    public double AchievementProgress =>
        HasAchievements ? UnlockedAchievementCount * 100.0 / TotalAchievementCount : 0;

    public string AchievementPercentageText => $"{Math.Floor(AchievementProgress):0}%";
    public string AchievementCountText => $"{UnlockedAchievementCount} / {TotalAchievementCount}";

    public string StatusDetails => HasAchievements ? AchievementCountText : Platform;

    public GameStatus Status
    {
        get
        {
            if (HasAchievements && UnlockedAchievementCount == TotalAchievementCount)
                return GameStatus.PerfectGame;

            return PlaytimeInMinutes > 0 ? GameStatus.InProgress : GameStatus.NotStarted;
        }
    }

    public string StatusText => Status switch
    {
        GameStatus.PerfectGame => "Perfect game",
        GameStatus.InProgress => "In progress",
        _ => "Not started"
    };

    public bool IsPerfectGame => Status == GameStatus.PerfectGame;
    public bool IsInProgress => Status == GameStatus.InProgress;
    public bool IsNotStarted => Status == GameStatus.NotStarted;

    public async Task LoadDetailsAsync()
    {
        try
        {
            Image = await _iconCacheService.GetCardArtworkAsync(Game.AppId);

            SetAchievementCounts(
                await _steamApi.GetUserAchievementsForGame(Game.AppId),
                await _steamApi.GetTotalAchievementsForGame(Game.AppId));

            Genre = await _steamApi.GetGenreForGame(Game.AppId);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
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
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsPerfectGame));
        OnPropertyChanged(nameof(IsInProgress));
        OnPropertyChanged(nameof(IsNotStarted));
        OnPropertyChanged(nameof(Status));
    }
}
