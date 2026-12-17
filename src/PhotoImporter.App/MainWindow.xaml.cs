using System.Runtime.InteropServices;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PhotoImporter.Core;
using PhotoImporter.App.ViewModels;
using PhotoImporter.App.Views;
using Windows.Graphics;

namespace PhotoImporter.App;

public sealed partial class MainWindow : Window
{
    // Similar footprint to the classic "Import Pictures and Videos" dialog; the review page benefits from more room.
    private const int WidthDips = 760;
    private const int HeightDips = 580;

    private readonly ImporterViewModel _viewModel;
    private bool _settingsOpen;

    public MainWindow(string? deviceId)
    {
        InitializeComponent();
        ApplyBackdrop();

        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.IsMaximizable = false;
        CenterOnScreen();

        _viewModel = new ImporterViewModel(deviceId);
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ImporterViewModel.Stage)) ShowStage();
        };
        _viewModel.CloseRequested += (_, _) => Close();
        AppWindow.Closing += OnClosing;
        Closed += (_, _) => _viewModel.Dispose();

        ShowStage();
        _viewModel.Start();
    }

    public void ShowUnexpectedError(Exception exception) => _viewModel.ShowUnexpectedError(exception);

    private void ShowStage() => Host.Content = _viewModel.Stage switch
    {
        ImporterStage.Busy => new BusyView(_viewModel),
        ImporterStage.ChooseDevice => new DevicePickerView(_viewModel),
        ImporterStage.Message => new MessageView(_viewModel, ShowSettingsAsync),
        ImporterStage.Found => new FoundView(_viewModel, ShowSettingsAsync),
        ImporterStage.Review => new ReviewView(_viewModel, ShowSettingsAsync),
        ImporterStage.Importing => new ProgressView(_viewModel),
        ImporterStage.Done => new DoneView(_viewModel),
        _ => throw new ArgumentOutOfRangeException(nameof(_viewModel.Stage), _viewModel.Stage, null),
    };

    private async Task ShowSettingsAsync()
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        try
        {
            var dialog = new SettingsDialog(this, _viewModel.Settings.Clone()) { XamlRoot = Content.XamlRoot };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                _viewModel.ApplySettings(dialog.Result);
        }
        finally
        {
            _settingsOpen = false;
        }
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        // Closing mid-import means "cancel": finish the current file cleanly, then show what was imported.
        if (_viewModel.Stage != ImporterStage.Importing) return;
        args.Cancel = true;
        _viewModel.Cancel();
    }

    /// <summary>Mica where available; otherwise (unsupported OS, or the backdrop can't be created) the theme's solid background.</summary>
    private void ApplyBackdrop()
    {
        try
        {
            if (MicaController.IsSupported())
            {
                SystemBackdrop = new MicaBackdrop();
                return;
            }
            AppLog.Info("Mica is not supported here; using a solid background.");
        }
        catch (Exception ex)
        {
            // Purely cosmetic: whatever stops the backdrop must not stop the importer.
            AppLog.Error("Mica backdrop could not be created; using a solid background.", ex);
        }

        if (Application.Current.Resources.TryGetValue("SolidBackgroundFillColorBaseBrush", out var brush) && brush is Brush solid)
            Root.Background = solid;
    }

    private void CenterOnScreen()
    {
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var size = new SizeInt32((int)(WidthDips * scale), (int)(HeightDips * scale));
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.MoveAndResize(new RectInt32(
            area.X + Math.Max(0, (area.Width - size.Width) / 2),
            area.Y + Math.Max(0, (area.Height - size.Height) / 2),
            Math.Min(size.Width, area.Width),
            Math.Min(size.Height, area.Height)));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
