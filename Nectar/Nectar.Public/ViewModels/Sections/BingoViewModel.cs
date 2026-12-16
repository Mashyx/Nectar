using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Public.Views;

namespace Nectar.Public.ViewModels;

public partial class BingoCellViewModel : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;
}

public partial class BingoViewModel: ViewModelBase<BingoView>
{
    [ObservableProperty] private int _size;
    [ObservableProperty] private bool _isEditing;

    public ObservableCollection<BingoCellViewModel> Cells { get; } = new();

    [RelayCommand]
    private void CreateBingo(int selectedSize)
    {
        Size = selectedSize;
        Cells.Clear();
        
        int totalSquares = selectedSize * selectedSize;

        for (int i = 1; i <= totalSquares; i++)
        {
            Cells.Add(new BingoCellViewModel { Text = $"{i}" });
        }
        
        IsEditing = true;
    }

    [RelayCommand]
    private void FinalizeBoard()
    {
        IsEditing = false;
    }
}