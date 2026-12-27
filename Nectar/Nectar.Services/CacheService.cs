
using System.Collections.Concurrent;
using System.Text.Json;
using Nectar.Domain.Caching;

namespace Nectar.Services;

public class CacheService
{
    private readonly CacheRepository _repository;

    private readonly ConcurrentDictionary<string, SemaphoreSlim>
        _locks = new();

    private readonly ConcurrentDictionary<string, byte>
        _refreshesInProgress = new();

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public CacheService(CacheRepository repository)
    {
        _repository = repository;
    }

    public async Task<T> GetOrFetchAsync<T>(
        string key,
        TimeSpan expiration,
        Func<Task<T>> fetch,
        bool forceRefresh = false,
        bool returnExpiredWhileRefreshing = false,
        CancellationToken cancellationToken = default)
    {
        var semaphore = _locks.GetOrAdd(
            key,
            _ => new SemaphoreSlim(1, 1));

        await semaphore.WaitAsync(cancellationToken);

        try
        {
            var cachedEntry = await _repository.GetAsync(
                key,
                cancellationToken);

            if (!forceRefresh && cachedEntry != null)
            {
                if (cachedEntry.ExpiresAt > DateTimeOffset.UtcNow)
                {
                    return Deserialize<T>(cachedEntry.JsonData);
                }

                if (returnExpiredWhileRefreshing)
                {
                    _ = RefreshInBackgroundAsync(key, expiration, fetch);
                    return Deserialize<T>(cachedEntry.JsonData);
                }
            }


            try
            {
                var freshData = await fetch();

                var json = JsonSerializer.Serialize(
                    freshData,
                    _jsonOptions);

                await _repository.SaveAsync(
                    key,
                    json,
                    expiration,
                    cancellationToken);

                return freshData;
            }
            catch (Exception ex)
            {
                if (cachedEntry != null)
                {
                    return Deserialize<T>(cachedEntry.JsonData);
                }

                throw;
            }
        }
        finally
        {
            semaphore.Release();
        }
    }

    public async Task<T?> GetCachedAsync<T>(
        string key,
        CancellationToken cancellationToken = default)
        where T : class
    {
        CacheEntry? cachedEntry = await _repository.GetAsync(key, cancellationToken);
        return cachedEntry is null ? null : Deserialize<T>(cachedEntry.JsonData);
    }

    /// <summary>
    /// Reads many cached values in one query, expired ones included, without fetching anything.
    /// Keys without a readable cached value are left out of the result.
    /// </summary>
    public async Task<Dictionary<string, CachedValue<T>>> GetManyCachedAsync<T>(
        IEnumerable<string> keys,
        CancellationToken cancellationToken = default)
    {
        List<CacheEntry> entries = await _repository.GetManyAsync(keys.ToList(), cancellationToken);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Dictionary<string, CachedValue<T>> values = new();

        foreach (CacheEntry entry in entries)
        {
            try
            {
                values[entry.Key] = new CachedValue<T>(Deserialize<T>(entry.JsonData), entry.ExpiresAt > now);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                // An unreadable entry counts as missing, so it is fetched again.
            }
        }

        return values;
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        SemaphoreSlim semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);

        try
        {
            string json = JsonSerializer.Serialize(value, _jsonOptions);
            await _repository.SaveAsync(key, json, expiration, cancellationToken);
        }
        finally
        {
            semaphore.Release();
        }
    }

    public Task RemoveByKeyPrefixesAsync(
        IReadOnlyCollection<string> keyPrefixes,
        CancellationToken cancellationToken = default) =>
        _repository.DeleteByKeyPrefixesAsync(keyPrefixes, cancellationToken);

    /// <summary>Marks values as outdated so they are fetched again, but keeps them to show until then.</summary>
    public Task ExpireByKeyPrefixesAsync(
        IReadOnlyCollection<string> keyPrefixes,
        CancellationToken cancellationToken = default) =>
        _repository.ExpireByKeyPrefixesAsync(keyPrefixes, cancellationToken);

    private async Task RefreshInBackgroundAsync<T>(
        string key,
        TimeSpan expiration,
        Func<Task<T>> fetch)
    {
        if (!_refreshesInProgress.TryAdd(key, 0))
            return;

        try
        {
            await GetOrFetchAsync(key, expiration, fetch, forceRefresh: true);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
        finally
        {
            _refreshesInProgress.TryRemove(key, out _);
        }
    }

    private T Deserialize<T>(string json)
    {
        var result = JsonSerializer.Deserialize<T>(
            json,
            _jsonOptions);

        if (result == null)
        {
            throw new InvalidOperationException(
                "Cached data could not be deserialized.");
        }

        return result;
    }
}
