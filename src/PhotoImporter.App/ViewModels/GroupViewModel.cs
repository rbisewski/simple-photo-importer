using System.Globalization;

namespace PhotoImporter.App.ViewModels;

public sealed class GroupViewModel : ObservableObject
{
    private const int PreviewCount = 8;

    private readonly Action _selectionChanged;
    private readonly Action<ItemViewModel> _requestThumbnail;
    private string _name;
    private bool _isExpanded;

    public GroupViewModel(IReadOnlyList<ItemViewModel> items, string name, Action selectionChanged, Action<ItemViewModel> requestThumbnail)
    {
        Items = items;
        Preview = items.Take(PreviewCount).ToList();
        _name = name;
        _selectionChanged = selectionChanged;
        _requestThumbnail = requestThumbnail;

        foreach (var item in items) item.Group = this;
        foreach (var item in Preview) requestThumbnail(item);

        DateText = FormatRange(items[0].Item.Taken, items[^1].Item.Taken);
        CountText = items.Count == 1 ? "1 item" : $"{items.Count} items";
    }

    public IReadOnlyList<ItemViewModel> Items { get; }

    public IReadOnlyList<ItemViewModel> Preview { get; }

    public bool HasMore => Items.Count > PreviewCount;

    public string DateText { get; }

    public string CountText { get; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (!Set(ref _isExpanded, value)) return;
            OnPropertyChanged(nameof(IsCollapsed));
            OnPropertyChanged(nameof(ExpandText));
            if (value)
            {
                foreach (var item in Items) _requestThumbnail(item);
            }
        }
    }

    public bool IsCollapsed => !_isExpanded;

    public string ExpandText => _isExpanded ? "Show fewer" : $"View all {Items.Count} items";

    public void ToggleExpanded() => IsExpanded = !IsExpanded;

    /// <summary>True when every item is selected, false when none are, null when some are.</summary>
    public bool? IsChecked
    {
        get
        {
            var selected = Items.Count(i => i.IsSelected);
            return selected == Items.Count ? true : selected == 0 ? false : null;
        }
        set
        {
            if (value is not bool select) return;
            foreach (var item in Items) item.IsSelected = select;
        }
    }

    internal void OnItemSelectionChanged()
    {
        OnPropertyChanged(nameof(IsChecked));
        _selectionChanged();
    }

    private static string FormatRange(DateTime first, DateTime last)
    {
        var culture = CultureInfo.CurrentCulture;
        if (first.Date == last.Date)
        {
            var day = first.ToString("D", culture);
            return first == last ? $"{day}, {first.ToString("t", culture)}" : $"{day}, {first.ToString("t", culture)} – {last.ToString("t", culture)}";
        }
        return $"{first.ToString("d", culture)} – {last.ToString("d", culture)}";
    }
}
