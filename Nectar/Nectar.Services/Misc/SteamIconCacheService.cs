using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Nectar.Services.Misc;

public sealed class SteamIconCacheService
{
    private readonly HttpClient _httpClient;
    private readonly string _cacheDirectory;

    public SteamIconCacheService(HttpClient httpClient, string? cacheDirectory = null)
    {
        _httpClient = httpClient;
        _cacheDirectory = cacheDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nectar",
            "IconCache");

        Directory.CreateDirectory(_cacheDirectory);
    }

    public string GetCacheFilePath(uint appId, string iconHash)
    {
        // Sanitize hash just in case, though Steam icon hashes are hex strings
        string safeHash = string.Concat(iconHash.Where(char.IsLetterOrDigit));
        return Path.Combine(_cacheDirectory, $"{appId}_{safeHash}.jpg");
    }

    public async Task<Bitmap?> GetGameIconAsync(
        uint appId,
        string? iconHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(iconHash))
            return null;

        string filePath = GetCacheFilePath(appId, iconHash);

        try
        {
            if (!File.Exists(filePath))
            {
                string url = $"https://media.steampowered.com/steamcommunity/public/images/apps/{appId}/{iconHash}.jpg";
                byte[] bytes = await _httpClient.GetByteArrayAsync(url, cancellationToken);

                // Write to a temp file and move so partial downloads never corrupt the cache
                string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
                await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
                File.Move(tempPath, filePath, overwrite: true);
            }

            // Open a read stream and construct Avalonia Bitmap
            await using var stream = File.OpenRead(filePath);
            return new Bitmap(stream);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }
    
    public async Task<Bitmap?> GetCardArtworkAsync(
        uint appId,
        bool preferPortrait = false,
        CancellationToken cancellationToken = default)
    {
        string kind = preferPortrait ? "portrait" : "header";
        string filePath = Path.Combine(_cacheDirectory, $"{appId}_{kind}.jpg");

        if (!File.Exists(filePath))
        {
            string primaryUrl = preferPortrait
                ? SteamArtworkUrls.GetLibraryPortraitUrl(appId)
                : SteamArtworkUrls.GetHeaderUrl(appId);

            byte[]? bytes = await TryDownloadBytesAsync(primaryUrl, cancellationToken)
                            ?? await TryDownloadBytesAsync(SteamArtworkUrls.GetHeaderUrl(appId), cancellationToken);

            if (bytes is null)
                return null;

            string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
            File.Move(tempPath, filePath, overwrite: true);
        }

        await using var stream = File.OpenRead(filePath);
        return Bitmap.DecodeToWidth(stream, preferPortrait ? 240 : 320);
    }

    private async Task<byte[]?> TryDownloadBytesAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.GetByteArrayAsync(url, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
    
    
    public static class SteamArtworkUrls
    {
        private const string BaseAppUrl = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps";

        public static string GetHeaderUrl(uint appId) =>
            $"{BaseAppUrl}/{appId}/header.jpg";

        public static string GetCapsule616x353Url(uint appId) =>
            $"{BaseAppUrl}/{appId}/capsule_616x353.jpg";

        public static string GetLibraryPortraitUrl(uint appId, bool highRes = false) =>
            highRes
                ? $"{BaseAppUrl}/{appId}/library_600x900_2x.jpg"
                : $"{BaseAppUrl}/{appId}/library_600x900.jpg";

        public static string GetLibraryHeroUrl(uint appId) =>
            $"{BaseAppUrl}/{appId}/library_hero.jpg";
    }
}