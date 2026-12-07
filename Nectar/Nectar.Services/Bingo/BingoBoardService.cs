using Nectar.Domain.Models;

namespace Nectar.Services.Bingo;

public class BingoBoardService
{
    private readonly List<Game> _games = [];

    public IReadOnlyList<Game> Games => _games;

    public event EventHandler? GamesAdded;

    public void AddGames(IEnumerable<Game> games)
    {
        foreach (Game game in games)
        {
            if (_games.All(existingGame => existingGame.AppId != game.AppId))
            {
                _games.Add(game);
            }
        }

        GamesAdded?.Invoke(this, EventArgs.Empty);
    }
}
