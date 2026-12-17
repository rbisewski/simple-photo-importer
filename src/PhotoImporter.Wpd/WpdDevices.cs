using MediaDevices;
using PhotoImporter.Core;

namespace PhotoImporter.Wpd;

public sealed record DeviceDescriptor(string Id, string Name, string Description);

/// <summary>Phones and cameras visible through Windows Portable Devices (MTP/PTP).</summary>
public static class WpdDevices
{
    public static IReadOnlyList<DeviceDescriptor> List()
    {
        // Friendly name, description and manufacturer are readable without connecting; model and serial are not.
        var devices = GetDevices();
        var result = devices.Select(d => new DeviceDescriptor(
            d.DeviceId,
            FirstNonEmpty(d.FriendlyName, d.Description) ?? "Portable device",
            d.Manufacturer ?? "")).ToList();
        devices.ForEach(d => d.Dispose());
        return result;
    }

    /// <exception cref="IOException">The device is gone or refused the connection.</exception>
    public static IPhotoDevice Open(string deviceId)
    {
        var devices = GetDevices();
        var device = devices.Find(d => d.DeviceId == deviceId);
        devices.Where(d => d != device).ToList().ForEach(d => d.Dispose());
        if (device is null) throw new IOException("The device is no longer connected.");

        try
        {
            return WpdErrors.Translate(() => new WpdPhotoDevice(device));
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Every WPD device (printers, cameras, media players, phones) is opened to read its name. One device
    /// in a bad state must not hide the phone, so failures are skipped per device. MediaDevices' enumerator
    /// advances before reading a device, so MoveNext continues with the next one after a failure.
    /// </summary>
    private static List<MediaDevice> GetDevices()
    {
        const int maxFailures = 32;
        var devices = new List<MediaDevice>();
        using var enumerator = WpdErrors.Translate(() => (MediaDeviceManager.Instance.GetDevices() ?? []).GetEnumerator());

        for (var failures = 0; failures < maxFailures;)
        {
            try
            {
                if (!enumerator.MoveNext()) break;
                devices.Add(enumerator.Current);
            }
            catch (Exception ex) when (WpdErrors.IsDeviceError(ex))
            {
                failures++;
                AppLog.Error("Skipped a portable device that could not be read.", ex);
            }
        }

        AppLog.Info($"Portable devices: {string.Join(", ", devices.Select(d => $"'{d.FriendlyName}' {d.DeviceId}"))}");
        return devices;
    }

    internal static string? FirstNonEmpty(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
