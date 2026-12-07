using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    private bool _isSelected;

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
    public string Platform => Game.Platform;
    public int PlaytimeInMinutes => Game.PlaytimeInMinutes;
    public int RecentPlaytimeInMinutes => Game.RecentPlaytimeInMinutes;

    public string PlaytimeText =>
        $"{(PlaytimeInMinutes / 60.0).ToString("0.#", CultureInfo.InvariantCulture)} h played";

    public string Details => string.IsNullOrEmpty(Genre) ? PlaytimeText : $"{Genre} · {PlaytimeText}";

    public bool HasAchievements => Game.TotalAchievements > 0;

    public double AchievementProgress =>
        HasAchievements ? Game.AchievementCount * 100.0 / Game.TotalAchievements : 0;

    public string AchievementPercentageText => $"{Math.Floor(AchievementProgress):0}%";

    public string StatusDetails =>
        HasAchievements ? $"{Game.AchievementCount}/{Game.TotalAchievements}" : Platform;

    public GameStatus Status
    {
        get
        {
            if (HasAchievements && Game.AchievementCount == Game.TotalAchievements)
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

    [RelayCommand]
    private void ToggleSelection() => IsSelected = !IsSelected;

    public async Task LoadDetailsAsync()
    {
        try
        {
            Image = await _iconCacheService.GetCardArtworkAsync(Game.AppId);

            Game.AchievementCount = await _steamApi.GetUserAchievementsForGame(Game.AppId);
            Game.TotalAchievements = await _steamApi.GetTotalAchievementsForGame(Game.AppId);
            NotifyAchievementPropertiesChanged();

            Genre = await _steamApi.GetGenreForGame(Game.AppId);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    private void NotifyAchievementPropertiesChanged()
    {
        OnPropertyChanged(nameof(HasAchievements));
        OnPropertyChanged(nameof(AchievementProgress));
        OnPropertyChanged(nameof(AchievementPercentageText));
        OnPropertyChanged(nameof(StatusDetails));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsInProgress));
        OnPropertyChanged(nameof(IsNotStarted));
        OnPropertyChanged(nameof(Status));
    }
}
