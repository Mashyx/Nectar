using Avalonia;
using System;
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

    // Main must stay synchronous: an async Main loses [STAThread] and continues after its first await on a
    // thread-pool thread, and Avalonia then runs without COM, which the clipboard and file dialogs need on Windows.
    [STAThread]
    public static void Main(string[] args)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        ServiceCollection services = new();
        services.AddRepositories();
        services.AddSteamIntegration(configuration.GetSection("SteamSettings").Bind);
        services.AddBingoRules();
        services.AddViewModels();

        _services = services.BuildServiceProvider();

        // Nothing runs on a UI thread yet, so waiting here cannot deadlock.
        _services.InitializeCacheAsync().GetAwaiter().GetResult();
        
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>(() => new App(_services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
