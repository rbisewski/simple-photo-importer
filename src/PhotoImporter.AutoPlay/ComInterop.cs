using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PhotoImporter.AutoPlay;

[GeneratedComInterface]
[Guid("00000001-0000-0000-C000-000000000046")]
internal partial interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(nint pUnkOuter, in Guid riid, out nint ppvObject);

    [PreserveSig]
    int LockServer([MarshalAs(UnmanagedType.Bool)] bool fLock);
}

/// <summary>shobjidl.h. AutoPlay talks to non-volume devices (MTP phones) only through this interface.</summary>
[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("C1FB73D0-EC3A-4BA2-B512-8CDB9187B6D1")]
internal partial interface IHWEventHandler
{
    [PreserveSig]
    int Initialize(string? pszParams);

    [PreserveSig]
    int HandleEvent(string? pszDeviceID, string? pszAltDeviceID, string? pszEventType);

    [PreserveSig]
    int HandleEventWithContent(string? pszDeviceID, string? pszAltDeviceID, string? pszEventType, string? pszContentTypeHandler, nint pdataobject);
}

internal static partial class Ole32
{
    public const int S_OK = 0;
    public const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
    public const uint CLSCTX_LOCAL_SERVER = 0x4;
    public const uint REGCLS_MULTIPLEUSE = 0x1;

    [LibraryImport("ole32.dll")]
    public static partial int CoRegisterClassObject(in Guid rclsid, nint pUnk, uint dwClsContext, uint flags, out uint lpdwRegister);

    [LibraryImport("ole32.dll")]
    public static partial int CoRevokeClassObject(uint dwRegister);
}

internal static partial class User32
{
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AllowSetForegroundWindow(int dwProcessId);
}
