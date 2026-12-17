using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Media;
using PhotoImporter.App.Services;
using PhotoImporter.Core;
using PhotoImporter.Wpd;

namespace PhotoImporter.App.ViewModels;

public enum ImporterStage
{
    Busy,
    ChooseDevice,
    Message,
    Found,
    Review,
    Importing,
    Done,
}

/// <summary>
/// The importer's flow: find device → scan → "N new items found" → (review groups) → import → done.
/// All members are used from the UI thread.
/// </summary>
public sealed class ImporterViewModel : ObservableObject, IDisposable
{
    private readonly string? _requestedDeviceId;
    private IPhotoDevice? _device;
    private ThumbnailLoader? _thumbnails;
    private ImportHistory? _history;
    private List<ItemViewModel> _items = [];
    private CancellationTokenSource? _operation;
    private ImportResult? _result;

    private ImporterStage _stage;
    private string _busyTitle = "";
    private string _busyDetail = "";
    private string _messageTitle = "";
    private string _messageDetail = "";
    private bool _canRetry;
    private string _deviceName = "";
    private string _foundTitle = "";
    private string _foundDetail = "";
    private int _importMode;
    private string _importName = "";
    private ObservableCollection<GroupViewModel> _groups = [];
    private string _selectionSummary = "";
    private string _progressTitle = "";
    private double _progressValue;
    private double _progressMaximum = 1;
    private ImageSource? _progressThumbnail;
    private bool _eraseAfterImport;
    private bool _canChangeErase = true;
    private string _doneTitle = "";
    private string _doneDetail = "";

    public ImporterViewModel(string? requestedDeviceId)
    {
        _requestedDeviceId = requestedDeviceId;
        Settings = ImportSettings.Load(AppPaths.SettingsFile, AppPaths.DefaultPhotosFolder, AppPaths.DefaultVideosFolder);
    }

    /// <summary>Raised when the window should close (import finished and folder opened, or user gave up).</summary>
    public event EventHandler? CloseRequested;

    public ImportSettings Settings { get; private set; }

    public ImporterStage Stage { get => _stage; private set => Set(ref _stage, value); }

    // Busy
    public string BusyTitle { get => _busyTitle; private set => Set(ref _busyTitle, value); }
    public string BusyDetail { get => _busyDetail; private set => Set(ref _busyDetail, value); }

    // ChooseDevice
    public ObservableCollection<DeviceDescriptor> Devices { get; } = [];

    // Message
    public string MessageTitle { get => _messageTitle; private set => Set(ref _messageTitle, value); }
    public string MessageDetail { get => _messageDetail; private set => Set(ref _messageDetail, value); }
    public bool CanRetry { get => _canRetry; private set => Set(ref _canRetry, value); }

    // Found
    public string DeviceName { get => _deviceName; private set => Set(ref _deviceName, value); }
    public string FoundTitle { get => _foundTitle; private set => Set(ref _foundTitle, value); }
    public string FoundDetail { get => _foundDetail; private set => Set(ref _foundDetail, value); }

    /// <summary>0 = review, organize and group first; 1 = import all new items now.</summary>
    public int ImportMode
    {
        get => _importMode;
        set
        {
            if (!Set(ref _importMode, value)) return;
            OnPropertyChanged(nameof(IsImportAllNow));
            OnPropertyChanged(nameof(ContinueText));
        }
    }

    public bool IsImportAllNow => _importMode == 1;
    public string ContinueText => IsImportAllNow ? "Import" : "Next";
    public string ImportName { get => _importName; set => Set(ref _importName, value); }

    // Review
    public ObservableCollection<GroupViewModel> Groups { get => _groups; private set => Set(ref _groups, value); }
    public string SelectionSummary { get => _selectionSummary; private set => Set(ref _selectionSummary, value); }
    public bool CanImportSelection => _items.Any(i => i.IsSelected);
    public double GroupingStepMaximum => Grouping.Steps.Count - 1;
    public string GroupingLabel => Grouping.Steps[Settings.GroupingStepIndex].Label;

    public double GroupingStep
    {
        get => Settings.GroupingStepIndex;
        set
        {
            var index = (int)Math.Round(Math.Clamp(value, 0, GroupingStepMaximum));
            if (index == Settings.GroupingStepIndex) return;
            Settings.GroupingStepIndex = index;
            OnPropertyChanged();
            OnPropertyChanged(nameof(GroupingLabel));
            BuildGroups();
        }
    }

    public bool? AllSelected
    {
        get
        {
            var selected = _items.Count(i => i.IsSelected);
            return selected == _items.Count ? true : selected == 0 ? false : null;
        }
        set
        {
            if (value is not bool select) return;
            foreach (var item in _items) item.IsSelected = select;
        }
    }

    // Importing
    public string ProgressTitle { get => _progressTitle; private set => Set(ref _progressTitle, value); }
    public double ProgressValue { get => _progressValue; private set => Set(ref _progressValue, value); }
    public double ProgressMaximum { get => _progressMaximum; private set => Set(ref _progressMaximum, value); }
    public ImageSource? ProgressThumbnail
    {
        get => _progressThumbnail;
        private set
        {
            if (Set(ref _progressThumbnail, value)) OnPropertyChanged(nameof(HasNoProgressThumbnail));
        }
    }
    public bool HasNoProgressThumbnail => _progressThumbnail is null;

    /// <summary>"Erase after importing"; read by the runner after copying, so it can change mid-import.</summary>
    public bool? EraseAfterImport
    {
        get => _eraseAfterImport;
        set => Set(ref _eraseAfterImport, value == true);
    }
    public bool CanChangeErase { get => _canChangeErase; private set => Set(ref _canChangeErase, value); }

    // Done
    public string DoneTitle { get => _doneTitle; private set => Set(ref _doneTitle, value); }
    public string DoneDetail { get => _doneDetail; private set => Set(ref _doneDetail, value); }
    public ObservableCollection<string> Problems { get; } = [];
    public bool HasProblems => Problems.Count > 0;
    public bool HasImportedFiles => _result?.ImportedFiles.Count > 0;

    public void Start() => Run(StartAsync);

    public void Retry() => Run(async () =>
    {
        CloseDevice();
        await StartAsync();
    });

    public void ChooseDevice(DeviceDescriptor device) => Run(() => OpenAsync(device));

    public void Continue()
    {
        if (IsImportAllNow)
        {
            var groups = Grouping.Split(_items.Select(i => i.Item), i => i.Taken, Grouping.Steps[Settings.GroupingStepIndex].Gap);
            Run(() => ImportAsync(groups.Select(g => new ImportGroupRequest(ImportName, g))));
            return;
        }

        BuildGroups();
        Stage = ImporterStage.Review;
    }

    public void BackToFound() => Stage = ImporterStage.Found;

    public void ImportSelection() => Run(() => ImportAsync(Groups
        .Select(g => new ImportGroupRequest(g.Name, g.Items.Where(i => i.IsSelected).Select(i => i.Item).ToList()))
        .Where(r => r.Items.Count > 0)));

    public void Cancel()
    {
        if (Stage == ImporterStage.Importing)
        {
            _operation?.Cancel();
            ProgressTitle = "Cancelling after the current item…";
            return;
        }

        _operation?.Cancel();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    public void OpenImportedFolders()
    {
        if (_result is null) return;
        var folders = _result.Folders.ToList();
        if (folders.Count == 0) return;
        foreach (var folder in folders.Count <= 2 ? folders : [AppPaths.CommonAncestor(folders)])
            AppPaths.OpenInExplorer(folder);
    }

    public void ApplySettings(ImportSettings settings)
    {
        var onlyNewChanged = settings.ImportOnlyNew != Settings.ImportOnlyNew;
        Settings = settings;
        Settings.Save(AppPaths.SettingsFile);
        OnPropertyChanged(nameof(GroupingStep));
        OnPropertyChanged(nameof(GroupingLabel));

        // "Import only new items" changes which items are offered: rescan from the top.
        if (onlyNewChanged && Stage is ImporterStage.Found or ImporterStage.Review) Retry();
    }

    public void Dispose()
    {
        _operation?.Cancel();
        CloseDevice();
    }

    private async Task StartAsync()
    {
        ShowBusy("Looking for your phone…", "");
        var devices = await Task.Run(WpdDevices.List);
        AppLog.Info($"Requested device: {_requestedDeviceId ?? "(none)"}; found {devices.Count} device(s).");

        var requested = devices.FirstOrDefault(d => DeviceIds.Same(d.Id, _requestedDeviceId));
        if (requested is not null || devices.Count == 1)
        {
            await OpenAsync(requested ?? devices[0]);
            return;
        }

        if (devices.Count == 0)
        {
            ShowMessage("No phone or camera was found",
                "Connect your phone with a USB cable and unlock it. On the phone, tap the \"USB\" notification and choose \"File transfer\" or \"PTP\".",
                canRetry: true);
            return;
        }

        Devices.Clear();
        foreach (var device in devices) Devices.Add(device);
        Stage = ImporterStage.ChooseDevice;
    }

    private async Task OpenAsync(DeviceDescriptor descriptor)
    {
        ShowBusy($"Connecting to {descriptor.Name}…", "");
        _operation = new CancellationTokenSource();
        var token = _operation.Token;

        _device = await Task.Run(() => WpdDevices.Open(descriptor.Id), token);
        DeviceName = _device.DisplayName;
        _thumbnails = new ThumbnailLoader(_device);
        var history = _history = ImportHistory.Load(ImportHistory.FileFor(AppPaths.HistoryDirectory, _device.HistoryKey));

        ShowBusy("Searching for photos and videos…", DeviceName);
        var found = new Progress<int>(count => BusyDetail = $"{count:N0} found on {DeviceName}");
        var scan = await _device.ScanAsync(found, token);

        if (scan.StorageCount == 0)
        {
            ShowMessage($"Unlock {DeviceName}",
                "The phone isn't sharing its storage. Unlock it, tap the \"USB\" notification on the phone and choose \"File transfer\", then select Try again.",
                canRetry: true);
            return;
        }

        var offered = Settings.ImportOnlyNew ? scan.Items.Where(i => !history.Contains(i)).ToList() : scan.Items.ToList();
        var skipped = scan.Items.Count - offered.Count;

        if (offered.Count == 0)
        {
            ShowMessage("No new photos or videos were found",
                scan.Items.Count == 0
                    ? $"There are no photos or videos in the DCIM, Pictures or Movies folders on {DeviceName}."
                    : $"All {scan.Items.Count:N0} photos and videos on {DeviceName} were imported before. To import them again, turn off \"Import only new items\" in More options.",
                canRetry: false);
            return;
        }

        _items = offered.OrderBy(i => i.Taken).Select(i => new ItemViewModel(i)).ToList();
        var photos = offered.Count(i => i.Kind == MediaKind.Photo);
        var videos = offered.Count - photos;
        FoundTitle = offered.Count == 1
            ? "1 new photo or video was found"
            : $"{offered.Count:N0} new photos and videos were found";
        FoundDetail = $"{Count(photos, "photo")}, {Count(videos, "video")}" + (skipped > 0 ? $" · {skipped:N0} imported before will be skipped" : "");
        Stage = ImporterStage.Found;
    }

    private void BuildGroups()
    {
        // Keep names typed into a group if it still starts with the same item after regrouping.
        var names = Groups.Where(g => !string.IsNullOrWhiteSpace(g.Name)).ToDictionary(g => g.Items[0], g => g.Name);
        var gap = Grouping.Steps[Settings.GroupingStepIndex].Gap;
        Groups = new ObservableCollection<GroupViewModel>(Grouping.Split(_items, i => i.Item.Taken, gap)
            .Select(items => new GroupViewModel(items, names.GetValueOrDefault(items[0], ""), OnSelectionChanged, RequestThumbnail)));
        OnSelectionChanged();
    }

    private void RequestThumbnail(ItemViewModel item) => _thumbnails?.Request(item);

    private void OnSelectionChanged()
    {
        var selected = _items.Count(i => i.IsSelected);
        var groups = Groups.Count(g => g.IsChecked != false);
        SelectionSummary = $"{Count(selected, "item")} in {Count(groups, "group")} selected";
        OnPropertyChanged(nameof(AllSelected));
        OnPropertyChanged(nameof(CanImportSelection));
    }

    private async Task ImportAsync(IEnumerable<ImportGroupRequest> groups)
    {
        _thumbnails?.Stop();
        Settings.Save(AppPaths.SettingsFile);

        var plan = ImportPlanner.Plan(groups, Settings, DateTime.Now);
        var viewModels = _items.ToDictionary(i => i.Item);

        EraseAfterImport = Settings.DeleteAfterImport;
        CanChangeErase = true;
        ProgressMaximum = Math.Max(1, plan.Count);
        ProgressValue = 0;
        ProgressTitle = "Preparing to import…";
        Stage = ImporterStage.Importing;

        _operation = new CancellationTokenSource();
        AppLog.Info($"Importing {plan.Count} item(s) from {DeviceName}.");
        var progress = new Progress<ImportProgress>(p =>
        {
            if (_operation.IsCancellationRequested) return;
            var erasing = p.Stage == ImportStage.Deleting;
            CanChangeErase = !erasing;
            ProgressTitle = erasing ? $"Erasing item {p.Current:N0} of {p.Total:N0} from the device" : $"Importing item {p.Current:N0} of {p.Total:N0}";
            ProgressMaximum = p.Total;
            ProgressValue = p.Current;
            ProgressThumbnail = viewModels.GetValueOrDefault(p.Item)?.Thumbnail;
        });

        var erase = false;
        _result = await ImportRunner.RunAsync(_device!, plan, _history, () => erase = _eraseAfterImport, progress, _operation.Token);
        AppLog.Info($"Import finished: {_result.ImportedFiles.Count} imported, {_result.Deleted} erased, {_result.Failures.Count} failed, cancelled={_result.Cancelled}.");
        foreach (var failure in _result.Failures) AppLog.Error($"{failure.Item.SourcePath}: {failure.Message}");

        if (!_result.Cancelled && _result.Failures.Count == 0 && Settings.OpenFolderAfterImport)
        {
            OpenImportedFolders();
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        ShowDone(_result, erase);
    }

    private void ShowDone(ImportResult result, bool erased)
    {
        var imported = result.ImportedFiles.Count;
        DoneTitle = result.Cancelled ? "Import cancelled"
            : result.Failures.Count == 0 ? "Import complete"
            : imported == 0 ? "Nothing could be imported" : "Import finished with problems";

        var parts = new List<string> { $"{Count(imported, "item")} imported." };
        if (erased) parts.Add($"{Count(result.Deleted, "item")} erased from {DeviceName}.");
        if (result.Failures.Count > 0) parts.Add($"{Count(result.Failures.Count, "problem")}:");
        DoneDetail = string.Join(" ", parts);

        Problems.Clear();
        foreach (var failure in result.Failures) Problems.Add($"{failure.Item.Name} — {failure.Message}");
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(HasImportedFiles));
        Stage = ImporterStage.Done;
    }

    /// <summary>Shows a failure nothing else handled, instead of letting WinUI terminate the process.</summary>
    public void ShowUnexpectedError(Exception ex)
    {
        _operation?.Cancel();
        ShowMessage("Something went wrong",
            $"{ex.Message}\n\nSelect Try again to start over. Details were written to {AppPaths.LogFile}",
            canRetry: true);
    }

    /// <summary>
    /// Runs a UI action. This is the boundary between async work and the UI: every failure ends on a
    /// message page with Try again, never as an exception escaping an async void (which kills the app).
    /// </summary>
    private async void Run(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            // Cancel already closed the window or stopped the import.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Device or file operation failed.", ex);
            ShowMessage("Something went wrong", $"{ex.Message}\n\nCheck that the phone is still connected and unlocked, then select Try again.", canRetry: true);
        }
        catch (Exception ex)
        {
            AppLog.Error("Unexpected failure.", ex);
            ShowUnexpectedError(ex);
        }
    }

    private void ShowBusy(string title, string detail)
    {
        BusyTitle = title;
        BusyDetail = detail;
        Stage = ImporterStage.Busy;
    }

    private void ShowMessage(string title, string detail, bool canRetry)
    {
        MessageTitle = title;
        MessageDetail = detail;
        CanRetry = canRetry;
        Stage = ImporterStage.Message;
    }

    private void CloseDevice()
    {
        _thumbnails?.Dispose();
        _thumbnails = null;
        _device?.Dispose();
        _device = null;
        _items = [];
        Groups = [];
    }

    private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n:N0} {noun}s";
}
