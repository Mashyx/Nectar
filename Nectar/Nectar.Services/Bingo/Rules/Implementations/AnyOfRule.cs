using System.Text.Json.Serialization;

namespace Nectar.Services.Bingo.Rules;

/// <summary>The game meets at least one of the given rules. Stops at the first one that is met.</summary>
public class AnyOfRule : IBingoRule
{
    public AnyOfRule(params IBingoRule[] rules)
    {
        Rules = rules;
    }
    
    [JsonConstructor]
    public AnyOfRule(IReadOnlyList<IBingoRule> rules)
    {
        Rules = rules;
    }

    public IReadOnlyList<IBingoRule> Rules { get; }

    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        foreach (IBingoRule rule in Rules)
        {
            if (await rule.IsCompletedAsync(context, cancellationToken))
                return true;
        }

        return false;
    }
}
