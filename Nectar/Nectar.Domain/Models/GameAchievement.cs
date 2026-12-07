namespace Nectar.Domain.Models;

public class GameAchievement
{
    public string ApiName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsHidden { get; init; }
    public bool IsUnlocked { get; init; }
    public DateTimeOffset? UnlockedAt { get; init; }
    public double GlobalUnlockPercentage { get; init; }
}
