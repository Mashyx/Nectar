using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class LibraryViewModel : ViewModelBase<LibraryView>
{
    private ISteamApi _steamApi;
    private SteamIconCacheService _iconService;

    [ObservableProperty] private IList<GameCardViewModel> _games = [];
    

    public LibraryViewModel(ISteamApi steamApi, SteamIconCacheService iconService) : base()
    {
        _steamApi = steamApi;
        _iconService = iconService;

        _ = LoadDataAsync();
    }
    
    private async Task LoadDataAsync()
    {
        List<Game> games = await _steamApi.GetUserLibrary();
        Games = games.Select(game => new GameCardViewModel(game, _iconService, _steamApi)).ToList();
    }
}