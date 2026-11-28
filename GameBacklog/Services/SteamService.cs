using System.Globalization;
using System.Text.Json;

namespace GameBacklog.Services;

public record SteamSearchResult(int AppId, string Name, string ImageUrl);

public record SteamGameDetails(int AppId, string Name, int? Year, string? HeaderImageUrl);

public class SteamService
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };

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
            release.TryGetProperty("date", out var date) &&
            DateTime.TryParse(date.GetString(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var released))
            year = released.Year;

        return new SteamGameDetails(appId, name ?? string.Empty, year, header);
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
