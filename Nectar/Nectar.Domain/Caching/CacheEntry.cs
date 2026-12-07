namespace Nectar.Domain.Caching;

public class CacheEntry
{
    public string Key { get; set; } = string.Empty;
    public string JsonData { get; set; } = string.Empty;
    public DateTimeOffset CachedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}