using Microsoft.Extensions.DependencyInjection;
using Nectar.Public.Services;
using Nectar.Public.ViewModels;
using Nectar.Public.ViewModels.Sections;

namespace Nectar.Public;

public static class UiStartupExtensions
{
    public static IServiceCollection AddViewModels(
        this IServiceCollection services)
    {
        services.AddSingleton<NavigationService>();
        services.AddSingleton<FileDialogService>();
        services.AddSingleton<BingoPageRequest>();
        services.AddTransient<MainViewModel>();
        services.AddTransient<HomeViewModel>();
        services.AddTransient<BingoViewModel>();
        services.AddTransient<WordHuntViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<LibraryViewModel>();
        return services;
    }
}