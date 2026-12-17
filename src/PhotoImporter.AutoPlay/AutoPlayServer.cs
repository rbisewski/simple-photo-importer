using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PhotoImporter.AutoPlay;

/// <summary>
/// Out-of-process COM server for the AutoPlay handler registered by the installer.
/// COM starts the app with "-Embedding"; AutoPlay creates the handler, calls HandleEvent with
/// the phone's device id, and we relaunch the app's UI for that device and exit.
/// </summary>
public static partial class AutoPlayServer
{
    /// <summary>CLSID registered under HKLM\Software\Classes\CLSID by the installer. Keep in sync with installer/PhotoImporter.iss.</summary>
    public static readonly Guid Clsid = new("04156DFA-9D17-4809-8914-11FD8DE84408");

    private static readonly StrategyBasedComWrappers ComWrappers = new();

    // AutoPlay gives up on handlers that take too long; if no event arrives by then, nothing will.
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(60);

    // Lets the HandleEvent reply and the caller's Release reach AutoPlay before the process exits.
    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(3);

    public static bool IsComLaunch(IEnumerable<string> args) =>
        args.Any(a => a.Equals("-Embedding", StringComparison.OrdinalIgnoreCase) || a.Equals("/Embedding", StringComparison.OrdinalIgnoreCase));

    /// <summary>Serves the class object until AutoPlay delivers an event, then starts <paramref name="uiExecutable"/> with "--device &lt;id&gt;".</summary>
    /// <returns>Process exit code.</returns>
    public static int Run(string uiExecutable)
    {
        // CoRegisterClassObject on an MTA thread: calls arrive on RPC threads, so no message pump is needed
        // even though the app's Main is [STAThread] for WinUI.
        var exitCode = 0;
        var thread = new Thread(() => exitCode = Serve(uiExecutable)) { IsBackground = false };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
        return exitCode;
    }

    private static int Serve(string uiExecutable)
    {
        using var handled = new ManualResetEventSlim();
        var factory = new HandlerFactory(deviceId =>
        {
            LaunchUi(uiExecutable, deviceId);
            handled.Set();
        });

        var unknown = ComWrappers.GetOrCreateComInterfaceForObject(factory, CreateComInterfaceFlags.None);
        try
        {
            var hr = Ole32.CoRegisterClassObject(Clsid, unknown, Ole32.CLSCTX_LOCAL_SERVER, Ole32.REGCLS_MULTIPLEUSE, out var cookie);
            if (hr != Ole32.S_OK) return hr;

            if (handled.Wait(EventTimeout)) Thread.Sleep(ExitGrace);
            Ole32.CoRevokeClassObject(cookie);
            return 0;
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

    private static void LaunchUi(string uiExecutable, string? deviceId)
    {
        var start = new ProcessStartInfo(uiExecutable) { UseShellExecute = false };
        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            start.ArgumentList.Add("--device");
            start.ArgumentList.Add(deviceId);
        }

        using var process = Process.Start(start);
        // AutoPlay (Explorer) granted us foreground rights for this activation; pass them on so the
        // importer window comes to the front instead of only flashing in the taskbar.
        if (process is not null) User32.AllowSetForegroundWindow(process.Id);
    }

    [GeneratedComClass]
    internal sealed partial class HandlerFactory(Action<string?> onDevice) : IClassFactory
    {
        public int CreateInstance(nint pUnkOuter, in Guid riid, out nint ppvObject)
        {
            ppvObject = 0;
            if (pUnkOuter != 0) return Ole32.CLASS_E_NOAGGREGATION;

            var unknown = ComWrappers.GetOrCreateComInterfaceForObject(new Handler(onDevice), CreateComInterfaceFlags.None);
            try
            {
                return Marshal.QueryInterface(unknown, riid, out ppvObject);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }

        public int LockServer(bool fLock) => Ole32.S_OK;
    }

    [GeneratedComClass]
    internal sealed partial class Handler(Action<string?> onDevice) : IHWEventHandler
    {
        public int Initialize(string? pszParams) => Ole32.S_OK;

        public int HandleEvent(string? pszDeviceID, string? pszAltDeviceID, string? pszEventType)
        {
            onDevice(pszDeviceID);
            return Ole32.S_OK;
        }

        // Documented as unused by AutoPlay; handled the same way in case a Windows build calls it.
        public int HandleEventWithContent(string? pszDeviceID, string? pszAltDeviceID, string? pszEventType, string? pszContentTypeHandler, nint pdataobject) =>
            HandleEvent(pszDeviceID, pszAltDeviceID, pszEventType);
    }
}
