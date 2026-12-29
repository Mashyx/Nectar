using Nectar.Domain.Models;
using Nectar.Integrations.Steam;
using Nectar.Services.Bingo.Rules;

namespace Nectar.Services.Bingo.Boards;

/// <summary>
/// Imports and exports bingo boards, keeps the player's progress on them between sessions,
/// and checks the games on a board against its rules.
/// </summary>
/// <remarks>Progress is stored as one file per board and per Steam account, so switching accounts never mixes boards.</remarks>
public sealed class BingoBoardService
{
    private readonly BingoRuleEngine _ruleEngine;
    private readonly SteamSettingsStore _settingsStore;
    private readonly string _boardsDirectory;

    public BingoBoardService(BingoRuleEngine ruleEngine, SteamSettingsStore settingsStore, string? boardsDirectory = null)
    {
        _ruleEngine = ruleEngine;
        _settingsStore = settingsStore;
        _boardsDirectory = boardsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nectar",
            "Boards");
    }

    public Task ExportTemplateAsync(BingoTemplate template, string filePath, CancellationToken cancellationToken = default) =>
        File.WriteAllTextAsync(filePath, BingoBoardSerializer.WriteTemplate(template), cancellationToken);

    public async Task<BingoTemplate> ImportTemplateAsync(string filePath, CancellationToken cancellationToken = default) =>
        BingoBoardSerializer.ReadTemplate(await File.ReadAllTextAsync(filePath, cancellationToken));

    /// <summary>Starts progress on a board for the current Steam account. Nothing is stored until <see cref="SaveAsync"/>.</summary>
    public BingoSave StartBoard(BingoTemplate template) => new()
    {
        ImportedAt = DateTimeOffset.UtcNow,
        SteamId = GetCurrentSteamId(),
        Template = template
    };

    /// <summary>Whether the current account already has progress on this board, for example before importing it again.</summary>
    public bool HasSave(Guid templateId) => File.Exists(GetSavePath(GetCurrentSteamId(), templateId));

    public async Task<BingoSave?> LoadSaveAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        string path = GetSavePath(GetCurrentSteamId(), templateId);
        return File.Exists(path)
            ? BingoBoardSerializer.ReadSave(await File.ReadAllTextAsync(path, cancellationToken))
            : null;
    }

    /// <summary>All boards of the current account. A file that cannot be read is skipped so the other boards still load.</summary>
    public async Task<IReadOnlyList<BingoSave>> LoadSavesAsync(CancellationToken cancellationToken = default)
    {
        string directory = GetAccountDirectory(GetCurrentSteamId());
        if (!Directory.Exists(directory))
            return [];

        List<BingoSave> saves = [];
        foreach (string path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                saves.Add(BingoBoardSerializer.ReadSave(await File.ReadAllTextAsync(path, cancellationToken)));
            }
            catch (Exception exception) when (exception is BingoFormatException or IOException)
            {
                Console.WriteLine($"Skipped bingo board {path}: {exception.Message}");
            }
        }

        return saves.OrderBy(save => save.ImportedAt).ToList();
    }

    public async Task SaveAsync(BingoSave save, CancellationToken cancellationToken = default)
    {
        string path = GetSavePath(save.SteamId, save.Template.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Written next to the file and then moved over it, so closing the app mid-write never loses the progress.
        string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(tempPath, BingoBoardSerializer.WriteSave(save), cancellationToken);
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>
    /// The board Home shows. Kept in one small file per account, so there is never more than one: the board
    /// made active last, or the one opened last while none was chosen or the chosen one is gone.
    /// </summary>
    public async Task<Guid?> GetActiveBoardIdAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BingoSave> saves = await LoadSavesAsync(cancellationToken);
        string path = GetActiveBoardPath(GetCurrentSteamId());

        if (File.Exists(path) &&
            Guid.TryParse((await File.ReadAllTextAsync(path, cancellationToken)).Trim(), out Guid chosen) &&
            saves.Any(save => save.Template.Id == chosen))
        {
            return chosen;
        }

        return saves.MaxBy(save => save.LastOpenedAt ?? save.ImportedAt)?.Template.Id;
    }

    /// <summary>Makes one board the active board of the account.</summary>
    public async Task SetActiveAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        string path = GetActiveBoardPath(GetCurrentSteamId());
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(tempPath, templateId.ToString(), cancellationToken);
        File.Move(tempPath, path, overwrite: true);
    }

    public void DeleteSave(Guid templateId)
    {
        string path = GetSavePath(GetCurrentSteamId(), templateId);
        if (File.Exists(path))
            File.Delete(path);
    }

    /// <summary>
    /// Checks the game on one cell against the cell's rule and, when it meets the rule, how many of its
    /// achievements are unlocked; both are kept in the save. The cell is done once the game is at 100%.
    /// Returns <see cref="BingoRuleResult.NoRule"/> for a cell without a game or without a rule.
    /// </summary>
    /// <param name="refreshAchievements">Asks Steam for the achievements even when they were fetched a moment ago.</param>
    public async Task<BingoRuleResult> CheckCellAsync(
        BingoSave save,
        string cellId,
        bool refreshAchievements = false,
        CancellationToken cancellationToken = default)
    {
        BingoSaveCell? cell = save.FindCell(cellId);
        if (cell is null)
            return BingoRuleResult.NoRule;

        IBingoRule? rule = save.GetTemplateCell(cellId).Rule;
        Game game = new() { AppId = cell.Game.AppId, Title = cell.Game.Title };

        BingoRuleResult result = await _ruleEngine.CheckAsync(
            rule, game, save.BingoStartedAt, save.PlayerName, cancellationToken);

        // Store tags are added by users and can miss, so a tag rule, and only that rule, can be overruled.
        cell.TagsOverridden = result == BingoRuleResult.NotCompleted && rule is TagRule && cell.AllowsOtherTags;
        if (cell.TagsOverridden)
            result = BingoRuleResult.Completed;

        if (result is BingoRuleResult.Completed or BingoRuleResult.NoRule)
        {
            try
            {
                (int unlocked, int total) = await _ruleEngine.GetAchievementProgressAsync(
                    game.AppId, refreshAchievements, cancellationToken);
                cell.UnlockedAchievements = unlocked;
                cell.TotalAchievements = total;
                cell.PlaytimeInMinutes = await _ruleEngine.GetPlaytimeInMinutesAsync(
                    game.AppId, refreshAchievements, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Console.WriteLine(exception);
                result = BingoRuleResult.Failed;
            }
        }

        cell.Result = result;
        cell.CheckedAt = DateTimeOffset.UtcNow;
        return result;
    }

    /// <summary>Checks every cell that has a game. One at a time, as several rules ask the same Steam data.</summary>
    public async Task CheckAllAsync(BingoSave save, CancellationToken cancellationToken = default)
    {
        foreach (BingoSaveCell cell in save.Cells.ToList())
        {
            await CheckCellAsync(save, cell.CellId, cancellationToken: cancellationToken);
        }
    }

    private string GetCurrentSteamId()
    {
        if (!_settingsStore.HasAccount)
            throw new InvalidOperationException("Connect a Steam account before starting a bingo board.");

        return _settingsStore.Current.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private string GetAccountDirectory(string steamId) =>
        Path.Combine(_boardsDirectory, steamId);

    // Next to the account's folder, not in it, as that folder only holds boards.
    private string GetActiveBoardPath(string steamId) =>
        Path.Combine(_boardsDirectory, $"{steamId}.active");

    private string GetSavePath(string steamId, Guid templateId) =>
        Path.Combine(GetAccountDirectory(steamId), $"{templateId:N}.json");
}
