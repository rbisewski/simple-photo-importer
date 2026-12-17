using Microsoft.UI.Xaml.Controls;
using PhotoImporter.App.ViewModels;

namespace PhotoImporter.App.Views;

public sealed partial class ReviewView : UserControl
{
    private readonly Func<Task> _showSettings;

    public ReviewView(ImporterViewModel viewModel, Func<Task> showSettings)
    {
        ViewModel = viewModel;
        _showSettings = showSettings;
        InitializeComponent();
    }

    public ImporterViewModel ViewModel { get; }

    public async void OpenSettings() => await _showSettings();
}
