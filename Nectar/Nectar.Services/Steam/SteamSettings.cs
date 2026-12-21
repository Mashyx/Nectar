namespace Nectar.Integrations.Steam;

/// <summary>The Steam account the user enters on the settings page.</summary>
public class SteamSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public ulong UserId { get; set; } = 0;
    public int MaxRetryCount { get; set; } = 3;
}
