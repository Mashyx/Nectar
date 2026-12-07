using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Nectar.Public.Models;

public partial class NavigationItem : ObservableObject
{
    public required string Title { get; init; }
    public required Geometry Icon { get; init; }
    public required Type TargetPageType { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCount))]
    private int? _count;

    [ObservableProperty]
    private bool _isActive;

    public bool HasCount => Count.HasValue;
}
