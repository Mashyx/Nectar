using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Services;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Bingo.Boards;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class HomeViewModel : ViewModelBase<HomeView>
{
    private const int RecentHuntCount = 3;
    private const int HeroImageDecodeWidth = 1600;
    private const int NewBoardSize = 5;

    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;
    private readonly NavigationService _navigationService;
    private readonly BingoBoardService _boardService;
    private readonly BingoPageRequest _bingoPageRequest;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveBoard))]
    private BingoBoardCardViewModel? _activeBoard;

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
        NavigationService navigationService,
        BingoBoardService boardService,
        BingoPageRequest bingoPageRequest)
    {
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;
        _navigationService = navigationService;
        _boardService = boardService;
        _bingoPageRequest = bingoPageRequest;

        _ = LoadProfileAsync();
        _ = LoadGamesAsync();
        _ = LoadBingoBoardsAsync();
    }

    public bool HasLastPlayedGame => LastPlayedGame is not null;
    public bool HasNoGames => !IsLoading && LastPlayedGame is null;

    public ObservableCollection<GameCardViewModel> RecentHunts { get; } = [];

    // The board opened last; all boards are listed on the bingo page.
    public bool HasActiveBoard => ActiveBoard is not null;

    [RelayCommand]
    private void OpenGameDetails(GameCardViewModel game) =>
        _navigationService.OpenPage(new GameDetailsViewModel(game, "Home", _steamApi, _navigationService));

    [RelayCommand]
    private void OpenBingoBoard(BingoBoardCardViewModel board)
    {
        _bingoPageRequest.OpenBoard(board.Save.Template.Id);
        _navigationService.OpenSection(typeof(BingoViewModel));
    }

    [RelayCommand]
    private void CreateBingoBoard()
    {
        _bingoPageRequest.CreateBoard(NewBoardSize);
        _navigationService.OpenSection(typeof(BingoViewModel));
    }

    private async Task LoadBingoBoardsAsync()
    {
        try
        {
            IReadOnlyList<BingoSave> saves = await _boardService.LoadSavesAsync();
            Guid? activeId = await _boardService.GetActiveBoardIdAsync();
            BingoSave? lastOpened = saves.FirstOrDefault(save => save.Template.Id == activeId);

            if (lastOpened is null)
                return;

            ActiveBoard = new BingoBoardCardViewModel(lastOpened, OpenBingoBoardCommand);
            await ActiveBoard.LoadImagesAsync(_iconCacheService);
        }
        catch (InvalidOperationException)
        {
            // No Steam account is connected, so there are no boards to show.
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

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
                .OrderByDescending(game => game.LastPlayedAt ?? DateTimeOffset.MinValue)
                .ThenByDescending(game => game.PlaytimeInMinutes)
                .Take(RecentHuntCount + 1)
                .Select(game => new GameCardViewModel(game, _iconCacheService, _steamApi))
                .ToList();

            LastPlayedGame = recentGames.FirstOrDefault();

            foreach (GameCardViewModel game in recentGames.Skip(1))
            {
                RecentHunts.Add(game);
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
}
