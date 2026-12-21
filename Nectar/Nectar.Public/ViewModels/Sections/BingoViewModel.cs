using System.Collections.ObjectModel;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Public.Views;

namespace Nectar.Public.ViewModels;

public partial class BingoCellViewModel : ObservableObject
{
    [ObservableProperty] private int _number;
    [ObservableProperty] private Bitmap? _image;
    [ObservableProperty] private string _category = string.Empty;
    [ObservableProperty] private string _gameName = string.Empty;
    [ObservableProperty] private string _categoryDescription = string.Empty;
}

public partial class BingoViewModel : ViewModelBase<BingoView>
{
    [ObservableProperty] private string _title = "Bingo";
    [ObservableProperty] private int _size;
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private BingoCellViewModel? _selectedCell;

    public ObservableCollection<BingoCellViewModel> Cells { get; } = new();

    [RelayCommand]
    private void CreateBingo(int selectedSize)
    {
        Title = "New Bingo Board";
        Size = selectedSize;
        SelectedCell = null;
        Cells.Clear();

        int totalSquares = selectedSize * selectedSize;

        for (int i = 1; i <= totalSquares; i++)
        {
            Cells.Add(new BingoCellViewModel
            {
                Number = i,
                Category = $"Category {i}",
                GameName = "Unassigned",
                CategoryDescription = string.Empty
            });
        }

        IsEditing = true;
    }

    [RelayCommand]
    private void FinalizeBoard()
    {
        IsEditing = false;
    }

    [RelayCommand]
    private void OpenCell(BingoCellViewModel cell)
    {
        SelectedCell = cell;
    }

    [RelayCommand]
    private void CloseCell()
    {
        SelectedCell = null;
    }
}