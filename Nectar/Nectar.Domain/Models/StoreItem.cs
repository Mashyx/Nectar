namespace Nectar.Domain.Models;

/// <summary>What the Steam store knows about a game. Empty for games the store no longer lists.</summary>
public class StoreItem
{
    /// <summary>User tags, such as "Souls-like" or "Cozy", most applied first.</summary>
    public List<string> Tags { get; init; } = [];

    public DateTimeOffset? ReleaseDate { get; init; }
    public bool IsComingSoon { get; init; }
    public List<string> Developers { get; init; } = [];
    public List<string> Publishers { get; init; } = [];

    /// <summary>The address of the game's header image, from the store's asset list. Null when the store gives none.</summary>
    public string? HeaderImageUrl { get; init; }
}
