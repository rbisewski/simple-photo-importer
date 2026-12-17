using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PhotoImporter.App.Services;
using PhotoImporter.AutoPlay;
using PhotoImporter.Core;

namespace PhotoImporter.App;

public static class Program
{
    private const string Caption = "Import Photos and Videos";

    [STAThread]
    public static int Main(string[] args)
    {
        AppLog.Initialize(AppPaths.LogFile);
        AppLog.Info($"Start {typeof(Program).Assembly.GetName().Version} on {Environment.OSVersion}, args: [{string.Join(' ', args)}]");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            AppLog.Error("Unhandled exception; the process is terminating.", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("Unobserved task exception.", e.Exception);
            e.SetObserved();
        };

        // Started by COM for AutoPlay: serve the IHWEventHandler, relaunch ourselves with the device id, exit.
        // No UI in this mode: failures only go to the log.
        if (AutoPlayServer.IsComLaunch(args))
        {
            try
            {
                return AutoPlayServer.Run(Environment.ProcessPath!);
            }
            catch (Exception ex)
            {
                AppLog.Error("AutoPlay COM server failed.", ex);
                return 1;
            }
        }

        LogResourceFiles();

        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                try
                {
                    SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                    new App(LaunchOptions.Parse(args));
                }
                catch (Exception ex)
                {
                    Fail("The importer could not start.", ex);
                }
            });
            return 0;
        }
        catch (Exception ex)
        {
            Fail("The importer could not start.", ex);
            return 1;
        }
    }

    /// <summary>XAML pages load from these; when one "fails to parse", this shows whether its file was even installed.</summary>
    private static void LogResourceFiles()
    {
        try
        {
            var root = AppContext.BaseDirectory;
            var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".pri", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xbf", StringComparison.OrdinalIgnoreCase))
                .Select(f => $"{Path.GetRelativePath(root, f)} ({new FileInfo(f).Length:N0} B)");
            AppLog.Info($"Exe: {Environment.ProcessPath}; resource files: {string.Join(", ", files)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Could not list resource files.", ex);
        }
    }

    /// <summary>Last resort for failures outside the window: log, tell the user (never exit silently), exit.</summary>
    public static void Fail(string what, Exception ex)
    {
        AppLog.Error(what, ex);
        MessageBoxW(0, $"{what}\n\n{ex.Message}\n\nDetails were written to:\n{AppPaths.LogFile}", Caption, MB_OK | MB_ICONERROR);
        Environment.Exit(1);
    }

    private const uint MB_OK = 0x0;
    private const uint MB_ICONERROR = 0x10;

    // DllImport rather than LibraryImport: the app project doesn't enable unsafe code.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint hWnd, string text, string caption, uint type);
}

/// <param name="DeviceId">Device AutoPlay was invoked for ("--device &lt;id&gt;"); null when started from the Start menu.</param>
public sealed record LaunchOptions(string? DeviceId)
{
    public static LaunchOptions Parse(string[] args)
    {
        var index = Array.FindIndex(args, a => a.Equals("--device", StringComparison.OrdinalIgnoreCase));
        return new LaunchOptions(index >= 0 && index + 1 < args.Length ? args[index + 1] : null);
    }
}
