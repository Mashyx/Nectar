using System.Text.Json.Serialization;

namespace Nectar.Services.Bingo.Rules;

/// <summary>The game meets every one of the given rules. Stops at the first one that is not met.</summary>
public class AllOfRule : IBingoRule
{
    public AllOfRule(params IBingoRule[] rules)
    {
        Rules = rules;
    }
    
    [JsonConstructor]
    public AllOfRule(IReadOnlyList<IBingoRule> rules)
    {
        Rules = rules;
    }

    public IReadOnlyList<IBingoRule> Rules { get; }

    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        foreach (IBingoRule rule in Rules)
        {
            if (!await rule.IsCompletedAsync(context, cancellationToken))
                return false;
        }

        return true;
    }
}
