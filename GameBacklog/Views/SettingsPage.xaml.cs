using GameBacklog.ViewModels;

namespace GameBacklog.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    private async void OnExportClicked(object? sender, EventArgs e) =>
        await viewModel.ExportAsync();

    private async void OnImportClicked(object? sender, EventArgs e) =>
        await viewModel.ImportAsync();
}
