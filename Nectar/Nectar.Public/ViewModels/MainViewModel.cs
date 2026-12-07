using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.Views;
using Nectar.Services.Bingo;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class MainViewModel : ViewModelBase<MainWindow>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;

    private readonly NavigationItem _homeNavigationItem;
    private readonly NavigationItem _libraryNavigationItem;
    private readonly NavigationItem _bingoBoardNavigationItem;
    private NavigationItem? _activeNavigationItem;

    [ObservableProperty]
    private object? _currentPage;

    [ObservableProperty]
    private string _profileName = "Steam";

    [ObservableProperty]
    private Bitmap? _profileAvatar;

    public IReadOnlyList<NavigationItem> MainNavigationItems { get; }
    public NavigationItem SettingsNavigationItem { get; }

    public MainViewModel(
        IServiceProvider serviceProvider,
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        BingoBoardService bingoBoardService)
    {
        _serviceProvider = serviceProvider;
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;

        _homeNavigationItem = new NavigationItem
        {
            Title = "Home",
            Icon = AppIcons.Home,
            TargetPageType = typeof(HomeViewModel)
        };
        _libraryNavigationItem = new NavigationItem
        {
            Title = "Library",
            Icon = AppIcons.Library,
            TargetPageType = typeof(LibraryViewModel)
        };
        _bingoBoardNavigationItem = new NavigationItem
        {
            Title = "Bingo board",
            Icon = AppIcons.BingoBoard,
            TargetPageType = typeof(BingoViewModel)
        };
        SettingsNavigationItem = new NavigationItem
        {
            Title = "Settings",
            Icon = AppIcons.Settings,
            TargetPageType = typeof(SettingsViewModel)
        };

        MainNavigationItems = [_homeNavigationItem, _libraryNavigationItem, _bingoBoardNavigationItem];

        bingoBoardService.GamesAdded += (_, _) => Navigate(_bingoBoardNavigationItem);

        Navigate(_homeNavigationItem);
        _ = LoadProfileAsync();
        _ = LoadLibraryCountAsync();
    }

    [RelayCommand]
    private void Navigate(NavigationItem navigationItem)
    {
        if (_activeNavigationItem is not null)
        {
            _activeNavigationItem.IsActive = false;
        }

        navigationItem.IsActive = true;
        _activeNavigationItem = navigationItem;
        CurrentPage = _serviceProvider.GetRequiredService(navigationItem.TargetPageType);
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary(forceRefresh: true);
            _libraryNavigationItem.Count = games.Count;

            if (_activeNavigationItem is not null)
            {
                Navigate(_activeNavigationItem);
            }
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
            ProfileName = profile.Nickname;
            ProfileAvatar = await _iconCacheService.GetAvatarAsync(profile.AvatarMediumUrl);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    private async Task LoadLibraryCountAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary();
            _libraryNavigationItem.Count = games.Count;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }
}
