namespace Nectar.Services;

/// <summary>A value read from the cache, and whether it is still within its expiration.</summary>
public sealed record CachedValue<T>(T Value, bool IsFresh);
