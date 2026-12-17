using System.Globalization;
using Microsoft.UI.Xaml.Media;
using PhotoImporter.Core;

namespace PhotoImporter.App.ViewModels;

public sealed class ItemViewModel(MediaItem item) : ObservableObject
{
    // Nothing is preselected in the review: the user ticks what to import rather than unticking what not to.
    private bool _isSelected;
    private ImageSource? _thumbnail;

    public MediaItem Item { get; } = item;

    public bool IsVideo => Item.Kind == MediaKind.Video;

    public string ToolTip { get; } = $"{item.Name}\n{item.Taken.ToString("g", CultureInfo.CurrentCulture)}\n{FormatSize(item.Size)}";

    internal GroupViewModel? Group { get; set; }

    internal bool ThumbnailRequested { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!Set(ref _isSelected, value)) return;
            OnPropertyChanged(nameof(IsChecked));
            Group?.OnItemSelectionChanged();
        }
    }

    /// <summary>CheckBox.IsChecked is bool?; this keeps the x:Bind two-way binding type-exact.</summary>
    public bool? IsChecked
    {
        get => IsSelected;
        set => IsSelected = value == true;
    }

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        set
        {
            if (Set(ref _thumbnail, value)) OnPropertyChanged(nameof(HasNoThumbnail));
        }
    }

    public bool HasNoThumbnail => _thumbnail is null;

    private static string FormatSize(ulong bytes) => bytes switch
    {
        >= 1UL << 30 => $"{bytes / (double)(1UL << 30):0.0} GB",
        >= 1UL << 20 => $"{bytes / (double)(1UL << 20):0.0} MB",
        _ => $"{Math.Max(1, bytes / 1024):0} KB",
    };
}
