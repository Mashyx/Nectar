namespace Nectar.Services.Bingo.Rules;

/// <summary>Every game counts, for free spaces such as "a game of your choosing".</summary>
public class AlwaysRule : IBingoRule
{
    public Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}
