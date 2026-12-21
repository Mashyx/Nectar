using Avalonia;
using Avalonia.Controls;
using Nectar.Public.ViewModels.Components;

namespace Nectar.Public.Views.Components;

public partial class GameCard : UserControl
{
    private bool _isAttached;

    public GameCard()
    {
        InitializeComponent();
    }

    // The library only realizes the rows in view, so a card that is attached is (nearly) on screen:
    // that is when its artwork is worth loading.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnAttachedToVisualTree(eventArguments);
        _isAttached = true;
        RequestImage();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnDetachedFromVisualTree(eventArguments);
        _isAttached = false;
    }

    protected override void OnDataContextChanged(EventArgs eventArguments)
    {
        base.OnDataContextChanged(eventArguments);
        RequestImage();
    }

    private void RequestImage()
    {
        if (_isAttached && DataContext is GameCardViewModel game)
            _ = game.EnsureImageLoadedAsync();
    }
}
