using Avalonia.Controls;
using Nectar.Public.ViewModels;

namespace Nectar.Public.Views;

public partial class LibraryView : UserControl
{
    private const double MinimumCardWidth = 220;
    private const double CardSpacing = 16;

    public LibraryView()
    {
        InitializeComponent();
        GameScrollViewer.SizeChanged += (_, eventArguments) => UpdateColumnCount(eventArguments.NewSize.Width);
    }

    private void UpdateColumnCount(double availableWidth)
    {
        if (DataContext is LibraryViewModel viewModel)
        {
            viewModel.ColumnCount = Math.Max(1, (int)(availableWidth / (MinimumCardWidth + CardSpacing)));
        }
    }
}
