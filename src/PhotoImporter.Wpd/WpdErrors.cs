using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using MediaDevices;

namespace PhotoImporter.Wpd;

/// <summary>
/// Maps WPD failures (unplugged, locked, MTP errors) onto the IOException contract of <see cref="Core.IMediaSource"/>.
/// MediaDevices runs every call on its own worker thread and rethrows most failures wrapped in
/// AggregateException("Exception inside ThreadSafeWorker"); a failed library start surfaces as
/// TypeInitializationException. Both are unwrapped here.
/// </summary>
internal static class WpdErrors
{
    public static T Translate<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (Map(ex) is { } mapped)
        {
            ExceptionDispatchInfo.Throw(mapped);
            throw;
        }
    }

    public static async Task Translate(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex) when (Map(ex) is { } mapped)
        {
            ExceptionDispatchInfo.Throw(mapped);
            throw;
        }
    }

    /// <summary>True for anything the device or MediaDevices raises, wrapped or not.</summary>
    public static bool IsDeviceError(Exception ex) => Unwrap(ex) is
        IOException or UnauthorizedAccessException or COMException or MediaDeviceException or NotConnectedException
        or ThreadSafeWorkerException or InvalidOperationException or ObjectDisposedException;

    /// <summary>The exception to throw instead of <paramref name="ex"/>, or null to let it propagate unchanged.</summary>
    private static Exception? Map(Exception ex)
    {
        var inner = Unwrap(ex);
        if (inner is IOException or OperationCanceledException)
            return ReferenceEquals(inner, ex) ? null : inner;
        return IsDeviceError(inner) ? new IOException(Describe(inner), inner) : null;
    }

    private static Exception Unwrap(Exception ex)
    {
        while (ex is AggregateException { InnerExceptions.Count: 1 } or TypeInitializationException && ex.InnerException is { } inner)
            ex = inner;
        return ex;
    }

    private static string Describe(Exception ex) => unchecked((uint)ex.HResult) switch
    {
        0x8007048F => "The device was disconnected.",                                   // ERROR_DEVICE_NOT_CONNECTED
        0x8007001F => "The device stopped responding. Reconnect it and try again.",      // ERROR_GEN_FAILURE
        0x800700AA => "The device is busy. Try again.",                                 // ERROR_BUSY
        0x80070005 => "The device denied access. Unlock the phone and try again.",      // E_ACCESSDENIED
        _ => $"{ex.Message} (0x{ex.HResult:X8})",
    };
}
