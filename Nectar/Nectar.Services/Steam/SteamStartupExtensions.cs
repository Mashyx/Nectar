using Microsoft.Extensions.DependencyInjection;
using Nectar.Services;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Integrations.Steam;

public static class SteamStartupExtensions
{
    public static IServiceCollection AddSteamIntegration(
        this IServiceCollection services,
        Action<SteamSettings> configureDefaultSettings)
    {
        // Values from appsettings.json are only used until the user saves an account on the settings page.
        SteamSettings defaultSettings = new();
        configureDefaultSettings(defaultSettings);

        services.AddSingleton(new SteamSettingsStore(defaultSettings));
        services.AddSingleton<CacheService>();
        services.AddSingleton<HttpClient>();
        services.AddSingleton<SteamIconCacheService>();
        services.AddTransient<ISteamApi, SteamApiService>();
        return services;
    }
}
