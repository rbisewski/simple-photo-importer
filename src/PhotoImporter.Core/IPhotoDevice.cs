namespace PhotoImporter.Core;

/// <summary>
/// What <see cref="ImportRunner"/> needs from a device. Implementations report device failures
/// (unplugged, locked, MTP errors) as <see cref="IOException"/>.
/// </summary>
public interface IMediaSource
{
    Task CopyToAsync(MediaItem item, Stream destination, CancellationToken cancellationToken);

    Task DeleteAsync(MediaItem item, CancellationToken cancellationToken);
}

/// <param name="StorageCount">Storages the device exposed. Zero on Android usually means the phone is locked.</param>
public sealed record ScanResult(IReadOnlyList<MediaItem> Items, int StorageCount);

public interface IPhotoDevice : IMediaSource, IDisposable
{
    string DisplayName { get; }

    /// <summary>Stable identity of the physical device (serial number when available), used for import history.</summary>
    string HistoryKey { get; }

    /// <param name="found">Receives the running count of photos and videos found.</param>
    Task<ScanResult> ScanAsync(IProgress<int>? found, CancellationToken cancellationToken);

    /// <summary>Encoded thumbnail (usually JPEG) from the device, or null when it has none.</summary>
    Task<byte[]?> GetThumbnailAsync(MediaItem item, CancellationToken cancellationToken);
}
