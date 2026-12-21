using System.Text.Json;

namespace Nectar.Public.Services;

/// <summary>What the player chose on the bingo page, kept in a small file so it is the same next time.</summary>
public sealed record BingoPreferences(bool ShowBingoHighlight = true)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nectar",
        "bingo-settings.json");

    public static BingoPreferences Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<BingoPreferences>(File.ReadAllText(FilePath)) ?? new BingoPreferences()
                : new BingoPreferences();
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return new BingoPreferences();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string tempPath = $"{FilePath}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(this, Options));
            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine(exception);
        }
    }
}
