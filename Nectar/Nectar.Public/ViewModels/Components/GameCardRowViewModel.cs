namespace Nectar.Public.ViewModels.Components;

public class GameCardRowViewModel
{
    public GameCardRowViewModel(IReadOnlyList<GameCardViewModel> games)
    {
        Games = games;
    }

    public IReadOnlyList<GameCardViewModel> Games { get; }
}
