using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Public.Views;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class HomeViewModel : ViewModelBase<HomeView>
{
    private ISteamApi _steamApi;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GetWelcomeMessage))]
    private string _userName = "";

    public string GetWelcomeMessage => UserName == "" ? "Welcome!" : $"Welcome {UserName}";
    

    public HomeViewModel(ISteamApi steamApi) : base()
    {
        _steamApi = steamApi;


        _ = LoadDataAsync();
    }
    
    



    private async Task LoadDataAsync()
    {
        PlayerSummaryModel user = await _steamApi.GetPlayerProfile();
        UserName = user.Nickname;
    }
}