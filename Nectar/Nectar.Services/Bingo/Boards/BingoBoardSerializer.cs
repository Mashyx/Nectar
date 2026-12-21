using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nectar.Services.Bingo.Rules;

namespace Nectar.Services.Bingo.Boards;

/// <summary>Writes and reads board templates and saves as JSON, and templates as share codes for pasting in chat.</summary>
public static class BingoBoardSerializer
{
    /// <summary>The largest board a template may have, so a damaged or hostile file cannot ask for millions of cells.</summary>
    public const int MaximumSize = 10;

    private const string ShareCodePrefix = "NECTAR-BINGO:";

    // A share code never unpacks to more than this, so a tiny hostile code cannot fill the memory.
    private const int MaximumShareCodeJsonBytes = 1024 * 1024;

    private static readonly JsonSerializerOptions FileOptions = CreateOptions(writeIndented: true);
    private static readonly JsonSerializerOptions CompactOptions = CreateOptions(writeIndented: false);

    public static string WriteTemplate(BingoTemplate template) =>
        JsonSerializer.Serialize(template, FileOptions);

    public static BingoTemplate ReadTemplate(string json)
    {
        CheckFormat(json, BingoTemplate.FormatName, BingoTemplate.CurrentFormatVersion);
        BingoTemplate template = Deserialize<BingoTemplate>(json);
        ValidateTemplate(template);
        return template;
    }

    public static string WriteSave(BingoSave save) =>
        JsonSerializer.Serialize(save, FileOptions);

    public static BingoSave ReadSave(string json)
    {
        CheckFormat(json, BingoSave.FormatName, BingoSave.CurrentFormatVersion);
        BingoSave save = Deserialize<BingoSave>(json);

        // The id becomes a folder name, so only a plain SteamID64 is accepted.
        if (string.IsNullOrWhiteSpace(save.SteamId) || !save.SteamId.All(char.IsAsciiDigit))
            throw new BingoFormatException("The saved board does not say which Steam account it belongs to.");

        ValidateTemplate(save.Template);

        // A save is only ever written by Nectar, so cells that do not fit the board are dropped rather than refused.
        HashSet<string> cellIds = save.Template.Cells.Select(cell => cell.Id).ToHashSet();
        HashSet<string> seenCellIds = [];
        save.Cells.RemoveAll(cell =>
            !cellIds.Contains(cell.CellId) || !seenCellIds.Add(cell.CellId) || cell.Game.AppId == 0);

        return save;
    }

    /// <summary>The template as one line of text, small enough to paste in a chat message.</summary>
    public static string ToShareCode(BingoTemplate template)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(template, CompactOptions);

        using MemoryStream compressed = new();
        using (BrotliStream brotli = new(compressed, CompressionLevel.SmallestSize))
        {
            brotli.Write(json);
        }

        return ShareCodePrefix + Base64Url.EncodeToString(compressed.ToArray());
    }

    public static BingoTemplate FromShareCode(string shareCode)
    {
        string code = shareCode.Trim();
        if (!code.StartsWith(ShareCodePrefix, StringComparison.OrdinalIgnoreCase))
            throw new BingoFormatException("This is not a Nectar bingo code. It should start with \"NECTAR-BINGO:\".");

        try
        {
            byte[] compressed = Base64Url.DecodeFromChars(code.AsSpan(ShareCodePrefix.Length));

            using BrotliStream brotli = new(new MemoryStream(compressed), CompressionMode.Decompress);
            using MemoryStream json = new();
            byte[] buffer = new byte[16 * 1024];
            int read;
            while ((read = brotli.Read(buffer)) > 0)
            {
                if (json.Length + read > MaximumShareCodeJsonBytes)
                    throw new BingoFormatException("This bingo code is too large to be a board.");

                json.Write(buffer, 0, read);
            }

            return ReadTemplate(Encoding.UTF8.GetString(json.ToArray()));
        }
        catch (Exception exception) when (exception is FormatException or InvalidDataException)
        {
            throw new BingoFormatException("This bingo code is incomplete or damaged. Copy the whole code and try again.", exception);
        }
    }

    private static JsonSerializerOptions CreateOptions(bool writeIndented) => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = writeIndented,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Shared boards may be edited by hand, so "type" does not have to come first in a rule.
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    // Reads only "format" and "formatVersion" first, so the player gets a clear message instead of a parse error
    // when they open the wrong kind of file or one made by a newer Nectar.
    private static void CheckFormat(string json, string expectedFormat, int supportedVersion)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            string? format = root.ValueKind == JsonValueKind.Object &&
                             root.TryGetProperty("format", out JsonElement formatElement) &&
                             formatElement.ValueKind == JsonValueKind.String
                ? formatElement.GetString()
                : null;

            if (format != expectedFormat)
            {
                throw new BingoFormatException(format switch
                {
                    BingoTemplate.FormatName => "This is a shared bingo board, not a saved one. Import it instead.",
                    BingoSave.FormatName => "This is someone's saved progress, not a shared board. Ask them to export the board.",
                    _ => "This is not a Nectar bingo board."
                });
            }

            if (root.TryGetProperty("formatVersion", out JsonElement versionElement) &&
                versionElement.TryGetInt32(out int version) &&
                version > supportedVersion)
            {
                throw new BingoFormatException("This board was made with a newer version of Nectar. Update Nectar to open it.");
            }
        }
        catch (JsonException exception)
        {
            throw new BingoFormatException("This file is damaged or is not a Nectar bingo board.", exception);
        }
    }

    private static T Deserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, FileOptions)
                   ?? throw new BingoFormatException("This file is empty.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // Usually a rule "type" this version does not know, from a board made with a newer Nectar.
            throw new BingoFormatException(
                "This board could not be read. It may be damaged or use rules from a newer version of Nectar.",
                exception);
        }
    }

    private static void ValidateTemplate(BingoTemplate template)
    {
        if (template.Id == Guid.Empty)
            throw new BingoFormatException("The board has no id.");

        if (string.IsNullOrWhiteSpace(template.Title))
            throw new BingoFormatException("The board has no title.");

        if (template.Size is < 1 or > MaximumSize)
            throw new BingoFormatException($"A board must be between 1 and {MaximumSize} cells wide.");

        if (template.Cells.Count != template.Size * template.Size)
            throw new BingoFormatException(
                $"A {template.Size} by {template.Size} board needs {template.Size * template.Size} cells, " +
                $"but this one has {template.Cells.Count}.");

        if (template.StartsAt is { } startsAt && template.EndsAt is { } endsAt && endsAt < startsAt)
            throw new BingoFormatException("The board ends before it starts.");

        HashSet<string> cellIds = [];
        foreach (BingoTemplateCell cell in template.Cells)
        {
            if (cell is null || string.IsNullOrWhiteSpace(cell.Id) || !cellIds.Add(cell.Id))
                throw new BingoFormatException("Every cell of the board needs its own id.");

            if (string.IsNullOrWhiteSpace(cell.Title))
                throw new BingoFormatException("Every cell of the board needs a title.");

            if (cell.Rule is not null)
                ValidateRule(cell.Rule, cell.Title);
        }
    }

    // Settings a rule cannot work with are refused when the board is read, not when a game is checked.
    private static void ValidateRule(IBingoRule? rule, string cellTitle)
    {
        switch (rule)
        {
            case null:
                throw new BingoFormatException($"The cell \"{cellTitle}\" has an empty rule.");

            case TagRule tagRule when tagRule.Tags.Count == 0 || tagRule.Tags.Any(string.IsNullOrWhiteSpace):
                throw new BingoFormatException($"The cell \"{cellTitle}\" checks for tags but names none.");

            case ReleaseYearRule yearRule when yearRule.FromYear > yearRule.ToYear:
                throw new BingoFormatException($"The cell \"{cellTitle}\" has a release year range that ends before it starts.");

            case AnyOfRule anyOfRule:
                ValidateRules(anyOfRule.Rules, cellTitle);
                break;

            case AllOfRule allOfRule:
                ValidateRules(allOfRule.Rules, cellTitle);
                break;
        }
    }

    private static void ValidateRules(IReadOnlyList<IBingoRule> rules, string cellTitle)
    {
        if (rules.Count == 0)
            throw new BingoFormatException($"The cell \"{cellTitle}\" combines rules but lists none.");

        foreach (IBingoRule rule in rules)
        {
            ValidateRule(rule, cellTitle);
        }
    }
}
