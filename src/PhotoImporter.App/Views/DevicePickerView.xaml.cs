using Microsoft.UI.Xaml.Controls;
using PhotoImporter.App.ViewModels;
using PhotoImporter.Wpd;

namespace PhotoImporter.App.Views;

public sealed partial class DevicePickerView : UserControl
{
    public DevicePickerView(ImporterViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public ImporterViewModel ViewModel { get; }

    private void OnDeviceClick(object sender, ItemClickEventArgs e) => ViewModel.ChooseDevice((DeviceDescriptor)e.ClickedItem);
}
