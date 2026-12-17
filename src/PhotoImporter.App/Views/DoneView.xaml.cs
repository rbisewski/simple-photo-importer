using Microsoft.UI.Xaml.Controls;
using PhotoImporter.App.ViewModels;

namespace PhotoImporter.App.Views;

public sealed partial class DoneView : UserControl
{
    public DoneView(ImporterViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public ImporterViewModel ViewModel { get; }
}
