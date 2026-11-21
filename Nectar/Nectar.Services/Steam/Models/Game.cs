using Avalonia.Media.Imaging;
using Nectar.Services.Misc;
using Steam.Models.SteamCommunity;

namespace Nectar.Public.Models;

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