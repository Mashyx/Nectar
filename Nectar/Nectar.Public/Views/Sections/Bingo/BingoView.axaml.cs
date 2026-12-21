using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Nectar.Public.Views;

public partial class BingoView : UserControl
{
    public BingoView()
    {
        InitializeComponent();

        // Importing from the flyout closes it, like a menu would. It closes after the click is handled: closing it
        // at once takes the button out of the window, which clears its command before the button can run it.
        ImportFlyoutContent.AddHandler(
            Button.ClickEvent,
            (_, _) => Dispatcher.UIThread.Post(() => ImportButton.Flyout?.Hide()),
            RoutingStrategies.Bubble);
    }
}
