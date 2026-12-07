using Avalonia;
using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nectar.Domain;
using Nectar.Integrations.Steam;
using Nectar.Public;
using Nectar.Public.ViewModels;
using Nectar.Public.Views;
using Nectar.Services.Bingo;

namespace Nectar.Application;

public sealed class Program
{
    private static IServiceProvider? _services;

    [STAThread]
    public static async Task Main(string[] args)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        ServiceCollection services = new();
        services.AddRepositories();
        services.AddSteamIntegration(configuration.GetSection("SteamSettings").Bind);
        services.AddSingleton<BingoBoardService>();
        services.AddViewModels();

        _services = services.BuildServiceProvider();

        await _services.InitializeCacheAsync();
        
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>(() => new App(_services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
