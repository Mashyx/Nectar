using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Integrations.Steam;
using Nectar.Public.Views;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.ViewModels;

public partial class SettingsViewModel : ViewModelBase<SettingsView>
{
    private readonly SteamSettingsStore _settingsStore;
    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _apiKey;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _profileText;

    [ObservableProperty]
    private bool _isApiKeyVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected))]
    private string? _connectedProfileName;

    [ObservableProperty]
    private Bitmap? _connectedAvatar;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrorText))]
    private string? _errorText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuccessText))]
    private string? _successText;

    public SettingsViewModel(
        SteamSettingsStore settingsStore,
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService)
    {
        _settingsStore = settingsStore;
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;

        _apiKey = settingsStore.Current.ApiKey;
        _profileText = settingsStore.Current.UserId == 0
            ? string.Empty
            : settingsStore.Current.UserId.ToString(CultureInfo.InvariantCulture);

        if (settingsStore.HasAccount)
        {
            _ = LoadConnectedProfileAsync(settingsStore.Current.ApiKey, settingsStore.Current.UserId);
        }
    }

    public bool IsConnected => ConnectedProfileName is not null;
    public bool HasErrorText => !string.IsNullOrEmpty(ErrorText);
    public bool HasSuccessText => !string.IsNullOrEmpty(SuccessText);

    public string ApiKeyVisibilityText => IsApiKeyVisible ? "Hide" : "Show";

    partial void OnIsApiKeyVisibleChanged(bool value) => OnPropertyChanged(nameof(ApiKeyVisibilityText));

    [RelayCommand]
    private void ToggleApiKeyVisibility() => IsApiKeyVisible = !IsApiKeyVisible;

    private bool CanSave() => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ProfileText);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        ErrorText = null;
        SuccessText = null;

        string apiKey = ApiKey.Trim();

        try
        {
            ulong? steamId = await _steamApi.ResolveSteamId(apiKey, ProfileText);
            if (steamId is null)
            {
                ErrorText = "Steam could not find this profile. Paste the link to your profile or your SteamID64.";
                return;
            }

            PlayerSummaryModel? profile = await _steamApi.FindPlayerProfile(apiKey, steamId.Value);
            if (profile is null)
            {
                ErrorText = "Steam could not find this profile. Paste the link to your profile or your SteamID64.";
                return;
            }

            // The cache is cleared before saving, so pages that reload on save never show the previous account.
            if (steamId.Value != _settingsStore.Current.UserId)
            {
                await _steamApi.ClearAccountCache();
            }

            await _settingsStore.SaveAsync(apiKey, steamId.Value);

            ApiKey = apiKey;
            ProfileText = steamId.Value.ToString(CultureInfo.InvariantCulture);
            await ShowConnectedProfileAsync(profile);
            SuccessText = "Saved. Nectar now uses this Steam account.";
        }
        catch (HttpRequestException)
        {
            ErrorText = "Steam did not accept this API key. Check that you copied the whole key.";
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            ErrorText = "Could not reach Steam. Check your internet connection and try again.";
        }
    }

    private async Task LoadConnectedProfileAsync(string apiKey, ulong userId)
    {
        try
        {
            PlayerSummaryModel? profile = await _steamApi.FindPlayerProfile(apiKey, userId);
            if (profile is not null)
            {
                await ShowConnectedProfileAsync(profile);
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            ErrorText = "The saved Steam account could not be checked. Save it again to retry.";
        }
    }

    private async Task ShowConnectedProfileAsync(PlayerSummaryModel profile)
    {
        ConnectedProfileName = profile.Nickname;
        ConnectedAvatar = await _iconCacheService.GetAvatarAsync(profile.AvatarMediumUrl);
    }
}
