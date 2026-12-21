using Nectar.Domain.Models;

namespace Nectar.Services.Bingo.Rules;

/// <summary>
/// The game was started before the bingo but not finished. Steam only proves this through achievements: at least one,
/// but not all of them, was unlocked before the board started. Games without achievements do not count.
/// </summary>
public class StartedButUnfinishedRule : IBingoRule
{
    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        // A game that was never played has no unlocked achievements; this skips a request for most of a library.
        // Playtime is only known for games taken from the library, which is when the context carries it.
        if (context.Game.PlaytimeInMinutes == 0 && context.Library is not null)
            return false;

        GameAchievementSet achievementSet = await context.SteamApi.GetGameAchievements(context.Game.AppId);
        List<GameAchievement> achievements = achievementSet.Achievements;

        if (achievements.Count == 0)
            return false;

        int unlockedBeforeBingo = achievements.Count(achievement =>
            achievement.IsUnlocked && achievement.UnlockedAt < context.BingoStartedAt);

        return unlockedBeforeBingo > 0 && unlockedBeforeBingo < achievements.Count;
    }
}
