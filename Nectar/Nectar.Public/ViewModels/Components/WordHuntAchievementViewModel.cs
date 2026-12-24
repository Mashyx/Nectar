namespace Nectar.Public.ViewModels.Components;

public sealed class WordHuntAchievementViewModel
{
    public WordHuntAchievementViewModel(string gameTitle, bool isUnplayed, AchievementViewModel achievement)
    {
        GameTitle = gameTitle;
        IsUnplayed = isUnplayed;
        Achievement = achievement;
    }

    public string GameTitle { get; }
    public bool IsUnplayed { get; }
    public AchievementViewModel Achievement { get; }
    public bool IsUnlocked => Achievement.IsUnlocked;
    public DateTimeOffset? UnlockedAt => Achievement.UnlockedAt;
}
