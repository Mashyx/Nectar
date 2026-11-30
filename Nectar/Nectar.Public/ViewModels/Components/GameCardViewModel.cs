using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels.Components;

public partial class GameCardViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _playtime = "";
    
    [ObservableProperty]
    private string _completionNumbers = "";

    [ObservableProperty] private Bitmap _image;

    [ObservableProperty]
    private bool _isSelected;

    private SteamIconCacheService _iconService;
    private ISteamApi _steamApi;
    private Game _game;

    public GameCardViewModel(Game game, SteamIconCacheService iconCacheService, ISteamApi steamApi)
    {
        Title = game.Title;
        Playtime = $"Time Played: {game.Playtime}";
        CompletionNumbers = $"Achievements: {game.AchievementCount}/{game.TotalAchievements}";

        _game = game;
        _iconService = iconCacheService;
        _steamApi = steamApi;
        _ =  LoadData();
    }

    private async Task LoadData()
    {
        try
        {
            Image = await _iconService.GetCardArtworkAsync(_game.AppId);
            CompletionNumbers = $"{await _steamApi.GetUserAchievementsForGame(_game.AppId)}/{await _steamApi.GetTotalAchievementsForGame(_game.AppId)}";
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }
}


