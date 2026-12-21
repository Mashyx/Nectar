using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Public.Models;
using Nectar.Services.Bingo.Boards;
using Nectar.Services.Misc;

namespace Nectar.Public.ViewModels.Components;

/// <summary>A saved bingo board as a card: a small preview of its cells and how far the player is.</summary>
public sealed partial class BingoBoardCardViewModel : ObservableObject
{
    private const int TileImageDecodeWidth = 120;

    /// <summary>Deleting is asked once more on the card itself, because it removes the player's progress.</summary>
    [ObservableProperty]
    private bool _isConfirmingDelete;

    // The board shown on Home.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMakeActive))]
    private bool _isActive;

    /// <param name="deleteCommand">Deletes the board; leave it out where boards cannot be deleted.</param>
    public BingoBoardCardViewModel(
        BingoSave save,
        ICommand openCommand,
        ICommand? deleteCommand = null,
        ICommand? makeActiveCommand = null)
    {
        Save = save;
        OpenCommand = openCommand;
        DeleteCommand = deleteCommand;
        MakeActiveCommand = makeActiveCommand;

        Tiles = save.Template.Cells
            .Select(templateCell => save.FindCell(templateCell.Id))
            .Select(cell => new BingoTileViewModel
            {
                AppId = cell?.Game?.AppId,
                IsCompleted = cell?.IsCompleted ?? false
            })
            .ToList();

        CompletedCount = Tiles.Count(tile => tile.IsCompleted);
        BingoText = BingoProgress.DescribeLines(
            BingoProgress.CountCompletedLines(Size, Tiles.Select(tile => tile.IsCompleted).ToList()));
    }

    public BingoSave Save { get; }
    public ICommand OpenCommand { get; }
    public ICommand? DeleteCommand { get; }
    public ICommand? MakeActiveCommand { get; }
    public bool CanMakeActive => MakeActiveCommand is not null && !IsActive;
    public IReadOnlyList<BingoTileViewModel> Tiles { get; }

    public string Title => Save.Template.Title;
    public int Size => Save.Template.Size;
    public int CompletedCount { get; }
    public string CompletedText => $"{CompletedCount} / {Tiles.Count}";
    public string BingoText { get; }
    public bool HasBingos => BingoText.Length > 0;
    public bool CanDelete => DeleteCommand is not null;

    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    public async Task LoadImagesAsync(SteamIconCacheService iconCacheService)
    {
        foreach (BingoTileViewModel tile in Tiles.Where(tile => tile is { AppId: not null, IsCompleted: false }))
        {
            try
            {
                tile.Image = await iconCacheService.GetCardArtworkAsync(tile.AppId!.Value, decodeWidth: TileImageDecodeWidth);
            }
            catch (Exception exception)
            {
                Console.WriteLine(exception);
            }
        }
    }
}
