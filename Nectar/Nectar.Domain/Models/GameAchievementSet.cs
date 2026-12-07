namespace Nectar.Domain.Models;

public class GameAchievementSet
{
    public DateTimeOffset SyncedAt { get; init; }
    public List<GameAchievement> Achievements { get; init; } = [];
}
