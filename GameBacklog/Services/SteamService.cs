using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameBacklog.Services;

public record SteamSearchResult(int AppId, string Name, string ImageUrl);

public record SteamGameDetails(int AppId, string Name, int? Year, string? HeaderImageUrl);

public record SteamAchievement(string Name, string Description);

public class SteamService
{
    private const string ApiKeyPreference = "steam_api_key";

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public string ApiKey
    {
        get => Preferences.Default.Get(ApiKeyPreference, string.Empty);
        set => Preferences.Default.Set(ApiKeyPreference, value.Trim());
    }

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    public SteamService()
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GameBacklog/1.2");
    }

    public async Task<IReadOnlyList<SteamSearchResult>> SearchAsync(string term)
    {
        var url = $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(term)}&l=english&cc=US";
        using var document = JsonDocument.Parse(await http.GetStringAsync(url));

        if (!document.RootElement.TryGetProperty("items", out var items))
            return Array.Empty<SteamSearchResult>();

        return items.EnumerateArray()
            .Where(item => item.TryGetProperty("type", out var type) && type.GetString() == "app")
            .Select(item => new SteamSearchResult(
                item.GetProperty("id").GetInt32(),
                item.GetProperty("name").GetString() ?? string.Empty,
                item.TryGetProperty("tiny_image", out var image) ? image.GetString() ?? string.Empty : string.Empty))
            .ToList();
    }

    public async Task<SteamGameDetails?> GetDetailsAsync(int appId)
    {
        var url = $"https://store.steampowered.com/api/appdetails?appids={appId}&filters=basic,release_date&l=english";
        using var document = JsonDocument.Parse(await http.GetStringAsync(url));

        if (!document.RootElement.TryGetProperty(appId.ToString(), out var entry) ||
            !entry.TryGetProperty("success", out var success) || !success.GetBoolean() ||
            !entry.TryGetProperty("data", out var data))
            return null;

        var name = data.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
        var header = data.TryGetProperty("header_image", out var headerElement) ? headerElement.GetString() : null;

        int? year = null;
        if (data.TryGetProperty("release_date", out var release) &&
            release.TryGetProperty("date", out var date))
            year = ParseYear(date.GetString());

        return new SteamGameDetails(appId, name ?? string.Empty, year, header);
    }

    public static int? ParseYear(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
            return null;

        var match = Regex.Match(date, @"\b(19|20)\d{2}\b");
        return match.Success ? int.Parse(match.Value, CultureInfo.InvariantCulture) : null;
    }

    public async Task<IReadOnlyList<SteamAchievement>> GetAchievementsAsync(int appId)
    {
        if (!HasApiKey)
            return Array.Empty<SteamAchievement>();

        var url = $"https://api.steampowered.com/ISteamUserStats/GetSchemaForGame/v2/?key={Uri.EscapeDataString(ApiKey)}&appid={appId}&l=english";
        using var response = await http.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            return Array.Empty<SteamAchievement>();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        if (!document.RootElement.TryGetProperty("game", out var game) ||
            !game.TryGetProperty("availableGameStats", out var stats) ||
            !stats.TryGetProperty("achievements", out var achievements))
            return Array.Empty<SteamAchievement>();

        return achievements.EnumerateArray()
            .Select(achievement => new SteamAchievement(
                achievement.TryGetProperty("displayName", out var name) ? name.GetString() ?? string.Empty : string.Empty,
                achievement.TryGetProperty("description", out var description) ? description.GetString() ?? string.Empty : string.Empty))
            .Where(achievement => achievement.Name.Length > 0)
            .ToList();
    }

    public async Task<string?> DownloadCoverAsync(int appId, string? fallbackUrl)
    {
        var urls = new[]
        {
            $"https://shared.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900.jpg",
            fallbackUrl
        };

        foreach (var url in urls.Where(url => !string.IsNullOrEmpty(url)))
        {
            using var response = await http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
                continue;

            await using var stream = await response.Content.ReadAsStreamAsync();
            return await CoverStorage.SaveAsync(stream, ".jpg");
        }

        return null;
    }
}
