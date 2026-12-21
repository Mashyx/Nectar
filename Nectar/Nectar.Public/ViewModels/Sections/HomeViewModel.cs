using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Services;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class HomeViewModel : ViewModelBase<HomeView>
{
    private const int RecentHuntCount = 3;
    private const int HeroImageDecodeWidth = 1600;
    private const int BingoBoardSize = 5;

    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;
    private readonly NavigationService _navigationService;

    [ObservableProperty]
    private string _welcomeText = "Welcome back";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastPlayedGame))]
    private GameCardViewModel? _lastPlayedGame;

    [ObservableProperty]
    private Bitmap? _lastPlayedGameImage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoGames))]
    private bool _isLoading = true;

    public HomeViewModel(
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        NavigationService navigationService)
    {
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;
        _navigationService = navigationService;

        ActiveBoardTiles = new ObservableCollection<BingoTileViewModel>(CreateSampleBoardTiles([]));

        _ = LoadProfileAsync();
        _ = LoadGamesAsync();
    }

    public bool HasLastPlayedGame => LastPlayedGame is not null;
    public bool HasNoGames => !IsLoading && LastPlayedGame is null;

    public ObservableCollection<GameCardViewModel> RecentHunts { get; } = [];

    // Bingo boards do not exist yet, so the home page previews a sample board.
    public string ActiveBoardTitle => "Buzzingo 2027";
    public ObservableCollection<BingoTileViewModel> ActiveBoardTiles { get; }
    public int CompletedTileCount => ActiveBoardTiles.Count(tile => tile.IsCompleted);
    public string CompletedTileText => $"{CompletedTileCount} / {ActiveBoardTiles.Count}";

    [RelayCommand]
    private void OpenGameDetails(GameCardViewModel game) =>
        _navigationService.OpenPage(new GameDetailsViewModel(game, "Home", _steamApi, _navigationService));

    [RelayCommand]
    private void OpenBingoBoard() => _navigationService.OpenSection(typeof(BingoViewModel));

    private async Task LoadProfileAsync()
    {
        try
        {
            PlayerSummaryModel profile = await _steamApi.GetPlayerProfile();
            WelcomeText = $"Welcome back, {profile.Nickname}";
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    private async Task LoadGamesAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary();

            List<GameCardViewModel> recentGames = games
                .OrderByDescending(game => game.RecentPlaytimeInMinutes)
                .ThenByDescending(game => game.PlaytimeInMinutes)
                .Take(RecentHuntCount + 1)
                .Select(game => new GameCardViewModel(game, _iconCacheService, _steamApi))
                .ToList();

            LastPlayedGame = recentGames.FirstOrDefault();

            foreach (GameCardViewModel game in recentGames.Skip(1))
            {
                RecentHunts.Add(game);
            }

            ActiveBoardTiles.Clear();
            foreach (BingoTileViewModel tile in CreateSampleBoardTiles(recentGames))
            {
                ActiveBoardTiles.Add(tile);
            }

            IsLoading = false;

            List<Task> loadTasks = recentGames.Select(game => game.LoadDetailsAsync()).ToList();
            if (LastPlayedGame is not null)
            {
                loadTasks.Add(LoadLastPlayedGameImageAsync(LastPlayedGame));
            }

            await Task.WhenAll(loadTasks);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            IsLoading = false;
        }
    }

    private async Task LoadLastPlayedGameImageAsync(GameCardViewModel game)
    {
        LastPlayedGameImage = await _iconCacheService.GetHeroArtworkAsync(game.Game.AppId, HeroImageDecodeWidth);
    }

    private static IEnumerable<BingoTileViewModel> CreateSampleBoardTiles(IReadOnlyList<GameCardViewModel> games)
    {
        int[] completedTiles = [0, 6, 8, 16];
        int[] gameTiles = [1, 5, 11, 17, 22];
        int freeSpaceTile = BingoBoardSize * BingoBoardSize / 2;

        for (int index = 0; index < BingoBoardSize * BingoBoardSize; index++)
        {
            int gameTileIndex = Array.IndexOf(gameTiles, index);

            yield return new BingoTileViewModel
            {
                IsCompleted = completedTiles.Contains(index),
                IsFreeSpace = index == freeSpaceTile,
                Game = gameTileIndex >= 0 && games.Count > 0 ? games[gameTileIndex % games.Count] : null
            };
        }
    }
}
