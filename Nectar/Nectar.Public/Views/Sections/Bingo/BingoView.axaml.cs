using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Nectar.Public.ViewModels;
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

        DataContextChanged += (_, _) =>
        {
            if (DataContext is BingoViewModel viewModel)
                viewModel.RenderBoardImage = RenderBoardWithTitle;
        };
    }

    // The board as shown, with its title above it on the same dark background.
    private Bitmap? RenderBoardWithTitle(string title, string stats)
    {
        using Bitmap? board = RenderBoard();
        if (board is null)
            return null;

        const double scale = 2;
        double padding = 24 * scale;
        double width = board.PixelSize.Width + padding * 2;

        FormattedText text = new(
            title,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
            28 * scale,
            Brushes.White)
        {
            MaxTextWidth = board.PixelSize.Width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };

        FormattedText statsText = new(
            stats,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default),
            15 * scale,
            new SolidColorBrush(Color.Parse("#B4B8C2")))
        {
            MaxTextWidth = board.PixelSize.Width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };

        double statsTop = padding + text.Height + 4 * scale;
        double headerHeight = text.Height + 4 * scale + statsText.Height + 14 * scale;
        double height = padding + headerHeight + board.PixelSize.Height + padding;

        RenderTargetBitmap image = new(new PixelSize((int)width, (int)height), new Vector(96, 96));
        using (DrawingContext context = image.CreateDrawingContext())
        {
            context.DrawRectangle(new SolidColorBrush(Color.Parse("#101114")), null, new Rect(0, 0, width, height));
            context.DrawText(text, new Point(padding, padding));
            context.DrawText(statsText, new Point(padding, statsTop));
            context.DrawImage(
                board,
                new Rect(0, 0, board.PixelSize.Width, board.PixelSize.Height),
                new Rect(padding, padding + headerHeight, board.PixelSize.Width, board.PixelSize.Height));
        }

        return image;
    }

    // Draws the board at twice the size on screen, so the image stays sharp when it is shared.
    private Bitmap? RenderBoard()
    {
        Size size = BoardCapture.Bounds.Size;
        if (size.Width < 1 || size.Height < 1)
            return null;

        const double scale = 2;
        RenderTargetBitmap bitmap = new(
            new PixelSize((int)(size.Width * scale), (int)(size.Height * scale)),
            new Vector(96 * scale, 96 * scale));
        bitmap.Render(BoardCapture);
        return bitmap;
    }
}
