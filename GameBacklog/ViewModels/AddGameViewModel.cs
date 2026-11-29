using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using GameBacklog.Common;
using GameBacklog.Models;
using GameBacklog.Services;

namespace GameBacklog.ViewModels;

public class AddGameViewModel : ObservableObject
{
    private readonly GameRepository repository;
    private readonly SteamService steam;
    private Game? editedGame;
    private int? steamAppId;
    private IReadOnlyList<SteamAchievement> steamAchievements = Array.Empty<SteamAchievement>();
    private string steamQuery = string.Empty;
    private string steamMessage = string.Empty;
    private bool isSearchingSteam;
    private string title = string.Empty;
    private string? platform;
    private string yearText = DateTime.Now.Year.ToString();
    private string? imagePath;
    private string errorMessage = string.Empty;
    private int statusIndex;
    private double ratingValue;

    public AddGameViewModel(GameRepository repository, SteamService steam)
    {
        this.repository = repository;
        this.steam = steam;
        SaveCommand = new Command(async () => await SaveAsync());
        PickImageCommand = new Command(async () => await PickImageAsync());
        SearchSteamCommand = new Command(async () => await SearchSteamAsync());
    }

    public ICommand SearchSteamCommand { get; }

    public ObservableCollection<SteamSearchResult> SteamResults { get; } = new();

    public string SteamQuery
    {
        get => steamQuery;
        set => SetProperty(ref steamQuery, value);
    }

    public string SteamMessage
    {
        get => steamMessage;
        set => SetProperty(ref steamMessage, value);
    }

    public bool IsSearchingSteam
    {
        get => isSearchingSteam;
        set => SetProperty(ref isSearchingSteam, value);
    }

    public async Task SearchSteamAsync()
    {
        if (string.IsNullOrWhiteSpace(SteamQuery))
            return;

        IsSearchingSteam = true;
        SteamMessage = string.Empty;
        SteamResults.Clear();

        try
        {
            var results = await steam.SearchAsync(SteamQuery.Trim());
            foreach (var result in results.Take(10))
                SteamResults.Add(result);

            if (SteamResults.Count == 0)
                SteamMessage = "No games found on Steam.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            SteamMessage = "Could not reach Steam. Check your internet connection.";
        }
        finally
        {
            IsSearchingSteam = false;
        }
    }

    public async Task SelectSteamResultAsync(SteamSearchResult result)
    {
        IsSearchingSteam = true;
        SteamResults.Clear();

        try
        {
            var details = await steam.GetDetailsAsync(result.AppId);

            steamAppId = result.AppId;
            Title = details?.Name is { Length: > 0 } name ? name : result.Name;
            Platform = "PC";
            if (details?.Year is { } year)
                YearText = year.ToString();

            if (await steam.DownloadCoverAsync(result.AppId, details?.HeaderImageUrl) is { } cover)
                SetCover(cover);

            steamAchievements = await steam.GetAchievementsAsync(result.AppId);

            SteamMessage = steamAchievements.Count > 0
                ? $"Filled in from Steam: {Title} ({steamAchievements.Count} achievements)"
                : $"Filled in from Steam: {Title}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            SteamMessage = "Could not load details from Steam. You can still fill in the game manually.";
        }
        finally
        {
            IsSearchingSteam = false;
        }
    }

    public IReadOnlyList<string> Platforms { get; } = new[]
    {
        "PC",
        "PlayStation 5",
        "PlayStation 4",
        "Xbox Series X|S",
        "Xbox One",
        "Nintendo Switch",
        "Nintendo Switch 2",
        "Steam Deck",
        "Other"
    };

    public ICommand SaveCommand { get; }

    public ICommand PickImageCommand { get; }

    public bool IsEditing => editedGame is not null;

    public string PageTitle => IsEditing ? "Edit game" : "Add game";

    public string SaveButtonText => IsEditing ? "Save changes" : "Save game";

    public string ErrorMessage
    {
        get => errorMessage;
        set => SetProperty(ref errorMessage, value);
    }

    public string? ImagePath
    {
        get => imagePath;
        set => SetProperty(ref imagePath, value);
    }

    public string Title
    {
        get => title;
        set => SetProperty(ref title, value);
    }

    public string? Platform
    {
        get => platform;
        set => SetProperty(ref platform, value);
    }

    public string YearText
    {
        get => yearText;
        set => SetProperty(ref yearText, value);
    }

    public IReadOnlyList<string> StatusOptions => GameStatusExtensions.Labels;

    public int StatusIndex
    {
        get => statusIndex;
        set => SetProperty(ref statusIndex, value);
    }

    public double RatingValue
    {
        get => ratingValue;
        set
        {
            if (SetProperty(ref ratingValue, value))
                OnPropertyChanged(nameof(RatingText));
        }
    }

    public string RatingText => RatingValue > 0 ? $"{RatingValue:0}/10" : "Not rated";

    public async Task LoadAsync(Guid id)
    {
        await repository.LoadAsync();
        editedGame = repository.Find(id);
        if (editedGame is null)
            return;

        Title = editedGame.Title;
        Platform = Platforms.Contains(editedGame.Platform) ? editedGame.Platform : "Other";
        YearText = editedGame.Year.ToString();
        ImagePath = editedGame.ImagePath;
        StatusIndex = (int)editedGame.Status;
        RatingValue = editedGame.Rating;

        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(SaveButtonText));
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "Title is required.";
            return;
        }

        if (!int.TryParse(YearText, out var year) || year < 1950 || year > DateTime.Now.Year + 1)
        {
            ErrorMessage = "Enter a valid release year.";
            return;
        }

        ErrorMessage = string.Empty;

        if (editedGame is not null)
        {
            editedGame.Title = Title.Trim();
            editedGame.Platform = Platform ?? "Other";
            editedGame.Year = year;
            if (editedGame.ImagePath != ImagePath)
                CoverStorage.Delete(editedGame.ImagePath);
            editedGame.ImagePath = ImagePath;
            editedGame.Status = (GameStatus)Math.Max(StatusIndex, 0);
            editedGame.Rating = (int)RatingValue;
            editedGame.SteamAppId = steamAppId ?? editedGame.SteamAppId;
            AddSteamAchievements(editedGame);
            await repository.SaveAsync(editedGame);
        }
        else
        {
            var game = new Game
            {
                Title = Title.Trim(),
                Platform = Platform ?? "Other",
                Year = year,
                ImagePath = ImagePath,
                Status = (GameStatus)Math.Max(StatusIndex, 0),
                Rating = (int)RatingValue,
                SteamAppId = steamAppId
            };

            AddSteamAchievements(game);
            await repository.AddAsync(game);
        }

        await Shell.Current.GoToAsync("..");
    }

    private async Task PickImageAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Select cover image",
            FileTypes = FilePickerFileType.Images
        });

        if (file is null)
            return;

        await using var source = await file.OpenReadAsync();
        SetCover(await CoverStorage.SaveAsync(source, Path.GetExtension(file.FileName)));
    }

    private void AddSteamAchievements(Game game)
    {
        foreach (var achievement in steamAchievements)
        {
            if (game.Achievements.Any(existing => existing.Name == achievement.Name))
                continue;

            game.Achievements.Add(new Achievement
            {
                GameId = game.Id,
                Name = achievement.Name,
                Description = achievement.Description
            });
        }

        game.NotifyAchievementsChanged();
    }

    private void SetCover(string path)
    {
        if (ImagePath != editedGame?.ImagePath)
            CoverStorage.Delete(ImagePath);

        ImagePath = path;
    }
}
