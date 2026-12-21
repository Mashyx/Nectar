using System.Text.Json;

namespace Nectar.Public.Services;

/// <summary>What the player chose on the Library page, kept in a small file so it is the same next time.</summary>
public sealed record LibraryPreferences(string? Tab, string? Genre, string? Sort, bool OnlyWithAchievements)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nectar",
        "library-settings.json");

    public static LibraryPreferences? Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<LibraryPreferences>(File.ReadAllText(FilePath))
                : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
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
