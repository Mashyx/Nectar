using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Nectar.Public.ViewModels.Components;

public partial class GameCardRowViewModel : ObservableObject
{
    [ObservableProperty]
    private int _columnCount;

    public GameCardRowViewModel(IReadOnlyList<GameCardViewModel> games, int columnCount)
    {
        Games = new ObservableCollection<GameCardViewModel>(games);
        ColumnCount = columnCount;
    }

    public ObservableCollection<GameCardViewModel> Games { get; }

    /// <summary>Puts the given games in this row, replacing only the spots whose game changed.</summary>
    public void Update(IReadOnlyList<GameCardViewModel> games, int columnCount)
    {
        ColumnCount = columnCount;

        for (int index = 0; index < games.Count; index++)
        {
            if (index >= Games.Count)
                Games.Add(games[index]);
            else if (!ReferenceEquals(Games[index], games[index]))
                Games[index] = games[index];
        }

        while (Games.Count > games.Count)
        {
            Games.RemoveAt(Games.Count - 1);
        }
    }
}
