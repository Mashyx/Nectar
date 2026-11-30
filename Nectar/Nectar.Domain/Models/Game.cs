using Avalonia.Media.Imaging;

namespace Nectar.Domain.Models;

public class Game
{
    public string Title { get; init; }
    public string Playtime { get; init; }
    public uint AppId { get; init; }
    public string IconHash { get; init; }
    public Bitmap Icon { get; set; }
    public int AchievementCount { get; set; }
    public int TotalAchievements { get; set; }
}