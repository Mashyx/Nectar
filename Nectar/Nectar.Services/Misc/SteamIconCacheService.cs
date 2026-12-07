using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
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
            await using FileStream stream = File.OpenRead(filePath);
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
        int? decodeWidth = null,
        CancellationToken cancellationToken = default)
    {
        string kind = preferPortrait ? "portrait" : "header";
        string filePath = Path.Combine(_cacheDirectory, $"{appId}_{kind}.jpg");

        if (!File.Exists(filePath))
        {
            string primaryUrl = preferPortrait
                ? SteamArtworkUrls.GetLibraryPortraitUrl(appId)
                : SteamArtworkUrls.GetHeaderUrl(appId);
            if (appId is 1623730 or 1374490)
            {
                Console.WriteLine(primaryUrl);
            }

            byte[]? bytes = await TryDownloadBytesAsync(
                primaryUrl, cancellationToken);

            if (bytes is null)
            {
                string? fallbackUrl = await GetStoreHeaderUrlAsync(
                    appId, cancellationToken);

                if (fallbackUrl is not null && fallbackUrl != primaryUrl)
                {
                    bytes = await TryDownloadBytesAsync(
                        fallbackUrl, cancellationToken);
                }
            }

            if (bytes is null)
                return null;

            string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
            File.Move(tempPath, filePath, overwrite: true);
        }

        // Reading and decoding happen off the calling thread so a full library does not freeze the UI.
        return await Task.Run(() =>
        {
            using FileStream stream = File.OpenRead(filePath);
            return Bitmap.DecodeToWidth(stream, decodeWidth ?? (preferPortrait ? 240 : 320));
        }, cancellationToken);
    }
    
    public async Task<Bitmap?> GetHeroArtworkAsync(
        uint appId,
        int decodeWidth,
        CancellationToken cancellationToken = default)
    {
        string filePath = Path.Combine(_cacheDirectory, $"{appId}_hero.jpg");
        // Not every game has hero artwork; the marker stops a download attempt on every visit.
        string missingMarkerPath = $"{filePath}.missing";

        if (!File.Exists(filePath) && !File.Exists(missingMarkerPath))
        {
            byte[]? bytes = await TryDownloadBytesAsync(
                SteamArtworkUrls.GetLibraryHeroUrl(appId), cancellationToken);

            if (bytes is null)
            {
                await File.WriteAllBytesAsync(missingMarkerPath, [], cancellationToken);
            }
            else
            {
                string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
                await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
                File.Move(tempPath, filePath, overwrite: true);
            }
        }

        if (!File.Exists(filePath))
            return await GetCardArtworkAsync(appId, decodeWidth: decodeWidth, cancellationToken: cancellationToken);

        return await Task.Run(() =>
        {
            using FileStream stream = File.OpenRead(filePath);
            return Bitmap.DecodeToWidth(stream, decodeWidth);
        }, cancellationToken);
    }

    public async Task<Bitmap?> GetAvatarAsync(
        string? avatarUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
            return null;

        byte[]? bytes = await TryDownloadBytesAsync(avatarUrl, cancellationToken);
        if (bytes is null)
            return null;

        using MemoryStream stream = new(bytes);
        return new Bitmap(stream);
    }

    private async Task<string?> GetStoreHeaderUrlAsync(
        uint appId,
        CancellationToken cancellationToken = default)
    {
        string url =
            $"https://store.steampowered.com/api/appdetails" +
            $"?appids={appId}&filters=basic";

        try
        {
            using var response = await _httpClient.GetAsync(
                url, cancellationToken);

            if (!response.IsSuccessStatusCode)
                return null;

            string json = await response.Content.ReadAsStringAsync(
                cancellationToken);

            using var document = JsonDocument.Parse(json);

            if (!document.RootElement.TryGetProperty(
                    appId.ToString(), out var app))
                return null;

            if (!app.TryGetProperty("success", out var success) ||
                !success.GetBoolean())
                return null;

            if (!app.TryGetProperty("data", out var data))
                return null;

            if (!data.TryGetProperty("header_image", out var image))
                return null;

            return image.GetString();
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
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
        private const string BaseAppUrl = "https://cdn.cloudflare.steamstatic.com/steam/apps";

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