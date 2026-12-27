using System.Globalization;
using Nectar.Domain.Models;

namespace Nectar.Public.ViewModels.Components;

public class AchievementViewModel
{
    private readonly GameAchievement _achievement;

    public AchievementViewModel(GameAchievement achievement, int defaultOrder)
    {
        _achievement = achievement;
        DefaultOrder = defaultOrder;
    }

    public int DefaultOrder { get; }

    public string Name => _achievement.Name;
    public bool IsUnlocked => _achievement.IsUnlocked;
    public DateTimeOffset? UnlockedAt => _achievement.UnlockedAt;
    public double GlobalUnlockPercentage => _achievement.GlobalUnlockPercentage;

    public string Description
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_achievement.Description))
                return _achievement.Description;

            return _achievement.IsHidden ? "Hidden achievement" : "No description";
        }
    }

    public string GlobalUnlockRateText =>
        $"{GlobalUnlockPercentage.ToString("0.0", CultureInfo.InvariantCulture)}% of players";

    public string StatusText => IsUnlocked ? "Unlocked" : "Locked";
    public string StatusDetails => IsUnlocked ? UnlockedAt?.ToString("dd-MM-yyyy") : "Not yet unlocked";
}
