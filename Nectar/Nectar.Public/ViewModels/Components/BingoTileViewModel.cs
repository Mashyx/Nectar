namespace Nectar.Public.ViewModels.Components;

public sealed class BingoTileViewModel
{
    public GameCardViewModel? Game { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsFreeSpace { get; init; }

    public bool HasGame => Game is not null && !IsCompleted && !IsFreeSpace;
    public bool IsEmpty => Game is null && !IsCompleted && !IsFreeSpace;
}
