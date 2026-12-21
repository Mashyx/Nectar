namespace Nectar.Services.Bingo.Rules;

/// <summary>
/// Nectar rolls a game for the cell, and the player can roll again. Every game meets the rule itself;
/// the roll only decides which game goes on the cell.
/// </summary>
public class RandomGameRule : IBingoRule
{
    public Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}
