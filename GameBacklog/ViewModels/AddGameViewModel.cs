using System.Windows.Input;
using GameBacklog.Common;
using GameBacklog.Models;
using GameBacklog.Services;

namespace GameBacklog.ViewModels;

public class AddGameViewModel : ObservableObject
{
    private readonly GameRepository repository;
    private Game? editedGame;
    private string title = string.Empty;
    private string? platform;
    private string yearText = DateTime.Now.Year.ToString();
    private string? imagePath;
    private string errorMessage = string.Empty;
    private int statusIndex;
    private double ratingValue;

    public AddGameViewModel(GameRepository repository)
    {
        this.repository = repository;
        SaveCommand = new Command(async () => await SaveAsync());
        PickImageCommand = new Command(async () => await PickImageAsync());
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
            editedGame.ImagePath = ImagePath;
            editedGame.Status = (GameStatus)Math.Max(StatusIndex, 0);
            editedGame.Rating = (int)RatingValue;
            await repository.SaveAsync(editedGame);
        }
        else
        {
            await repository.AddAsync(new Game
            {
                Title = Title.Trim(),
                Platform = Platform ?? "Other",
                Year = year,
                ImagePath = ImagePath,
                Status = (GameStatus)Math.Max(StatusIndex, 0),
                Rating = (int)RatingValue
            });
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

        var coversDirectory = Path.Combine(FileSystem.AppDataDirectory, "covers");
        Directory.CreateDirectory(coversDirectory);

        var targetPath = Path.Combine(coversDirectory, $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}");

        await using (var source = await file.OpenReadAsync())
        await using (var target = File.Create(targetPath))
        {
            await source.CopyToAsync(target);
        }

        ImagePath = targetPath;
    }
}
