using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nectar.Domain.Caching;

namespace Nectar.Domain;

public static class DomainStartupExtensions
{
    public static IServiceCollection AddRepositories(
        this IServiceCollection services)
    {
        string appDataFolder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Nectar");

        Directory.CreateDirectory(appDataFolder);

        string databasePath = Path.Combine(
            appDataFolder,
            "steam-cache.db");
        
        services.AddDbContextFactory<CacheDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        services.AddSingleton<CacheRepository>();
        return services;
    }
    
    public static async Task InitializeCacheAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();

        var dbFactory = scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<CacheDbContext>>();

        await using var db = await dbFactory.CreateDbContextAsync(
            cancellationToken);

        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}