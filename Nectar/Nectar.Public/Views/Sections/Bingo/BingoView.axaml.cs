using Avalonia.Controls;
using Nectar.Public.ViewModels;

namespace Nectar.Public.Views;

public partial class BingoView : UserControl
{
    public BingoView()
    {
        InitializeComponent();
        DataContext = new BingoViewModel();
    }
}