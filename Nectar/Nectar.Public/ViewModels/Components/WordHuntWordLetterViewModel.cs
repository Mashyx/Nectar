namespace Nectar.Public.ViewModels.Components;

public sealed class WordHuntWordLetterViewModel
{
    public WordHuntWordLetterViewModel(char letter, WordHuntAchievementViewModel? sourceAchievement)
    {
        Letter = char.ToUpperInvariant(letter);
        SourceAchievement = sourceAchievement;
    }

    public char Letter { get; }
    public WordHuntAchievementViewModel? SourceAchievement { get; }
    public bool IsObtained => SourceAchievement is not null;
}
