using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nectar.Public.Models;
using Nectar.Services.Bingo.Boards;
using Nectar.Services.Bingo.Rules;

namespace Nectar.Public.ViewModels;

/// <summary>
/// One cell of a bingo board. While a board is being made, the category and rule can be edited; once the board
/// exists, they are fixed and only the game on the cell and its progress change.
/// </summary>
public partial class BingoCellViewModel : ObservableObject
{
    // Set for cells of an existing board: their rule comes from the template and cannot be edited.
    private readonly bool _isLocked;
    private readonly IBingoRule? _lockedRule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCategoryDescription))]
    private string _categoryDescription = string.Empty;

    [ObservableProperty]
    private string _category = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTagRule), nameof(IsYearRule), nameof(IsRandomRule), nameof(CanPickGame), nameof(CanRoll), nameof(Rule), nameof(RuleSummary), nameof(HasRule))]
    private BingoRuleOption _selectedRuleOption = BingoRuleOption.Get(BingoRuleKind.Manual);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rule), nameof(RuleSummary), nameof(ChosenTags), nameof(HasChosenTags))]
    private string _tagsText = string.Empty;

    // Every store tag Steam knows, offered in a dropdown.
    [ObservableProperty]
    private IReadOnlyList<string> _tagCatalog = [];

    // Picking a tag in the dropdown adds it to the list and empties the dropdown again.
    [ObservableProperty]
    private string? _pickedTag;

    [ObservableProperty]
    private string _tagSearchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rule), nameof(RuleSummary))]
    private decimal? _fromYear = DateTime.Now.Year;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rule), nameof(RuleSummary))]
    private decimal? _toYear = DateTime.Now.Year;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGame), nameof(HasPlaytime))]
    private uint? _appId;

    [ObservableProperty]
    private string? _gameName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    private Bitmap? _image;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCompleted), nameof(IsNotCompleted), nameof(StatusText), nameof(HasStatus), nameof(CanPickGame), nameof(CanRoll))]
    private BingoCellStatus _status;

    private int _unlockedAchievements;
    private int _totalAchievements;
    private int _checkedPlaytimeInMinutes;
    private bool _tagsOverridden;

    // Set by the board page: the tile whose details are shown beside the board.
    [ObservableProperty]
    private bool _isSelected;

    // Part of a finished row, column or diagonal.
    [ObservableProperty]
    private bool _isInCompletedLine;

    // Minutes played in the Steam library; kept apart from the save, as playtime changes between visits.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaytimeText), nameof(HasPlaytime))]
    private int _playtimeInMinutes;

    private BingoCellViewModel(int number, string cellId, bool isLocked, IBingoRule? lockedRule)
    {
        Number = number;
        CellId = cellId;
        _isLocked = isLocked;
        _lockedRule = lockedRule;
    }

    /// <summary>A new cell of a board that is being made.</summary>
    public static BingoCellViewModel ForEditing(int number) =>
        new(number, $"c{number:00}", isLocked: false, lockedRule: null)
        {
            Category = $"Category {number}"
        };

    /// <summary>A cell of an existing board, with the player's game on it when there is one.</summary>
    public static BingoCellViewModel ForPlaying(int number, BingoTemplateCell templateCell, BingoSaveCell? saveCell)
    {
        BingoCellViewModel cell = new(number, templateCell.Id, isLocked: true, templateCell.Rule)
        {
            Category = templateCell.Title,
            CategoryDescription = templateCell.Description ?? string.Empty
        };
        cell.ShowProgress(saveCell);
        return cell;
    }

    /// <summary>The tags of the rule, shown as removable chips.</summary>
    public IReadOnlyList<string> ChosenTags => ParseTags();

    public bool HasChosenTags => ChosenTags.Count > 0;

    [RelayCommand]
    private void RemoveTag(string tag) =>
        TagsText = string.Join(", ", ParseTags().Where(chosen => !string.Equals(chosen, tag, StringComparison.OrdinalIgnoreCase)));

    public void SetTagCatalog(IReadOnlyList<string> tags) => TagCatalog = tags;

    partial void OnPickedTagChanged(string? value)
    {
        if (value is null)
            return;

        if (!ParseTags().Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            string current = TagsText.Trim().TrimEnd(',', ';').TrimEnd();
            TagsText = current.Length == 0 ? value : $"{current}, {value}";
        }

        PickedTag = null;
        TagSearchText = string.Empty;
    }

    public int Number { get; }
    public string CellId { get; }

    /// <summary>The cell's rule: the template's for an existing board, otherwise the one being picked.</summary>
    public IBingoRule? Rule => _isLocked ? _lockedRule : BuildRule();

    public bool HasRule => Rule is not null;
    public string RuleSummary => BingoRuleText.Describe(Rule);
    public bool HasCategoryDescription => !string.IsNullOrWhiteSpace(CategoryDescription);

    public bool IsTagRule => SelectedRuleOption.Kind == BingoRuleKind.Tags;
    public bool IsYearRule => SelectedRuleOption.Kind == BingoRuleKind.ReleaseYear;
    public bool IsRandomRule => Rule is RandomGameRule;

    /// <summary>The game is chosen from a list: not for a random rule, and not once the cell is done.</summary>
    public bool CanPickGame => !IsCompleted && !IsRandomRule;

    public bool CanRoll => !IsCompleted && IsRandomRule;

    public string NumberText => Number.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

    public bool HasGame => AppId is not null;
    public bool HasPlaytime => HasGame && PlaytimeInMinutes > 0;

    public string PlaytimeText => PlaytimeInMinutes < 60
        ? $"{PlaytimeInMinutes} min played"
        : $"{(PlaytimeInMinutes / 60.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} h played";
    public bool HasImage => Image is not null;

    public bool IsCompleted => Status == BingoCellStatus.Completed;
    public bool IsNotCompleted => Status == BingoCellStatus.NotCompleted;
    public bool HasStatus => Status != BingoCellStatus.Empty;

    public string StatusText => _tagsOverridden ? $"{ProgressText} (counted without the tags)" : ProgressText;

    private string ProgressText => Status switch
    {
        BingoCellStatus.Checking => "Checking...",
        BingoCellStatus.Completed => "100% complete",
        BingoCellStatus.NeedsPlaytime => $"100% done, but a game must be played for 3 hours to count ({FormatHours(_checkedPlaytimeInMinutes)} so far)",
        BingoCellStatus.InProgress when _totalAchievements == 0 => "This game has no achievements",
        BingoCellStatus.InProgress => $"{_unlockedAchievements} / {_totalAchievements} achievements",
        BingoCellStatus.NotCompleted => "Does not meet the rule",
        BingoCellStatus.Failed => "Could not check with Steam",
        _ => string.Empty
    };

    private static string FormatHours(int minutes) =>
        minutes < 60 ? $"{minutes} min" : $"{(minutes / 60.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} h";

    /// <summary>The cell as it is written in a template.</summary>
    public BingoTemplateCell ToTemplateCell() => new()
    {
        Id = CellId,
        Title = Category.Trim(),
        Description = string.IsNullOrWhiteSpace(CategoryDescription) ? null : CategoryDescription.Trim(),
        Rule = Rule
    };

    /// <summary>
    /// Shows the game and progress the save holds for this cell. Nectar decides when a cell is done: its game
    /// has to meet the rule and have every achievement unlocked.
    /// </summary>
    public void ShowProgress(BingoSaveCell? saveCell, bool isChecking = false)
    {
        if (saveCell?.Game.AppId != AppId)
        {
            Image = null;
            PlaytimeInMinutes = 0;
        }

        AppId = saveCell?.Game.AppId;
        GameName = saveCell?.Game.Title;
        _unlockedAchievements = saveCell?.UnlockedAchievements ?? 0;
        _totalAchievements = saveCell?.TotalAchievements ?? 0;
        _checkedPlaytimeInMinutes = saveCell?.PlaytimeInMinutes ?? 0;
        _tagsOverridden = saveCell?.TagsOverridden ?? false;

        Status = saveCell switch
        {
            null => BingoCellStatus.Empty,
            _ when isChecking => BingoCellStatus.Checking,
            { Result: BingoRuleResult.Failed } => BingoCellStatus.Failed,
            { Result: BingoRuleResult.NotCompleted } => BingoCellStatus.NotCompleted,
            { IsCompleted: true } => BingoCellStatus.Completed,
            { MeetsRule: true, IsFullyUnlocked: true } => BingoCellStatus.NeedsPlaytime,
            { MeetsRule: true, TotalAchievements: not null } => BingoCellStatus.InProgress,
            _ => BingoCellStatus.Checking
        };

        // The counts can change while the status stays the same.
        OnPropertyChanged(nameof(StatusText));
    }

    private IBingoRule? BuildRule()
    {
        int currentYear = DateTime.Now.Year;
        int fromYear = (int)(FromYear ?? currentYear);
        int toYear = (int)(ToYear ?? fromYear);

        return SelectedRuleOption.Kind switch
        {
            BingoRuleKind.Tags => new TagRule(ParseTags()),
            BingoRuleKind.ReleaseYear => new ReleaseYearRule(fromYear, toYear),
            BingoRuleKind.TitleStartsWithPlayerName => new TitleStartsWithRule(),
            BingoRuleKind.NewDeveloperOrPublisher => new NewDeveloperOrPublisherRule(),
            BingoRuleKind.StartedButUnfinished => new StartedButUnfinishedRule(),
            BingoRuleKind.Always => new AlwaysRule(),
            BingoRuleKind.RandomGame => new RandomGameRule(),
            _ => null
        };
    }

    private string[] ParseTags() =>
        TagsText
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
