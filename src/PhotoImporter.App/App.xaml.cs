using Microsoft.UI.Xaml;
using PhotoImporter.Core;

namespace PhotoImporter.App;

public partial class App : Application
{
    private readonly LaunchOptions _options;
    private MainWindow? _window;

    public App(LaunchOptions options)
    {
        _options = options;
        InitializeComponent();
        UnhandledException += OnUnhandledException;
        // A missing StaticResource/ThemeResource key only surfaces as "XAML parsing failed"; this logs which key.
        DebugSettings.XamlResourceReferenceFailed += (_, e) => AppLog.Error($"XAML resource reference failed: {e.Message}");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _window = new MainWindow(_options.DeviceId);
            _window.Activate();
        }
        catch (Exception ex)
        {
            Program.Fail("The importer window could not be opened.", ex);
        }
    }

    /// <summary>
    /// Safety net for anything the view model did not handle. Without it WinUI fails fast and the
    /// process vanishes with no message; with it the window shows the error and stays usable.
    /// </summary>
    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        AppLog.Error($"Unhandled UI exception: {e.Message}", e.Exception);
        if (_window is null) return; // nothing to report to; let WinUI terminate after logging
        e.Handled = true;
        _window.ShowUnexpectedError(e.Exception);
    }
}
