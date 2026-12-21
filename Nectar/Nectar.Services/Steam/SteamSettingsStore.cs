using System.Text.Json;

namespace Nectar.Integrations.Steam;

/// <summary>Keeps the Steam account the user entered on the settings page, saved in the local application data folder.</summary>
public sealed class SteamSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _filePath;

    public SteamSettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nectar",
            "settings.json");

        Current = Load() ?? new SteamSettings();
    }

    public event EventHandler? Changed;

    public SteamSettings Current { get; private set; }

    public bool HasAccount => !string.IsNullOrWhiteSpace(Current.ApiKey) && Current.UserId != 0;

    public async Task SaveAsync(string apiKey, ulong userId)
    {
        SteamSettings settings = new()
        {
            ApiKey = apiKey,
            UserId = userId,
            MaxRetryCount = Current.MaxRetryCount
        };

        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        string temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);

        Current = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Forgets the saved account, so Nectar is back to how it was before a key and profile were entered.</summary>
    public void Clear()
    {
        if (File.Exists(_filePath))
            File.Delete(_filePath);

        Current = new SteamSettings { MaxRetryCount = Current.MaxRetryCount };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private SteamSettings? Load()
    {
        if (!File.Exists(_filePath))
            return null;

        try
        {
            return JsonSerializer.Deserialize<SteamSettings>(File.ReadAllText(_filePath));
        }
        catch (JsonException exception)
        {
            Console.WriteLine(exception);
            return null;
        }
    }
}
