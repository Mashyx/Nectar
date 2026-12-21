using Avalonia.Media.Imaging;

namespace Nectar.Domain.Models;

public class Game
{
    public string Title { get; init; }
    public uint AppId { get; init; }
    public string IconHash { get; init; }
    public Bitmap Icon { get; set; }
    public int PlaytimeInMinutes { get; init; }
    public int RecentPlaytimeInMinutes { get; init; }

    /// <summary>When the game was last started, from Steam; null when never played.</summary>
    public DateTimeOffset? LastPlayedAt { get; init; }
    public int AchievementCount { get; set; }
    public int TotalAchievements { get; set; }
}
