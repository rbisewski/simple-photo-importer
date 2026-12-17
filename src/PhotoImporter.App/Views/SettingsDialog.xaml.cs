using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PhotoImporter.Core;
using Windows.Storage.Pickers;

namespace PhotoImporter.App.Views;

/// <summary>"More options": the classic importer's Import Settings dialog.</summary>
public sealed partial class SettingsDialog : ContentDialog
{
    private static readonly (FolderNameFormat Value, string Label)[] FolderNames =
    [
        (FolderNameFormat.DateImportedAndName, "Date imported + Name"),
        (FolderNameFormat.DateTakenAndName, "Date taken + Name"),
        (FolderNameFormat.DateTakenRangeAndName, "Date taken range + Name"),
        (FolderNameFormat.NameAndDateTaken, "Name + Date taken"),
        (FolderNameFormat.Name, "Name"),
        (FolderNameFormat.None, "(None)"),
    ];

    private static readonly (FileNameFormat Value, string Label)[] FileNames =
    [
        (FileNameFormat.OriginalFileName, "Original file name"),
        (FileNameFormat.Name, "Name + sequence number"),
        (FileNameFormat.NameAndOriginalFileName, "Name + Original file name"),
    ];

    private readonly Window _owner;

    public SettingsDialog(Window owner, ImportSettings settings)
    {
        _owner = owner;
        Result = settings;
        InitializeComponent();

        PhotosFolderBox.Text = settings.PhotosFolder;
        VideosFolderBox.Text = settings.VideosFolder;
        FolderNameBox.ItemsSource = FolderNames.Select(f => f.Label).ToList();
        FolderNameBox.SelectedIndex = Array.FindIndex(FolderNames, f => f.Value == settings.FolderName);
        FileNameBox.ItemsSource = FileNames.Select(f => f.Label).ToList();
        FileNameBox.SelectedIndex = Array.FindIndex(FileNames, f => f.Value == settings.FileName);
        OnlyNewBox.IsChecked = settings.ImportOnlyNew;
        EraseBox.IsChecked = settings.DeleteAfterImport;
        OpenFolderBox.IsChecked = settings.OpenFolderAfterImport;
        UpdateExample();
    }

    /// <summary>The edited copy; only meaningful after the dialog returned Primary.</summary>
    public ImportSettings Result { get; }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        Result.PhotosFolder = PhotosFolderBox.Text;
        Result.VideosFolder = VideosFolderBox.Text;
        Result.FolderName = SelectedFolderName;
        Result.FileName = SelectedFileName;
        Result.ImportOnlyNew = OnlyNewBox.IsChecked == true;
        Result.DeleteAfterImport = EraseBox.IsChecked == true;
        Result.OpenFolderAfterImport = OpenFolderBox.IsChecked == true;
    }

    private FolderNameFormat SelectedFolderName => FolderNames[Math.Max(0, FolderNameBox.SelectedIndex)].Value;

    private FileNameFormat SelectedFileName => FileNames[Math.Max(0, FileNameBox.SelectedIndex)].Value;

    private async void OnBrowsePhotos(object sender, RoutedEventArgs e) => await BrowseAsync(PhotosFolderBox, PickerLocationId.PicturesLibrary);

    private async void OnBrowseVideos(object sender, RoutedEventArgs e) => await BrowseAsync(VideosFolderBox, PickerLocationId.VideosLibrary);

    private async Task BrowseAsync(TextBox target, PickerLocationId start)
    {
        var picker = new FolderPicker { SuggestedStartLocation = start };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(_owner));

        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;
        target.Text = folder.Path;
        UpdateExample();
    }

    private void OnNamingChanged(object sender, SelectionChangedEventArgs e) => UpdateExample();

    private void UpdateExample()
    {
        var taken = DateTime.Today.AddHours(10);
        const string name = "Birthday";
        var folder = ImportPaths.FolderName(SelectedFolderName, name, DateTime.Today, taken, taken.AddDays(1));
        var file = ImportPaths.FileName(SelectedFileName, name, $"IMG_{taken:yyyyMMdd_HHmmss}.jpg", 1, 24);
        ExampleText.Text = $"Example: {Path.Combine(PhotosFolderBox.Text, folder, file)}";
    }
}
