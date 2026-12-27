namespace Nectar.Public.ViewModels.Components;

public sealed class WordHuntAchievementViewModel
{
    public WordHuntAchievementViewModel(string gameTitle, bool isPlayed, AchievementViewModel achievement)
    {
        GameTitle = gameTitle;
        IsPlayed = isPlayed;
        Achievement = achievement;
    }

    public string GameTitle { get; }
    public bool IsPlayed { get; }
    public AchievementViewModel Achievement { get; }
    public bool IsUnlocked => Achievement.IsUnlocked;
    public DateTimeOffset? UnlockedAt => Achievement.UnlockedAt;
}
