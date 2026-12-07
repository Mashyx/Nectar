using CommunityToolkit.Mvvm.ComponentModel;
using Nectar.Domain.Models;

namespace Nectar.Public.ViewModels.Components;

public partial class LibraryTabViewModel : ObservableObject
{
    [ObservableProperty]
    private int _count;

    [ObservableProperty]
    private bool _isActive;

    public LibraryTabViewModel(string title, GameStatus? status)
    {
        Title = title;
        Status = status;
    }

    public string Title { get; }

    /// <summary>The status this tab shows, or null when it shows every game.</summary>
    public GameStatus? Status { get; }
}
