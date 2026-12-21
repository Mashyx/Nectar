using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nectar.Domain.Models;
using Nectar.Integrations.Steam;
using Steam.Models;
using Steam.Models.SteamCommunity;
using Steam.Models.SteamPlayer;
using SteamWebAPI2.Interfaces;
using SteamWebAPI2.Utilities;

namespace Nectar.Services.Steam.API;

public class SteamApiService : ISteamApi
{
    private readonly SteamSettingsStore _settingsStore;
    private readonly HttpClient _httpClient;
    private readonly CacheService _cacheService;
    private ISteamApi _steamApiImplementation;

    private const int StoreItemBatchSize = 50;
    private static readonly TimeSpan StoreItemExpiration = TimeSpan.FromDays(30);

    // Store data is asked for often while bingo rules check a whole library, so it is also kept in memory.
    private readonly ConcurrentDictionary<uint, StoreItem> _storeItems = new();

    public SteamApiService(SteamSettingsStore settingsStore, HttpClient httpClient, CacheService cacheService)
    {
        _settingsStore = settingsStore;
        _httpClient = httpClient;
        _cacheService = cacheService;
    }

    private SteamSettings Settings => _settingsStore.Current;

    public async Task<PlayerSummaryModel?> FindPlayerProfile(string apiKey, ulong userId)
    {
        SteamUser webInterface = new SteamWebInterfaceFactory(apiKey).CreateSteamWebInterface<SteamUser>(_httpClient);
        ISteamWebResponse<PlayerSummaryModel>? response = await webInterface.GetPlayerSummaryAsync(userId);
        return response?.Data;
    }

    public async Task<ulong?> ResolveSteamId(string apiKey, string profileText)
    {
        string text = profileText.Trim().TrimEnd('/');

        Match profileLink = Regex.Match(text, @"steamcommunity\.com/profiles/(\d{17})", RegexOptions.IgnoreCase);
        if (profileLink.Success)
            text = profileLink.Groups[1].Value;

        if (text.Length == 17 && ulong.TryParse(text, out ulong steamId))
            return steamId;

        Match customLink = Regex.Match(text, @"steamcommunity\.com/id/([^/?#]+)", RegexOptions.IgnoreCase);
        string customName = customLink.Success ? customLink.Groups[1].Value : text;

        SteamUser webInterface = new SteamWebInterfaceFactory(apiKey).CreateSteamWebInterface<SteamUser>(_httpClient);

        try
        {
            ISteamWebResponse<ulong> response = await webInterface.ResolveVanityUrlAsync(customName);
            return response.Data == 0 ? null : response.Data;
        }
        catch (Exception exception) when (exception is not HttpRequestException)
        {
            // Steam reports an unknown custom name as an error instead of an empty result.
            return null;
        }
    }

    public Task ClearAccountCache() =>
        _cacheService.RemoveByKeyPrefixesAsync(["user_library", "user_achievements_", "game_achievements_"]);

    public async Task<PlayerSummaryModel> GetPlayerProfile()
    {
        SteamWebInterfaceFactory factory = GetInterfaceFactory();
        SteamUser webInterface = factory.CreateSteamWebInterface<SteamUser>(_httpClient);
        
        ISteamWebResponse<PlayerSummaryModel> response = await webInterface.GetPlayerSummaryAsync(Settings.UserId);
        return response.Data;
    }

    public async Task<List<Game>> GetUserLibrary(bool forceRefresh = false)
    {
        return await _cacheService.GetOrFetchAsync(
            key: "user_library",
            expiration: TimeSpan.FromHours(6),
            forceRefresh: forceRefresh,
            returnExpiredWhileRefreshing: true,
            fetch: async () =>
            {
                SteamWebInterfaceFactory factory = GetInterfaceFactory();

                PlayerService webInterface =
                    factory.CreateSteamWebInterface<PlayerService>(_httpClient);

                ISteamWebResponse<OwnedGamesResultModel> response =
                    await webInterface.GetOwnedGamesAsync(
                        steamId: Settings.UserId,
                        includeAppInfo: true,
                        includeFreeGames: true
                    );

                List<Game> data = new();

                foreach (OwnedGameModel game in response.Data.OwnedGames)
                {
                    data.Add(CreateGameObject(game));
                }

                return data;
            }
        );
    }
    

    public async Task<IReadOnlyDictionary<uint, CachedGameData>> GetCachedGameData(IReadOnlyCollection<uint> appIds)
    {
        Task<Dictionary<string, CachedValue<int>>> unlockedCounts =
            _cacheService.GetManyCachedAsync<int>(appIds.Select(GetUserAchievementsCacheKey));
        Task<Dictionary<string, CachedValue<int>>> totalCounts =
            _cacheService.GetManyCachedAsync<int>(appIds.Select(GetTotalAchievementsCacheKey));
        Task<Dictionary<string, CachedValue<List<string>>>> genres =
            _cacheService.GetManyCachedAsync<List<string>>(appIds.Select(GetGenresCacheKey));

        await Task.WhenAll(unlockedCounts, totalCounts, genres);

        Dictionary<uint, CachedGameData> data = new();
        foreach (uint appId in appIds)
        {
            CachedGameData gameData = new(
                unlockedCounts.Result.GetValueOrDefault(GetUserAchievementsCacheKey(appId)),
                totalCounts.Result.GetValueOrDefault(GetTotalAchievementsCacheKey(appId)),
                genres.Result.GetValueOrDefault(GetGenresCacheKey(appId)));

            if (gameData is not { UnlockedAchievements: null, TotalAchievements: null, Genres: null })
                data[appId] = gameData;
        }

        return data;
    }

    private static string GetUserAchievementsCacheKey(uint appId) => $"user_achievements_{appId}";
    private static string GetTotalAchievementsCacheKey(uint appId) => $"total_achievements_{appId}";
    private static string GetGenresCacheKey(uint appId) => $"genres_{appId}";

    public async Task<int> GetTotalAchievementsForGame(
        uint appId,
        bool forceRefresh = false)
    {
        return await _cacheService.GetOrFetchAsync(
            key: GetTotalAchievementsCacheKey(appId),
            expiration: TimeSpan.FromDays(7),
            forceRefresh: forceRefresh,
            returnExpiredWhileRefreshing: true,
            fetch: () => FetchTotalAchievementsFromSteam(appId));
    }

    private async Task<int> FetchTotalAchievementsFromSteam(uint appId)
    {
        SteamUserStats userStats = GetInterfaceFactory()
            .CreateSteamWebInterface<SteamUserStats>(_httpClient);

        ISteamWebResponse<SchemaForGameResultModel>? response =
            await userStats.GetSchemaForGameAsync(appId);

        IReadOnlyCollection<SchemaGameAchievementModel>? achievements =
            response?.Data?.AvailableGameStats?.Achievements;

        return achievements?.Count ?? 0;
    }

    public async Task<int> GetUserAchievementsForGame(
        uint appId,
        bool forceRefresh = false)
    {
        return await _cacheService.GetOrFetchAsync(
            key: GetUserAchievementsCacheKey(appId),
            expiration: TimeSpan.FromHours(1),
            forceRefresh: forceRefresh,
            returnExpiredWhileRefreshing: true,
            fetch: () => FetchUserAchievementsFromSteam(appId));
    }

    private async Task<int> FetchUserAchievementsFromSteam(uint appId)
    {
        try
        {
            SteamUserStats userStats = GetInterfaceFactory()
                .CreateSteamWebInterface<SteamUserStats>(_httpClient);

            ISteamWebResponse<PlayerAchievementResultModel>? response =
                await userStats.GetPlayerAchievementsAsync(
                    appId,
                    Settings.UserId);

            IReadOnlyCollection<PlayerAchievementModel>? achievements =
                response?.Data?.Achievements;

            return achievements?.Count(a => a.Achieved == 1) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    public Task<GameAchievementSet?> GetCachedGameAchievements(uint appId) =>
        _cacheService.GetCachedAsync<GameAchievementSet>(GetGameAchievementsCacheKey(appId));

    public async Task<GameAchievementSet> GetGameAchievements(uint appId, bool forceRefresh = false)
    {
        return await _cacheService.GetOrFetchAsync(
            key: GetGameAchievementsCacheKey(appId),
            expiration: ISteamApi.GameAchievementsCacheDuration,
            forceRefresh: forceRefresh,
            fetch: () => FetchGameAchievementsFromSteam(appId));
    }

    private static string GetGameAchievementsCacheKey(uint appId) => $"game_achievements_{appId}";

    private async Task<GameAchievementSet> FetchGameAchievementsFromSteam(uint appId)
    {
        SteamUserStats userStats = GetInterfaceFactory()
            .CreateSteamWebInterface<SteamUserStats>(_httpClient);

        Task<ISteamWebResponse<SchemaForGameResultModel>> schemaTask =
            userStats.GetSchemaForGameAsync(appId, "english");
        Task<IReadOnlyCollection<PlayerAchievementModel>> playerAchievementsTask =
            FetchPlayerAchievementsOrEmpty(userStats, appId);
        Task<IReadOnlyCollection<GlobalAchievementPercentageModel>> globalPercentagesTask =
            FetchGlobalPercentagesOrEmpty(userStats, appId);

        await Task.WhenAll(schemaTask, playerAchievementsTask, globalPercentagesTask);

        IReadOnlyCollection<SchemaGameAchievementModel> schemaAchievements =
            schemaTask.Result?.Data?.AvailableGameStats?.Achievements ?? [];

        Dictionary<string, PlayerAchievementModel> playerAchievementsByName = playerAchievementsTask.Result
            .GroupBy(achievement => achievement.APIName)
            .ToDictionary(group => group.Key, group => group.First());

        Dictionary<string, double> globalPercentagesByName = globalPercentagesTask.Result
            .GroupBy(percentage => percentage.Name)
            .ToDictionary(group => group.Key, group => group.First().Percent);

        List<GameAchievement> achievements = schemaAchievements
            .Select(schemaAchievement =>
            {
                playerAchievementsByName.TryGetValue(schemaAchievement.Name, out PlayerAchievementModel? playerAchievement);
                bool isUnlocked = playerAchievement?.Achieved == 1;

                return new GameAchievement
                {
                    ApiName = schemaAchievement.Name,
                    Name = schemaAchievement.DisplayName ?? schemaAchievement.Name,
                    Description = schemaAchievement.Description ?? string.Empty,
                    IsHidden = schemaAchievement.Hidden == 1,
                    IsUnlocked = isUnlocked,
                    UnlockedAt = isUnlocked ? new DateTimeOffset(playerAchievement!.UnlockTime, TimeSpan.Zero) : null,
                    GlobalUnlockPercentage = globalPercentagesByName.GetValueOrDefault(schemaAchievement.Name)
                };
            })
            .ToList();

        await UpdateAchievementCountCachesAsync(appId, achievements);

        return new GameAchievementSet
        {
            SyncedAt = DateTimeOffset.UtcNow,
            Achievements = achievements
        };
    }

    private async Task UpdateAchievementCountCachesAsync(uint appId, List<GameAchievement> achievements)
    {
        await _cacheService.SetAsync(
            GetUserAchievementsCacheKey(appId),
            achievements.Count(achievement => achievement.IsUnlocked),
            TimeSpan.FromHours(1));

        await _cacheService.SetAsync(
            GetTotalAchievementsCacheKey(appId),
            achievements.Count,
            TimeSpan.FromDays(7));
    }

    private async Task<IReadOnlyCollection<PlayerAchievementModel>> FetchPlayerAchievementsOrEmpty(
        SteamUserStats userStats,
        uint appId)
    {
        // Steam answers with an error for games without stats, which simply means no unlocks.
        try
        {
            ISteamWebResponse<PlayerAchievementResultModel>? response =
                await userStats.GetPlayerAchievementsAsync(appId, Settings.UserId);
            return response?.Data?.Achievements ?? [];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
        }
    }

    private static async Task<IReadOnlyCollection<GlobalAchievementPercentageModel>> FetchGlobalPercentagesOrEmpty(
        SteamUserStats userStats,
        uint appId)
    {
        try
        {
            ISteamWebResponse<IReadOnlyCollection<GlobalAchievementPercentageModel>>? response =
                await userStats.GetGlobalAchievementPercentagesForAppAsync(appId);
            return response?.Data ?? [];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
        }
    }

    public async Task<List<string>> GetGenresForGame(uint appId, bool forceRefresh = false)
    {
        try
        {
            return await _cacheService.GetOrFetchAsync(
                key: GetGenresCacheKey(appId),
                expiration: TimeSpan.FromDays(30),
                forceRefresh: forceRefresh,
                returnExpiredWhileRefreshing: true,
                fetch: () => FetchGenresFromStore(appId));
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return [];
        }
    }

    private async Task<List<string>> FetchGenresFromStore(uint appId)
    {
        string url = $"https://store.steampowered.com/api/appdetails?appids={appId}&filters=genres";

        using HttpResponseMessage response = await _httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(json);

        if (!document.RootElement.TryGetProperty(appId.ToString(), out JsonElement app) ||
            !app.TryGetProperty("data", out JsonElement data) ||
            data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("genres", out JsonElement genres))
        {
            return [];
        }

        return genres.EnumerateArray()
            .Select(genre => genre.GetProperty("description").GetString() ?? string.Empty)
            .Where(genreName => genreName.Length > 0)
            .Distinct()
            .ToList();
    }

    public async Task<StoreItem> GetStoreItem(uint appId)
    {
        IReadOnlyDictionary<uint, StoreItem> items = await GetStoreItems([appId]);
        return items.GetValueOrDefault(appId) ?? new StoreItem();
    }

    public async Task<IReadOnlyDictionary<uint, StoreItem>> GetStoreItems(
        IReadOnlyCollection<uint> appIds,
        CancellationToken cancellationToken = default)
    {
        Dictionary<uint, StoreItem> items = new();
        List<uint> notInMemory = [];

        foreach (uint appId in appIds.Distinct())
        {
            if (_storeItems.TryGetValue(appId, out StoreItem? item))
                items[appId] = item;
            else
                notInMemory.Add(appId);
        }

        if (notInMemory.Count == 0)
            return items;

        // Expired entries are used as they are and fetched again below, like the rest of the cache does.
        Dictionary<string, CachedValue<StoreItem>> cached = await _cacheService.GetManyCachedAsync<StoreItem>(
            notInMemory.Select(GetStoreItemCacheKey), cancellationToken);

        List<uint> toFetch = [];
        foreach (uint appId in notInMemory)
        {
            if (cached.TryGetValue(GetStoreItemCacheKey(appId), out CachedValue<StoreItem>? value))
            {
                items[appId] = value.Value;
                _storeItems[appId] = value.Value;
                if (value.IsFresh)
                    continue;
            }

            toFetch.Add(appId);
        }

        foreach (uint[] batch in toFetch.Chunk(StoreItemBatchSize))
        {
            try
            {
                foreach ((uint appId, StoreItem item) in await FetchStoreItems(batch, cancellationToken))
                {
                    items[appId] = item;
                    _storeItems[appId] = item;
                    await _cacheService.SetAsync(GetStoreItemCacheKey(appId), item, StoreItemExpiration, cancellationToken);
                }
            }
            catch (HttpRequestException) when (batch.All(items.ContainsKey))
            {
                // Steam could not be reached, but every game in this batch still has its expired data.
            }
        }

        return items;
    }

    private static string GetStoreItemCacheKey(uint appId) => $"store_item_{appId}";

    // One store request returns the tags, release date, developers and publishers of many games at once.
    // This service has no strict rate limit, unlike the store page API (appdetails).
    private async Task<Dictionary<uint, StoreItem>> FetchStoreItems(
        IReadOnlyCollection<uint> appIds,
        CancellationToken cancellationToken)
    {
        Dictionary<int, string> tagNames = await GetStoreTagNames();

        string request = JsonSerializer.Serialize(new
        {
            ids = appIds.Select(appId => new { appid = appId }),
            context = new { language = "english", country_code = "US" },
            data_request = new { include_tag_count = 20, include_release = true, include_basic_info = true }
        });
        string url = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" +
                     Uri.EscapeDataString(request);

        using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        using JsonDocument document = JsonDocument.Parse(json);

        // Games the store does not know get empty data, so they are not asked for again every time.
        Dictionary<uint, StoreItem> items = appIds.ToDictionary(appId => appId, _ => new StoreItem());

        if (!document.RootElement.TryGetProperty("response", out JsonElement body) ||
            !body.TryGetProperty("store_items", out JsonElement storeItems) ||
            storeItems.ValueKind != JsonValueKind.Array)
        {
            return items;
        }

        foreach (JsonElement storeItem in storeItems.EnumerateArray())
        {
            if (storeItem.TryGetProperty("appid", out JsonElement appIdElement) &&
                appIdElement.TryGetUInt32(out uint appId) &&
                items.ContainsKey(appId))
            {
                items[appId] = ReadStoreItem(storeItem, tagNames);
            }
        }

        return items;
    }

    private static StoreItem ReadStoreItem(JsonElement storeItem, Dictionary<int, string> tagNames)
    {
        // Tags come ordered by how many players applied them; the order is kept.
        List<string> tags = storeItem.TryGetProperty("tags", out JsonElement tagArray) && tagArray.ValueKind == JsonValueKind.Array
            ? tagArray.EnumerateArray()
                .Where(tag => tag.TryGetProperty("tagid", out _))
                .Select(tag => tagNames.GetValueOrDefault(tag.GetProperty("tagid").GetInt32()))
                .OfType<string>()
                .Where(name => name.Length > 0)
                .ToList()
            : [];

        DateTimeOffset? releaseDate = null;
        bool isComingSoon = false;
        if (storeItem.TryGetProperty("release", out JsonElement release) && release.ValueKind == JsonValueKind.Object)
        {
            if ((release.TryGetProperty("steam_release_date", out JsonElement date) ||
                 release.TryGetProperty("original_release_date", out date)) &&
                date.TryGetInt64(out long seconds) && seconds > 0)
            {
                releaseDate = DateTimeOffset.FromUnixTimeSeconds(seconds);
            }

            isComingSoon = release.TryGetProperty("is_coming_soon", out JsonElement comingSoon) &&
                           comingSoon.ValueKind == JsonValueKind.True;
        }

        JsonElement basicInfo = storeItem.TryGetProperty("basic_info", out JsonElement info) ? info : default;

        return new StoreItem
        {
            Tags = tags,
            ReleaseDate = releaseDate,
            IsComingSoon = isComingSoon || releaseDate > DateTimeOffset.UtcNow,
            Developers = ReadCompanyNames(basicInfo, "developers"),
            Publishers = ReadCompanyNames(basicInfo, "publishers")
        };
    }

    private static List<string> ReadCompanyNames(JsonElement basicInfo, string propertyName) =>
        basicInfo.ValueKind == JsonValueKind.Object &&
        basicInfo.TryGetProperty(propertyName, out JsonElement companies) &&
        companies.ValueKind == JsonValueKind.Array
            ? companies.EnumerateArray()
                .Select(company => company.TryGetProperty("name", out JsonElement name) ? name.GetString() : null)
                .OfType<string>()
                .Where(name => name.Length > 0)
                .ToList()
            : [];

    private async Task<Dictionary<int, string>> GetStoreTagNames()
    {
        return await _cacheService.GetOrFetchAsync(
            key: "store_tag_names",
            expiration: TimeSpan.FromDays(30),
            returnExpiredWhileRefreshing: true,
            fetch: FetchStoreTagNames);
    }

    private async Task<Dictionary<int, string>> FetchStoreTagNames()
    {
        using HttpResponseMessage response =
            await _httpClient.GetAsync("https://api.steampowered.com/IStoreService/GetTagList/v1/?language=english");
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(json);

        return document.RootElement
            .GetProperty("response")
            .GetProperty("tags")
            .EnumerateArray()
            .ToDictionary(tag => tag.GetProperty("tagid").GetInt32(), tag => tag.GetProperty("name").GetString() ?? string.Empty);
    }

    private Game CreateGameObject(OwnedGameModel ownedGameModel)
    {
        Game game = new Game()
        {
            Title = ownedGameModel.Name,
            AppId = ownedGameModel.AppId,
            PlaytimeInMinutes = (int)ownedGameModel.PlaytimeForever.TotalMinutes,
            RecentPlaytimeInMinutes = (int)(ownedGameModel.PlaytimeLastTwoWeeks?.TotalMinutes ?? 0),
            IconHash = ownedGameModel.ImgIconUrl,
        };
        return game;
    }

    private SteamWebInterfaceFactory GetInterfaceFactory()
    {
        return new SteamWebInterfaceFactory(Settings.ApiKey);
    }
}