using System.Text.Json;
using GameBacklog.Common;
using GameBacklog.Services;

namespace GameBacklog.ViewModels;

public class SettingsViewModel : ObservableObject
{
    private static readonly FilePickerFileType JsonFileType = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.WinUI] = new[] { ".json" },
        [DevicePlatform.Android] = new[] { "application/json" },
        [DevicePlatform.iOS] = new[] { "public.json" },
        [DevicePlatform.MacCatalyst] = new[] { "public.json" }
    });

    private readonly GameRepository repository;
    private readonly SteamService steam;
    private string statusMessage = string.Empty;
    private string steamApiKey;

    public SettingsViewModel(GameRepository repository, SteamService steam)
    {
        this.repository = repository;
        this.steam = steam;
        steamApiKey = steam.ApiKey;
    }

    public string SteamApiKey
    {
        get => steamApiKey;
        set
        {
            if (SetProperty(ref steamApiKey, value ?? string.Empty))
                steam.ApiKey = steamApiKey;
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        set => SetProperty(ref statusMessage, value);
    }

    public async Task ExportAsync()
    {
        var directory = Path.Combine(FileSystem.AppDataDirectory, "exports");
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, $"gamebacklog-{DateTime.Now:yyyy-MM-dd-HHmm}.json");
        await repository.ExportAsync(path);
        StatusMessage = $"Library exported to {path}";

        try
        {
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Export library",
                File = new ShareFile(path)
            });
        }
        catch (Exception)
        {
        }
    }

    public async Task ImportAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Select exported library",
            FileTypes = JsonFileType
        });

        if (file is null)
            return;

        try
        {
            await using var stream = await file.OpenReadAsync();
            var added = await repository.ImportAsync(stream);
            StatusMessage = added == 1 ? "Imported 1 game." : $"Imported {added} games.";
        }
        catch (JsonException)
        {
            StatusMessage = "This file is not a valid library export.";
        }
    }
}
