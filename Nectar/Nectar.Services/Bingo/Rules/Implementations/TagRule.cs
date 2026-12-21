using System.Text.Json.Serialization;
using Nectar.Domain.Models;

namespace Nectar.Services.Bingo.Rules;

/// <summary>The game has at least one of the given store tags, such as "Souls-like" or "Cozy".</summary>
public class TagRule : IBingoRule
{
    public TagRule(params string[] tags)
    {
        Tags = tags;
    }
    
    [JsonConstructor]
    public TagRule(IReadOnlyList<string> tags)
    {
        Tags = tags;
    }

    public IReadOnlyList<string> Tags { get; }

    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        StoreItem item = await context.SteamApi.GetStoreItem(context.Game.AppId);
        return item.Tags.Any(gameTag => Tags.Contains(gameTag, StringComparer.OrdinalIgnoreCase));
    }
}
