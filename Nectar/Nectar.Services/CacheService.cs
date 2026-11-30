
using System.Collections.Concurrent;
using System.Text.Json;
using Nectar.Domain.Caching;

namespace Nectar.Services;

public class CacheService
{
    private readonly CacheRepository _repository;

    private readonly ConcurrentDictionary<string, SemaphoreSlim>
        _locks = new();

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

            if (!forceRefresh &&
                cachedEntry != null &&
                cachedEntry.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return Deserialize<T>(cachedEntry.JsonData);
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
