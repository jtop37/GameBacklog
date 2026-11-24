using System.Collections.ObjectModel;
using System.Windows.Input;
using GameBacklog.Common;
using GameBacklog.Models;
using GameBacklog.Services;

namespace GameBacklog.ViewModels;

public class MainViewModel : ObservableObject
{
    private readonly GameRepository repository;
    private int sortIndex;
    private int filterIndex;
    private string searchText = string.Empty;
    private bool reversed;

    public MainViewModel(GameRepository repository)
    {
        this.repository = repository;
        ToggleSortDirectionCommand = new Command(() =>
        {
            reversed = !reversed;
            OnPropertyChanged(nameof(SortDirectionText));
            Refresh();
        });
    }

    public ICommand ToggleSortDirectionCommand { get; }

    public string SortDirectionText => reversed ? "↑" : "↓";

    public ObservableCollection<Game> Games { get; } = new();

    public IReadOnlyList<string> SortOptions => GameSortModeExtensions.Labels;

    public int SortIndex
    {
        get => sortIndex;
        set
        {
            if (value >= 0 && SetProperty(ref sortIndex, value))
                Refresh();
        }
    }

    public IReadOnlyList<string> FilterOptions { get; } =
        new[] { "All" }.Concat(GameStatusExtensions.Labels).ToList();

    public int FilterIndex
    {
        get => filterIndex;
        set
        {
            if (value >= 0 && SetProperty(ref filterIndex, value))
                Refresh();
        }
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value ?? string.Empty))
                Refresh();
        }
    }

    public async Task LoadAsync()
    {
        await repository.LoadAsync();
        Refresh();
    }

    public string? TakeLoadError()
    {
        var error = repository.LoadError;
        repository.LoadError = null;
        return error;
    }

    private void Refresh()
    {
        IEnumerable<Game> games = repository.Games;

        if (FilterIndex > 0)
            games = games.Where(game => (int)game.Status == FilterIndex - 1);

        if (!string.IsNullOrWhiteSpace(SearchText))
            games = games.Where(game => game.Title.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase));

        Games.Clear();
        foreach (var game in ((GameSortMode)SortIndex).Apply(games, reversed))
            Games.Add(game);
    }
}
