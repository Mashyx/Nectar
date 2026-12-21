using Microsoft.Extensions.DependencyInjection;
using Nectar.Services;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Integrations.Steam;

public static class SteamStartupExtensions
{
    public static IServiceCollection AddSteamIntegration(this IServiceCollection services)
    {
        // The Steam account only comes from the settings page; until the user saves one, Nectar has none.
        services.AddSingleton(new SteamSettingsStore());
        services.AddSingleton<CacheService>();
        services.AddSingleton<HttpClient>();
        services.AddSingleton<SteamIconCacheService>();
        services.AddTransient<ISteamApi, SteamApiService>();
        return services;
    }
}
