namespace PhotoImporter.Core;

public enum MediaKind
{
    Photo,
    Video,
}

/// <summary>A photo or video found on the device.</summary>
/// <param name="SourcePath">Device path used to read, thumbnail and delete the item.</param>
/// <param name="PersistentId">WPD persistent unique id; stable across reconnects. May be empty.</param>
/// <param name="Taken">Best-known capture time (local time).</param>
public sealed record MediaItem(
    string SourcePath,
    string Name,
    string PersistentId,
    ulong Size,
    DateTime Taken,
    MediaKind Kind)
{
    /// <summary>Key used by <see cref="ImportHistory"/> to recognize items that were already imported.</summary>
    public string HistoryKey => string.IsNullOrEmpty(PersistentId)
        ? $"path:{SourcePath}|{Size}"
        : $"puid:{PersistentId}|{Size}";
}
