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

    public string Title => Game.Title;
    public string Platform => "Steam";
    public int PlaytimeInMinutes => Game.PlaytimeInMinutes;
    public int RecentPlaytimeInMinutes => Game.RecentPlaytimeInMinutes;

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

    public async Task LoadDetailsAsync()
    {
        try
        {
            Image = await _iconCacheService.GetCardArtworkAsync(Game.AppId);

            SetAchievementCounts(
                await _steamApi.GetUserAchievementsForGame(Game.AppId),
                await _steamApi.GetTotalAchievementsForGame(Game.AppId));

            Genres = await _steamApi.GetGenresForGame(Game.AppId);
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
        OnPropertyChanged(nameof(AchievementSummary));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsInProgress));
        OnPropertyChanged(nameof(IsNotStarted));
        OnPropertyChanged(nameof(Status));
    }
}
