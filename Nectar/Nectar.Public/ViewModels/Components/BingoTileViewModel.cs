using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Nectar.Public.ViewModels.Components;

/// <summary>One cell of a small board preview: done, holding a game, or still empty.</summary>
public sealed partial class BingoTileViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    private Bitmap? _image;

    public uint? AppId { get; init; }
    public bool IsCompleted { get; init; }

    public bool HasImage => Image is not null && !IsCompleted;
    public bool IsEmpty => AppId is null && !IsCompleted;
}
