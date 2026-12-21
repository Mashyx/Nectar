using Nectar.Domain.Models;
using Nectar.Services.Steam.API;

namespace Nectar.Services.Bingo.Rules;

/// <param name="Library">
/// The player's library when the caller already has it, such as while many games are checked at once;
/// rules that need it load it themselves otherwise.
/// </param>
public sealed record BingoRuleContext(
    Game Game,
    DateTimeOffset BingoStartedAt,
    ISteamApi SteamApi,
    string? PlayerName = null,
    IReadOnlyList<Game>? Library = null)
{
    public async Task<IReadOnlyList<Game>> GetLibraryAsync() => Library ?? await SteamApi.GetUserLibrary();
}
