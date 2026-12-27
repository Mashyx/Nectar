using Microsoft.EntityFrameworkCore;

namespace Nectar.Domain.Caching;

public class CacheRepository
{
    private readonly IDbContextFactory<CacheDbContext> _contextFactory;

    public CacheRepository(
        IDbContextFactory<CacheDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<CacheEntry?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory
            .CreateDbContextAsync(cancellationToken);

        return await db.CacheEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(
                entry => entry.Key == key,
                cancellationToken);
    }

    public async Task<List<CacheEntry>> GetManyAsync(
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory
            .CreateDbContextAsync(cancellationToken);

        return await db.CacheEntries
            .AsNoTracking()
            .Where(entry => keys.Contains(entry.Key))
            .ToListAsync(cancellationToken);
    }

    public async Task DeleteByKeyPrefixesAsync(
        IReadOnlyCollection<string> keyPrefixes,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory
            .CreateDbContextAsync(cancellationToken);

        foreach (string keyPrefix in keyPrefixes)
        {
            await db.CacheEntries
                .Where(entry => entry.Key.StartsWith(keyPrefix))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }

    public async Task ExpireByKeyPrefixesAsync(
        IReadOnlyCollection<string> keyPrefixes,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory
            .CreateDbContextAsync(cancellationToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (string keyPrefix in keyPrefixes)
        {
            await db.CacheEntries
                .Where(entry => entry.Key.StartsWith(keyPrefix))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(entry => entry.ExpiresAt, now),
                    cancellationToken);
        }
    }

    public async Task SaveAsync(
        string key,
        string jsonData,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _contextFactory
            .CreateDbContextAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;

        var entry = await db.CacheEntries
            .FirstOrDefaultAsync(
                item => item.Key == key,
                cancellationToken);

        if (entry == null)
        {
            entry = new CacheEntry { Key = key };
            db.CacheEntries.Add(entry);
        }

        entry.JsonData = jsonData;
        entry.CachedAt = now;
        entry.ExpiresAt = now.Add(expiration);

        await db.SaveChangesAsync(cancellationToken);
    }
}