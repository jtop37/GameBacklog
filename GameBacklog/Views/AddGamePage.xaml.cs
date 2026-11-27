using GameBacklog.Services;
using GameBacklog.ViewModels;

namespace GameBacklog.Views;

[QueryProperty(nameof(GameId), "id")]
public partial class AddGamePage : ContentPage
{
    private readonly AddGameViewModel viewModel;

    public AddGamePage(AddGameViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    public string GameId
    {
        set
        {
            if (Guid.TryParse(value, out var id))
                _ = viewModel.LoadAsync(id);
        }
    }

    private async void OnSteamResultTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: SteamSearchResult result })
            await viewModel.SelectSteamResultAsync(result);
    }
}
