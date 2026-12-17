using MediaDevices;
using PhotoImporter.Core;

namespace PhotoImporter.Wpd;

internal sealed class WpdPhotoDevice : IPhotoDevice
{
    // Where Android keeps camera shots, screenshots and saved pictures/videos.
    private static readonly HashSet<string> MediaFolders = new(StringComparer.OrdinalIgnoreCase) { "DCIM", "Pictures", "Movies" };

    // Scanned only when a storage has none of the media folders (e.g. a camera); "Android" holds app data.
    private static readonly HashSet<string> SkippedRootFolders = new(StringComparer.OrdinalIgnoreCase) { "Android" };

    private readonly MediaDevice _device;

    // MTP handles one transfer at a time; serializing keeps thumbnail loads from interleaving with scans or copies.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public WpdPhotoDevice(MediaDevice device)
    {
        _device = device;
        _device.Connect();
        DisplayName = WpdDevices.FirstNonEmpty(device.FriendlyName, device.Description, device.Model) ?? "Portable device";
        HistoryKey = string.IsNullOrWhiteSpace(device.SerialNumber)
            ? device.DeviceId
            : $"{device.Manufacturer}|{device.Model}|{device.SerialNumber}";
    }

    public string DisplayName { get; }

    public string HistoryKey { get; }

    public Task<ScanResult> ScanAsync(IProgress<int>? found, CancellationToken cancellationToken) =>
        Gated(() => Task.Run(() => WpdErrors.Translate(() => Scan(found, cancellationToken)), cancellationToken), cancellationToken);

    public Task CopyToAsync(MediaItem item, Stream destination, CancellationToken cancellationToken) =>
        Gated(() => WpdErrors.Translate(() => _device.DownloadFileAsync(item.SourcePath, destination, cancellationToken)), cancellationToken);

    public Task DeleteAsync(MediaItem item, CancellationToken cancellationToken) =>
        Gated(() => WpdErrors.Translate(() => _device.DeleteFileAsync(item.SourcePath, cancellationToken)), cancellationToken);

    public async Task<byte[]?> GetThumbnailAsync(MediaItem item, CancellationToken cancellationToken)
    {
        try
        {
            return await Gated(() => Task.Run(() =>
            {
                using var buffer = new MemoryStream();
                _device.DownloadThumbnail(item.SourcePath, buffer);
                return buffer.Length > 0 ? buffer.ToArray() : null;
            }, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Thumbnails are cosmetic; many items (often videos) have none and the UI shows a placeholder.
            return null;
        }
    }

    public void Dispose()
    {
        // Runs when the window closes, often after the phone was unplugged; that must not crash the app.
        try
        {
            if (_device.IsConnected) _device.Disconnect();
            _device.Dispose();
        }
        catch (Exception ex) when (WpdErrors.IsDeviceError(ex))
        {
            AppLog.Error($"Disconnecting from {DisplayName} failed.", ex);
        }
        _gate.Dispose();
    }

    private ScanResult Scan(IProgress<int>? found, CancellationToken cancellationToken)
    {
        var storages = _device.GetDrives().Select(d => d.RootDirectory).OfType<MediaDirectoryInfo>().ToList();
        if (storages.Count == 0)
        {
            // Some PTP devices expose no storage objects; their content hangs off the device root.
            storages = _device.GetRootDirectory().EnumerateDirectories().ToList();
        }

        var items = new List<MediaItem>();
        var now = DateTime.Now;

        foreach (var storage in storages)
        {
            var topLevel = storage.EnumerateDirectories().Where(d => !IsHidden(d)).ToList();
            var mediaFolders = topLevel.Where(d => MediaFolders.Contains(d.Name)).ToList();
            var roots = mediaFolders.Count > 0 ? mediaFolders : topLevel.Where(d => !SkippedRootFolders.Contains(d.Name)).ToList();

            foreach (var root in roots)
                Walk(root, items, now, found, cancellationToken);
        }

        AppLog.Info($"Scanned {DisplayName}: {storages.Count} storage(s), {items.Count} photos and videos.");
        return new ScanResult(items, storages.Count);
    }

    private static void Walk(MediaDirectoryInfo directory, List<MediaItem> items, DateTime now, IProgress<int>? found, CancellationToken cancellationToken)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsHidden(entry)) continue; // .thumbnails, .trashed-*, .pending-*

            switch (entry)
            {
                case MediaDirectoryInfo child:
                    // One unreadable folder (permissions, an app writing to it) must not abort the whole scan.
                    try
                    {
                        Walk(child, items, now, found, cancellationToken);
                    }
                    catch (Exception ex) when (WpdErrors.IsDeviceError(ex))
                    {
                        AppLog.Error($"Skipped unreadable folder {child.FullName}.", ex);
                    }
                    break;
                case MediaFileInfo file when MediaFormats.TryGetKind(file.Name, out var kind):
                    try
                    {
                        items.Add(new MediaItem(
                            file.FullName,
                            file.Name,
                            file.PersistentUniqueId ?? "",
                            file.Length,
                            CaptureDate.Resolve(file.Name, file.DateAuthored, file.CreationTime, file.LastWriteTime, now),
                            kind));
                    }
                    catch (Exception ex) when (WpdErrors.IsDeviceError(ex))
                    {
                        AppLog.Error($"Skipped unreadable file {file.FullName}.", ex);
                        continue;
                    }
                    found?.Report(items.Count);
                    break;
            }
        }
    }

    private static bool IsHidden(MediaFileSystemInfo entry) =>
        entry.Name.StartsWith('.') || entry.Attributes.HasFlag(MediaFileAttributes.Hidden);

    private async Task Gated(Func<Task> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<T> Gated<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await action().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}
