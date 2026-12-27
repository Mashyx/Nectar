using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Nectar.Domain.Models;
using Nectar.Integrations.Steam;
using Nectar.Public.Models;
using Nectar.Public.Views;
using Nectar.Public.Services;
using Nectar.Public.ViewModels.Sections;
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
    private readonly NavigationItem _wordHuntNavigationItem;
    private readonly Stack<object> _previousPages = new();
    private NavigationItem? _activeNavigationItem;

    [ObservableProperty]
    private object? _currentPage;

    [ObservableProperty]
    private string _profileName = "Not connected";

    // Until a Steam account is saved on the settings page, every other page is closed and Steam is never asked.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NavigateCommand), nameof(SyncCommand))]
    private bool _hasAccount;

    [ObservableProperty]
    private Bitmap? _profileAvatar;

    public IReadOnlyList<NavigationItem> MainNavigationItems { get; }
    public IReadOnlyList<NavigationItem> BingoNavigationItems { get; }
    public NavigationItem SettingsNavigationItem { get; }

    public MainViewModel(
        IServiceProvider serviceProvider,
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        NavigationService navigationService,
        SteamSettingsStore settingsStore)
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
        _wordHuntNavigationItem = new NavigationItem
        {
            Title = "Word Hunt",
            Icon = AppIcons.Search,
            TargetPageType = typeof(WordHuntViewModel)
        };
        SettingsNavigationItem = new NavigationItem
        {
            Title = "Settings",
            Icon = AppIcons.Settings,
            TargetPageType = typeof(SettingsViewModel)
        };

        MainNavigationItems = [_homeNavigationItem, _libraryNavigationItem, _bingoBoardNavigationItem, _wordHuntNavigationItem];

        navigationService.PageOpened += (_, page) => OpenPage(page);
        navigationService.SectionRequested += (_, pageType) => OpenSection(pageType);
        navigationService.BackRequested += (_, _) => GoBack();

        settingsStore.Changed += (_, _) =>
        {
            HasAccount = settingsStore.HasAccount;
            if (HasAccount)
            {
                LoadAccountData();
            }
            else
            {
                ForgetAccountData();
            }
        };

        HasAccount = settingsStore.HasAccount;
        if (HasAccount)
        {
            Navigate(_homeNavigationItem);
            LoadAccountData();
        }
        else
        {
            Navigate(SettingsNavigationItem);
        }
    }

    private bool CanNavigate(NavigationItem? navigationItem) =>
        HasAccount || navigationItem == SettingsNavigationItem;

    // The account was removed on the settings page, which stays open; the rest of the app is closed again.
    private void ForgetAccountData()
    {
        ProfileName = "Not connected";
        ProfileAvatar = null;
        _libraryNavigationItem.Count = null;
        _previousPages.Clear();

        if (_activeNavigationItem != SettingsNavigationItem)
        {
            Navigate(SettingsNavigationItem);
        }
    }

    private void LoadAccountData()
    {
        _ = LoadProfileAsync();
        _ = LoadLibraryCountAsync();
    }

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private void Navigate(NavigationItem navigationItem)
    {
        if (!CanNavigate(navigationItem))
            return;

        if (_activeNavigationItem is not null)
        {
            _activeNavigationItem.IsActive = false;
        }

        _previousPages.Clear();
        navigationItem.IsActive = true;
        _activeNavigationItem = navigationItem;
        CurrentPage = _serviceProvider.GetRequiredService(navigationItem.TargetPageType);
    }

    private void OpenSection(Type pageType)
    {
        NavigationItem? navigationItem = MainNavigationItems
            .Append(SettingsNavigationItem)
            .FirstOrDefault(item => item.TargetPageType == pageType);

        if (navigationItem is not null)
        {
            Navigate(navigationItem);
        }
    }

    private void OpenPage(object page)
    {
        if (CurrentPage is not null)
        {
            _previousPages.Push(CurrentPage);
        }

        CurrentPage = page;
    }

    private void GoBack()
    {
        if (_previousPages.TryPop(out object? previousPage))
        {
            CurrentPage = previousPage;
        }
    }

    [RelayCommand(CanExecute = nameof(HasAccount))]
    private async Task SyncAsync()
    {
        try
        {
            List<Game> games = await _steamApi.GetUserLibrary(forceRefresh: true);
            _libraryNavigationItem.Count = games.Count;

            // The pages fetch the achievements again as they load them.
            await _steamApi.ExpireAchievementCache();

            if (_activeNavigationItem is not null)
            {
                object? shownPage = CurrentPage;
                Navigate(_activeNavigationItem);

                // The library page is kept for the whole session; when it is already showing, nothing else reloads it.
                if (CurrentPage == shownPage && CurrentPage is LibraryViewModel library)
                {
                    library.Reload();
                }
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
