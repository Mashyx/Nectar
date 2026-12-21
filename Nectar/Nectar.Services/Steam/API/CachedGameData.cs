namespace Nectar.Services.Steam.API;

/// <summary>What the cache holds for one game; a value is null when nothing is cached for it.</summary>
public sealed record CachedGameData(
    CachedValue<int>? UnlockedAchievements,
    CachedValue<int>? TotalAchievements,
    CachedValue<List<string>>? Genres)
{
    /// <summary>True when every value is cached and none has expired, so nothing needs to be fetched.</summary>
    public bool IsFresh =>
        UnlockedAchievements is { IsFresh: true } &&
        TotalAchievements is { IsFresh: true } &&
        Genres is { IsFresh: true };
}
