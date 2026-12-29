using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Domain.Models;
using Nectar.Public.Models;
using Nectar.Public.Services;
using Nectar.Public.ViewModels.Components;
using Nectar.Public.Views;
using Nectar.Services.Bingo.Boards;
using Nectar.Services.Bingo.Rules;
using Nectar.Services.Misc;
using Nectar.Services.Steam.API;

namespace Nectar.Public.ViewModels;

/// <summary>
/// The bingo page. It either shows a board being made (categories and rules can be edited) or a board the player
/// is playing (only the games on the cells change). Boards are made into templates, which can be exported and
/// imported; the progress on each board is saved as soon as it changes.
/// </summary>
public partial class BingoViewModel : ViewModelBase<BingoView>
{
    private readonly BingoBoardService _boardService;
    private readonly ISteamApi _steamApi;
    private readonly SteamIconCacheService _iconCacheService;
    private readonly FileDialogService _fileDialogService;
    private readonly BingoRuleEngine _ruleEngine;

    // The games a cell can hold: those with achievements left to unlock. Loaded once, when a board is opened.
    private Task<IReadOnlyList<Game>>? _unfinishedGamesLoad;
    private IReadOnlyList<Game> _unfinishedGames = [];
    private bool _hasLoadedUnfinishedGames;
    private string? _unfinishedGamesError;
    private BingoSave? _currentSave;

    // Per cell of the open board, the games that meet its rule. Cleared when another board opens.
    private readonly Dictionary<string, IReadOnlyList<Game>> _matchingGames = new();
    private CancellationTokenSource? _matchingCancellation;

    [ObservableProperty] private string _title = "Bingo";
    [ObservableProperty] private int _size;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBoard), nameof(IsOverview), nameof(HasNoBoards), nameof(CanExport), nameof(IsPlaying), nameof(ShowCellPanel), nameof(CanIncludeOtherTags))]
    private bool _isEditing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBoard), nameof(IsOverview), nameof(HasNoBoards), nameof(CanExport), nameof(IsPlaying), nameof(ShowCellPanel), nameof(CanIncludeOtherTags))]
    private bool _hasSave;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedCell), nameof(ShowCellPanel), nameof(CanIncludeOtherTags))]
    private BingoCellViewModel? _selectedCell;

    // Offered for a tag rule only: also list the games without its tags.
    [ObservableProperty] private bool _includeOtherTags;

    // The game picker for the selected cell. A cell is first selected, which shows its details beside the board;
    // the picker is a separate step, opened with "Replace game" (or straight away while a board is being made).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCellPanel))]
    private bool _isPickerOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    private string? _statusMessage;

    [ObservableProperty] private bool _isActiveBoard;

    // Whether finished rows, columns and diagonals are highlighted on the board; remembered between visits.
    [ObservableProperty] private bool _showBingoHighlight = BingoPreferences.Load().ShowBingoHighlight;
    [ObservableProperty] private IReadOnlyList<BingoLine> _completedLines = [];
    [ObservableProperty] private string _boardSubtitle = string.Empty;
    [ObservableProperty] private string _boardDetails = string.Empty;
    [ObservableProperty] private string _totalHoursText = "0h";
    [ObservableProperty] private string _progressSummary = "0 / 0";
    [ObservableProperty] private int _completedCount;
    [ObservableProperty] private int _cellCount;
    [ObservableProperty] private DateTime? _startsAt;
    [ObservableProperty] private DateTime? _endsAt;
    [ObservableProperty] private string _gameSearchText = string.Empty;
    [ObservableProperty] private string _shareCode = string.Empty;

    // The game picker of the open cell: which games meet its rule, or why none are shown.
    [ObservableProperty] private bool _isFindingGames;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGamePickerMessage))]
    private string? _gamePickerMessage;

    private string? GamePickerError { get; set; }

    public BingoViewModel(
        BingoBoardService boardService,
        BingoRuleEngine ruleEngine,
        ISteamApi steamApi,
        SteamIconCacheService iconCacheService,
        FileDialogService fileDialogService,
        BingoPageRequest pageRequest)
    {
        _boardService = boardService;
        _ruleEngine = ruleEngine;
        _steamApi = steamApi;
        _iconCacheService = iconCacheService;
        _fileDialogService = fileDialogService;

        _ = LoadTagCatalogAsync();
        _ = InitializeAsync(pageRequest.Take());
    }

    public bool HasGamePickerMessage => !string.IsNullOrEmpty(GamePickerMessage);

    public ObservableCollection<BingoCellViewModel> Cells { get; } = [];
    // The games the open cell offers; replaced as a whole, as it can hold the whole library.
    [ObservableProperty] private IReadOnlyList<Game> _gameSearchResults = [];
    public IReadOnlyList<BingoRuleOption> RuleOptions => BingoRuleOption.All;

    // Without an open board the page shows every saved board as a card.
    public ObservableCollection<BingoBoardCardViewModel> Boards { get; } = [];

    public bool HasBoard => IsEditing || HasSave;
    public bool IsOverview => !HasBoard;
    public bool HasBoards => Boards.Count > 0;
    public bool HasNoBoards => IsOverview && !HasBoards;
    public bool IsPlaying => HasSave && !IsEditing;
    public bool CanExport => IsPlaying;
    public bool HasSelectedCell => SelectedCell is not null;

    /// <summary>The details of the selected cell are shown beside the board while no picker is open.</summary>
    public bool ShowCellPanel => IsPlaying && SelectedCell is not null && !IsPickerOpen;
    public bool HasStatusMessage => !string.IsNullOrEmpty(StatusMessage);
    public bool CanIncludeOtherTags => IsPlaying && SelectedCell?.Rule is TagRule;

    partial void OnIncludeOtherTagsChanged(bool value) => UpdateGameSearchResults();

    partial void OnSelectedCellChanged(BingoCellViewModel? oldValue, BingoCellViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.IsSelected = false;
        if (newValue is not null)
            newValue.IsSelected = true;
        else
            IsPickerOpen = false;

        PrepareGamePicker();
    }

    partial void OnIsPickerOpenChanged(bool value)
    {
        if (value)
            PrepareGamePicker();
    }

    // Starts a fresh search for the selected cell; the games that meet its rule are only looked up once the picker opens.
    private void PrepareGamePicker()
    {
        GameSearchText = string.Empty;
        GamePickerError = null;
        IncludeOtherTags = false;
        UpdateGameSearchResults();

        if (IsPickerOpen && SelectedCell is { } cell && IsPlaying && NeedsMatching(cell))
            _ = FindMatchingGamesAsync(cell);
    }

    [RelayCommand]
    private void ToggleBingoHighlight() => ShowBingoHighlight = !ShowBingoHighlight;

    partial void OnShowBingoHighlightChanged(bool value) => new BingoPreferences(value).Save();

    partial void OnGameSearchTextChanged(string value) => UpdateGameSearchResults();
    partial void OnIsFindingGamesChanged(bool value) => UpdateGamePickerMessage(GetPickableGames().Count);

    // Opens what another page asked for (a board from Home, or a new board); otherwise the overview of all boards.
    private async Task InitializeAsync((Guid? BoardId, int? NewBoardSize) request)
    {
        if (request.NewBoardSize is { } newBoardSize)
        {
            CreateBingo(newBoardSize);
            return;
        }

        try
        {
            if (request.BoardId is { } boardId && await _boardService.LoadSaveAsync(boardId) is { } board)
                await OpenSaveAsync(board);
            else
                await LoadBoardsAsync();
        }
        catch (InvalidOperationException exception)
        {
            // No Steam account is connected yet.
            StatusMessage = exception.Message;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            StatusMessage = "Your bingo boards could not be loaded.";
        }
    }

    // ---- The overview of all boards ----

    private async Task LoadBoardsAsync()
    {
        List<BingoBoardCardViewModel> boards = (await _boardService.LoadSavesAsync())
            .OrderByDescending(save => save.ImportedAt)
            .Select(save => new BingoBoardCardViewModel(save, OpenBoardCommand, DeleteBoardCommand, MakeActiveCommand))
            .ToList();

        Guid? activeId = await _boardService.GetActiveBoardIdAsync();
        foreach (BingoBoardCardViewModel board in boards)
            board.IsActive = board.Save.Template.Id == activeId;

        // The active board comes first; the others keep their order, newest first.
        boards = boards.OrderByDescending(board => board.IsActive).ToList();

        Boards.Clear();
        foreach (BingoBoardCardViewModel board in boards)
        {
            Boards.Add(board);
        }

        OnPropertyChanged(nameof(HasBoards));
        OnPropertyChanged(nameof(HasNoBoards));

        foreach (BingoBoardCardViewModel board in boards)
        {
            await board.LoadImagesAsync(_iconCacheService);
        }
    }

    [RelayCommand]
    private async Task OpenBoard(BingoBoardCardViewModel board)
    {
        StatusMessage = null;
        await OpenSaveAsync(board.Save);
    }

    // Removes the player's copy of the board and its progress; files exported or shared earlier are not touched.
    [RelayCommand]
    private void DeleteBoard(BingoBoardCardViewModel board)
    {
        try
        {
            _boardService.DeleteSave(board.Save.Template.Id);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            board.IsConfirmingDelete = false;
            StatusMessage = $"\"{board.Title}\" could not be deleted: {exception.Message}";
            return;
        }

        Boards.Remove(board);
        StatusMessage = $"Deleted \"{board.Title}\".";
        OnPropertyChanged(nameof(HasBoards));
        OnPropertyChanged(nameof(HasNoBoards));
    }

    // Makes a board the one Home shows. The list keeps its order; only the markers change.
    [RelayCommand]
    private async Task MakeActive(BingoBoardCardViewModel board)
    {
        try
        {
            await _boardService.SetActiveAsync(board.Save.Template.Id);
            foreach (BingoBoardCardViewModel card in Boards)
                card.IsActive = ReferenceEquals(card, board);

            // The board moves to the front; the others stay in the order they were in.
            int index = Boards.IndexOf(board);
            if (index > 0)
                Boards.Move(index, 0);

            IsActiveBoard = board.Save.Template.Id == _currentSave?.Template.Id;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            StatusMessage = "The board could not be made active.";
        }
    }

    // Makes the open board the active one.
    [RelayCommand]
    private async Task MakeCurrentBoardActive()
    {
        if (_currentSave is not { } save)
            return;

        try
        {
            await _boardService.SetActiveAsync(save.Template.Id);
            IsActiveBoard = true;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            StatusMessage = "The board could not be made active.";
        }
    }

    [RelayCommand]
    private async Task BackToBoards()
    {
        _currentSave = null;
        StatusMessage = null;
        SelectedCell = null;
        IsEditing = false;
        HasSave = false;
        Title = "Bingo";
        Cells.Clear();

        try
        {
            await LoadBoardsAsync();
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            StatusMessage = "Your bingo boards could not be loaded.";
        }
    }

    // ---- Making a board ----

    [RelayCommand]
    private void CreateBingo(int selectedSize)
    {
        StatusMessage = null;
        Title = "New Bingo Board";
        Size = selectedSize;
        StartsAt = null;
        EndsAt = null;
        SelectedCell = null;

        ReplaceCells(Enumerable.Range(1, selectedSize * selectedSize).Select(BingoCellViewModel.ForEditing));
        IsEditing = true;
    }

    [RelayCommand]
    private async Task CancelEditing()
    {
        StatusMessage = null;
        IsEditing = false;
        SelectedCell = null;

        if (_currentSave is not null)
            await OpenSaveAsync(_currentSave);
        else
            await BackToBoards();
    }

    [RelayCommand]
    private async Task FinalizeBoard()
    {
        StatusMessage = null;

        BingoTemplate template = new()
        {
            Title = Title.Trim(),
            Size = Size,
            StartsAt = StartsAt is { } startsAt ? new DateTimeOffset(startsAt.Date) : null,
            EndsAt = EndsAt is { } endsAt ? new DateTimeOffset(endsAt.Date.AddDays(1).AddTicks(-1)) : null,
            Cells = Cells.Select(cell => cell.ToTemplateCell()).ToList()
        };

        try
        {
            // Reading the board back runs the same checks an import does, so a board that is made can always be shared.
            template = BingoBoardSerializer.ReadTemplate(BingoBoardSerializer.WriteTemplate(template));
            await StartPlayingAsync(template);
            StatusMessage = "Your board is ready. Use Share board to send it to others.";
        }
        catch (BingoFormatException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
        }
    }

    // ---- Importing, exporting and switching boards ----

    [RelayCommand]
    private async Task ImportFromFile()
    {
        StatusMessage = null;

        try
        {
            string? json = await _fileDialogService.OpenBingoBoardAsync();
            if (json is not null)
                await ImportTemplateAsync(BingoBoardSerializer.ReadTemplate(json));
        }
        catch (Exception exception) when (exception is BingoFormatException or InvalidOperationException)
        {
            StatusMessage = exception.Message;
        }
        catch (IOException exception)
        {
            StatusMessage = $"The file could not be read: {exception.Message}";
        }
    }

    [RelayCommand]
    private async Task ImportFromShareCode()
    {
        StatusMessage = null;

        if (string.IsNullOrWhiteSpace(ShareCode))
            return;

        try
        {
            await ImportTemplateAsync(BingoBoardSerializer.FromShareCode(ShareCode));
            ShareCode = string.Empty;
        }
        catch (Exception exception) when (exception is BingoFormatException or InvalidOperationException)
        {
            StatusMessage = exception.Message;
        }
    }

    /// <summary>Set by the view: draws the board as it is on screen with the given title and a line of totals above it, or returns null when it cannot.</summary>
    public Func<string, string, Bitmap?>? RenderBoardImage { get; set; }

    // The totals shown under the title of the board image: progress, bingos and time played.
    private string DescribeStatsForImage()
    {
        int bingos = CompletedLines.Count;
        return $"{CompletedCount} / {CellCount} tiles complete  ·  {bingos} {(bingos == 1 ? "bingo" : "bingos")}  ·  {TotalHoursText} played";
    }

    [RelayCommand]
    private async Task ExportImage()
    {
        if (_currentSave is null || RenderBoardImage is null)
            return;

        StatusMessage = null;

        try
        {
            using Bitmap? image = RenderBoardImage(_currentSave.Template.Title, DescribeStatsForImage());
            if (image is null)
            {
                StatusMessage = "The board could not be drawn.";
                return;
            }

            if (await _fileDialogService.SaveImageAsync($"{ToFileName(_currentSave.Template.Title)}.png", stream => image.Save(stream)))
                StatusMessage = "Board image saved.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"The image could not be saved: {exception.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportToFile()
    {
        if (_currentSave is null)
            return;

        StatusMessage = null;
        BingoTemplate template = _currentSave.Template;

        try
        {
            if (await _fileDialogService.SaveBingoBoardAsync(
                    $"{ToFileName(template.Title)}.nectarbingo",
                    BingoBoardSerializer.WriteTemplate(template)))
            {
                StatusMessage = "Board exported. It holds the categories and rules, not your games.";
            }
        }
        catch (IOException exception)
        {
            StatusMessage = $"The file could not be saved: {exception.Message}";
        }
    }

    [RelayCommand]
    private async Task CopyShareCode()
    {
        if (_currentSave is null)
            return;

        StatusMessage = await _fileDialogService.CopyTextAsync(BingoBoardSerializer.ToShareCode(_currentSave.Template))
            ? "Share code copied. Others can paste it under Import to add this board."
            : "The share code could not be copied to the clipboard.";
    }

    private async Task ImportTemplateAsync(BingoTemplate template)
    {
        // Importing a board again opens the progress the player already has instead of starting over.
        if (_boardService.HasSave(template.Id) && await _boardService.LoadSaveAsync(template.Id) is { } existing)
        {
            IsEditing = false;
            await OpenSaveAsync(existing);
            StatusMessage = $"You already have \"{template.Title}\"; your progress on it is opened.";
            return;
        }

        await StartPlayingAsync(template);
        StatusMessage = $"Imported \"{template.Title}\". Click a cell to choose a game for it.";
    }

    private async Task StartPlayingAsync(BingoTemplate template)
    {
        BingoSave save = _boardService.StartBoard(template);
        await _boardService.SaveAsync(save);

        IsEditing = false;
        await OpenSaveAsync(save);
    }

    private async Task OpenSaveAsync(BingoSave save)
    {
        _matchingCancellation?.Cancel();
        _matchingGames.Clear();
        _ = GetUnfinishedGamesAsync();
        _currentSave = save;
        SelectedCell = null;
        Title = save.Template.Title;
        Size = save.Template.Size;
        BoardDetails = DescribeBoard(save);

        ReplaceCells(save.Template.Cells.Select((templateCell, index) =>
            BingoCellViewModel.ForPlaying(index + 1, templateCell, save.FindCell(templateCell.Id))));

        foreach (BingoCellViewModel cell in Cells.Where(cell => cell.HasGame))
        {
            _ = LoadImageAsync(cell);
        }

        IsActiveBoard = await _boardService.GetActiveBoardIdAsync() == save.Template.Id;
        HasSave = true;
        UpdateProgress();
        _ = LoadPlaytimeAsync();

        save.LastOpenedAt = DateTimeOffset.UtcNow;
        await PersistAsync(save);

        // Playtime and achievements change between visits, so every rule is checked again.
        await CheckAllCellsAsync(save);
    }

    // ---- Playing a board ----

    // A tile opens its popup straight away: the details and the game picker (or the editor while making a board).
    [RelayCommand]
    private void OpenCell(BingoCellViewModel cell)
    {
        SelectedCell = cell;
        IsPickerOpen = true;
    }

    [RelayCommand]
    private void OpenPicker()
    {
        if (SelectedCell is not null)
            IsPickerOpen = true;
    }

    // Closes the picker; the cell stays selected while playing, so its details remain beside the board.
    [RelayCommand]
    private void CloseCell()
    {
        IsPickerOpen = false;
        SelectedCell = null;
    }

    [RelayCommand]
    private void ClearSelection() => SelectedCell = null;

    [RelayCommand]
    private async Task AssignGame(Game game)
    {
        if (SelectedCell is not { } cell || _currentSave is not { } save || IsEditing || cell.IsCompleted)
            return;

        if (Cells.Any(other => !ReferenceEquals(other, cell) && other.AppId == game.AppId))
        {
            StatusMessage = $"\"{game.Title}\" is already on this board.";
            return;
        }

        BingoSaveCell saveCell = save.AssignGame(cell.CellId, game.AppId, game.Title);
        saveCell.AllowsOtherTags = IncludeOtherTags && cell.Rule is TagRule;
        cell.ShowProgress(saveCell, isChecking: true);
        cell.PlaytimeInMinutes = game.PlaytimeInMinutes;
        GameSearchText = string.Empty;
        UpdateProgress();

        _ = LoadImageAsync(cell);
        await PersistAsync(save);
        await CheckCellAsync(save, cell);
    }

    // Rolls a game for a cell with the random rule. Rolling again gives another game when there is one.
    [RelayCommand]
    private async Task RollRandomGame()
    {
        if (SelectedCell is not { IsRandomRule: true, IsCompleted: false } cell || IsEditing)
            return;

        List<Game> options = GetPickableGames().Where(game => game.AppId != cell.AppId).ToList();
        if (options.Count == 0)
        {
            GamePickerMessage = _hasLoadedUnfinishedGames
                ? "There is no other game left to roll."
                : "Still finding your games. Try again in a moment.";
            return;
        }

        await AssignGame(options[Random.Shared.Next(options.Count)]);
    }

    [RelayCommand]
    private async Task RemoveGame()
    {
        if (SelectedCell is not { } cell || _currentSave is not { } save || cell.IsCompleted)
            return;

        save.ClearGame(cell.CellId);
        cell.ShowProgress(null);
        UpdateProgress();
        await PersistAsync(save);
    }

    [RelayCommand]
    private async Task CheckSelectedCell()
    {
        if (SelectedCell is { } cell && _currentSave is { } save)
            await CheckCellAsync(save, cell, refreshAchievements: true);
    }

    private async Task CheckAllCellsAsync(BingoSave save)
    {
        foreach (BingoCellViewModel cell in Cells.Where(cell => cell.HasGame).ToList())
        {
            // The player opened another board meanwhile; its cells are not these.
            if (_currentSave != save)
                return;

            await CheckCellAsync(save, cell, persist: false);
        }

        if (_currentSave == save)
            await PersistAsync(save);
    }

    private async Task CheckCellAsync(
        BingoSave save,
        BingoCellViewModel cell,
        bool persist = true,
        bool refreshAchievements = false)
    {
        if (save.FindCell(cell.CellId) is not { } saveCell)
            return;

        // A cell checked before keeps showing that outcome while it is checked again, so its border does not
        // disappear and come back. "Checking..." is for a first check and for one the player asked for.
        if (saveCell.Result is null || refreshAchievements)
            cell.ShowProgress(saveCell, isChecking: true);

        await _boardService.CheckCellAsync(save, cell.CellId, refreshAchievements);

        // The game may have been changed or removed while its rule was checked; show what the save holds now.
        if (_currentSave == save)
        {
            cell.ShowProgress(save.FindCell(cell.CellId));
            UpdateProgress();
        }

        if (persist)
            await PersistAsync(save);
    }

    private async Task PersistAsync(BingoSave save)
    {
        try
        {
            await _boardService.SaveAsync(save);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine(exception);
            StatusMessage = "Your progress could not be saved. Check that Nectar can write to its data folder.";
        }
    }

    private IReadOnlyList<string> _tagCatalog = [];

    private void ReplaceCells(IEnumerable<BingoCellViewModel> cells)
    {
        Cells.Clear();
        foreach (BingoCellViewModel cell in cells)
        {
            cell.SetTagCatalog(_tagCatalog);
            Cells.Add(cell);
        }
    }

    // The store tags Steam knows, so a tag rule can be filled in by picking instead of typing.
    private async Task LoadTagCatalogAsync()
    {
        try
        {
            _tagCatalog = await _steamApi.GetAllStoreTags();
            foreach (BingoCellViewModel cell in Cells)
                cell.SetTagCatalog(_tagCatalog);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    private void UpdateProgress()
    {
        List<bool> done = Cells.Select(cell => cell.IsCompleted).ToList();
        string bingos = BingoProgress.DescribeLines(BingoProgress.CountCompletedLines(Size, done));

        CompletedLines = BingoProgress.FindCompletedLines(Size, done);
        HashSet<int> inLine = BingoProgress.CellsInCompletedLines(Size, done);
        for (int index = 0; index < Cells.Count; index++)
            Cells[index].IsInCompletedLine = inLine.Contains(index);

        CompletedCount = done.Count(isDone => isDone);
        CellCount = Cells.Count;
        ProgressSummary = $"{CompletedCount} / {CellCount}";
        BoardSubtitle = string.Join("  ·  ", new[] { BoardDetails, bingos }.Where(part => part.Length > 0));
        UpdateTotalHours();
    }

    // The hours put into the games on the board, as the Steam library counts them.
    private void UpdateTotalHours()
    {
        double hours = Cells.Where(cell => cell.HasGame).Sum(cell => cell.PlaytimeInMinutes) / 60.0;
        TotalHoursText = hours >= 10
            ? $"{Math.Round(hours, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)}h"
            : $"{hours.ToString("0.#", CultureInfo.InvariantCulture)}h";
    }

    private async Task LoadPlaytimeAsync()
    {
        try
        {
            List<Game> library = await _steamApi.GetUserLibrary();
            Dictionary<uint, int> minutes = library.ToDictionary(game => game.AppId, game => game.PlaytimeInMinutes);

            foreach (BingoCellViewModel cell in Cells)
            {
                if (cell.AppId is { } appId)
                    cell.PlaytimeInMinutes = minutes.GetValueOrDefault(appId);
            }

            UpdateTotalHours();
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    // ---- Choosing games ----

    private Task<IReadOnlyList<Game>> GetUnfinishedGamesAsync() =>
        _unfinishedGamesLoad ??= LoadUnfinishedGamesAsync();

    // Games without achievements, or with all of them unlocked, can never complete a cell, so they are never offered.
    private async Task<IReadOnlyList<Game>> LoadUnfinishedGamesAsync()
    {
        try
        {
            List<Game> library = await _steamApi.GetUserLibrary();
            _unfinishedGames = await _ruleEngine.FindUnfinishedGamesAsync(library);
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            _unfinishedGamesError = "Your games could not be loaded from Steam.";
        }

        _hasLoadedUnfinishedGames = true;
        UpdateGameSearchResults();
        return _unfinishedGames;
    }

    // While playing, the picker only offers games that meet the cell's rule. A cell without a rule, or one that
    // every game meets, offers every unfinished game.
    private static bool NeedsMatching(BingoCellViewModel cell) => cell.Rule is not (null or AlwaysRule or RandomGameRule);

    private async Task FindMatchingGamesAsync(BingoCellViewModel cell)
    {
        if (_currentSave is not { } save || cell.Rule is not { } rule || _matchingGames.ContainsKey(cell.CellId))
            return;

        _matchingCancellation?.Cancel();
        CancellationTokenSource cancellation = new();
        _matchingCancellation = cancellation;
        IsFindingGames = true;

        try
        {
            IReadOnlyList<Game> library = await GetUnfinishedGamesAsync();
            IReadOnlyList<Game> matches = await _ruleEngine.FindMatchingGamesAsync(
                rule, library, save.BingoStartedAt, save.PlayerName, cancellation.Token);

            // The results stay valid while this board is open, so opening the cell again is instant.
            if (_currentSave == save)
                _matchingGames[cell.CellId] = matches;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            GamePickerError = "Your games could not be checked against this rule. All games are shown.";
        }

        if (_matchingCancellation == cancellation)
        {
            IsFindingGames = false;
            UpdateGameSearchResults();
        }
    }

    private void UpdateGameSearchResults()
    {
        string search = GameSearchText.Trim();
        IReadOnlyList<Game> source = GetPickableGames();

        // Alphabetical; while searching, titles that start with the search come first.
        GameSearchResults = source
            .Where(game => search.Length == 0 || game.Title.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(game => search.Length > 0 && !game.Title.StartsWith(search, StringComparison.OrdinalIgnoreCase))
            .ThenBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        UpdateGamePickerMessage(source.Count);
    }

    // A game can only be on one cell of a board, so the games on the other cells are not offered.
    private IReadOnlyList<Game> GetPickableGames()
    {
        IReadOnlyList<Game> candidates = GetRuleMatchingGames();
        if (SelectedCell is not { } selected)
            return candidates;

        HashSet<uint> usedElsewhere = Cells
            .Where(cell => !ReferenceEquals(cell, selected) && cell.AppId is not null)
            .Select(cell => cell.AppId!.Value)
            .ToHashSet();

        return usedElsewhere.Count == 0
            ? candidates
            : candidates.Where(game => !usedElsewhere.Contains(game.AppId)).ToList();
    }

    private IReadOnlyList<Game> GetRuleMatchingGames()
    {
        if (SelectedCell is not { } cell || !IsPlaying || !NeedsMatching(cell) || GamePickerError is not null
            || (IncludeOtherTags && CanIncludeOtherTags))
            return _unfinishedGames;

        return _matchingGames.TryGetValue(cell.CellId, out IReadOnlyList<Game>? matches) ? matches : [];
    }

    private void UpdateGamePickerMessage(int pickableCount)
    {
        bool filtersByRule = SelectedCell is { } cell && IsPlaying && NeedsMatching(cell);

        if (SelectedCell is null || !IsPlaying)
            GamePickerMessage = null;
        else if (_unfinishedGamesError is not null)
            GamePickerMessage = _unfinishedGamesError;
        else if (!_hasLoadedUnfinishedGames)
            GamePickerMessage = "Finding the games in your library you have not completed yet…";
        else if (!filtersByRule)
            GamePickerMessage = pickableCount == 0
                ? "You have no games with achievements left to unlock."
                : $"{pickableCount} games with achievements left to unlock.";
        else if (GamePickerError is not null)
            GamePickerMessage = GamePickerError;
        else if (IncludeOtherTags && CanIncludeOtherTags)
            GamePickerMessage = "All your unfinished games are shown. The one you pick counts, even without these tags.";
        else if (IsFindingGames)
            GamePickerMessage = "Finding the games that meet this rule…";
        else if (pickableCount == 0)
            GamePickerMessage = "None of your unfinished games meet this rule.";
        else
            GamePickerMessage = pickableCount == 1
                ? "1 of your unfinished games meets this rule."
                : $"{pickableCount} of your unfinished games meet this rule.";
    }

    private async Task LoadImageAsync(BingoCellViewModel cell)
    {
        if (cell.AppId is not { } appId)
            return;

        try
        {
            Bitmap? image = await _iconCacheService.GetCardArtworkAsync(appId);
            if (cell.AppId == appId)
                cell.Image = image;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
        }
    }

    private static string DescribeBoard(BingoSave save)
    {
        BingoTemplate template = save.Template;
        List<string> parts = [];

        if (!string.IsNullOrWhiteSpace(template.Author))
            parts.Add($"By {template.Author}");

        parts.Add(template.StartsAt is { } startsAt
            ? template.EndsAt is { } endsAt
                ? $"Runs {FormatDate(startsAt)} to {FormatDate(endsAt)}"
                : $"Started {FormatDate(startsAt)}"
            : $"Started {FormatDate(save.ImportedAt)}");

        return string.Join(" · ", parts);
    }

    private static string FormatDate(DateTimeOffset date) =>
        date.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private static string ToFileName(string title)
    {
        string name = string.Concat(title.Split(Path.GetInvalidFileNameChars())).Trim();
        return name.Length == 0 ? "Bingo board" : name;
    }
}
