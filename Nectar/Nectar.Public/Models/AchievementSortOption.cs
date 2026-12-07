namespace Nectar.Public.Models;

public enum AchievementSortOrder
{
    Default,
    RarestFirst,
    MostCommonFirst,
    RecentlyUnlocked
}

public record AchievementSortOption(string Title, AchievementSortOrder Order);
