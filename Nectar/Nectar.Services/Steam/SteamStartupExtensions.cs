using Microsoft.Extensions.DependencyInjection;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Integrations.Steam;

public static class SteamStartupExtensions
{
    public static IServiceCollection AddSteamIntegration(
        this IServiceCollection services, 
        Action<SteamSettings> configureOptions)
    {
        
        services.Configure<SteamSettings>(configureOptions);

        services.AddSingleton<HttpClient>();
        services.AddSingleton<SteamIconCacheService>();
        services.AddTransient<ISteamApi, SteamApiService>();
        return services;
    }
}