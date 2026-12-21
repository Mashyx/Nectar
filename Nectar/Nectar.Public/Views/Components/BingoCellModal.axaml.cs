using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Nectar.Public.ViewModels;

namespace Nectar.Public.Views.Components;

public partial class BingoCellModal : UserControl
{
    public BingoCellModal()
    {
        InitializeComponent();

        // New search results start at the top, not where the previous list was scrolled to.
        GameList.PropertyChanged += (_, e) =>
        {
            if (e.Property == ItemsControl.ItemsSourceProperty)
                Dispatcher.UIThread.Post(() =>
                {
                    if (GameList.ItemCount > 0)
                        GameList.ScrollIntoView(0);
                });
        };
    }

    // A click on the dimmed area around the panel closes it.
    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender) && DataContext is BingoViewModel viewModel)
        {
            viewModel.CloseCellCommand.Execute(null);
        }
    }
}
