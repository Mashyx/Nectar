using Avalonia;
using Avalonia.Controls;
using Nectar.Public.ViewModels;

namespace Nectar.Public.Views;

public partial class LibraryView : UserControl
{
    private const double MinimumCardWidth = 220;
    private const double CardSpacing = 16;

    private bool _isAttached;
    private LibraryViewModel? _shownViewModel;

    public LibraryView()
    {
        InitializeComponent();
        GameScrollViewer.SizeChanged += (_, eventArguments) => UpdateColumnCount(eventArguments.NewSize.Width);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnAttachedToVisualTree(eventArguments);
        _isAttached = true;
        NotifyShown();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnDetachedFromVisualTree(eventArguments);
        _isAttached = false;
        _shownViewModel = null;
    }

    protected override void OnDataContextChanged(EventArgs eventArguments)
    {
        base.OnDataContextChanged(eventArguments);
        NotifyShown();
    }

    // The view model outlives this view, so every time the page is shown it is told to bring its data up to date.
    private void NotifyShown()
    {
        if (!_isAttached || DataContext is not LibraryViewModel viewModel || viewModel == _shownViewModel)
            return;

        _shownViewModel = viewModel;
        viewModel.Reload();
    }

    private void UpdateColumnCount(double availableWidth)
    {
        if (DataContext is LibraryViewModel viewModel)
        {
            viewModel.ColumnCount = Math.Max(1, (int)(availableWidth / (MinimumCardWidth + CardSpacing)));
        }
    }
}
