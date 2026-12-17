namespace PhotoImporter.Core;

public static class MediaFormats
{
    private static readonly Dictionary<string, MediaKind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = MediaKind.Photo,
        [".jpeg"] = MediaKind.Photo,
        [".png"] = MediaKind.Photo,
        [".heic"] = MediaKind.Photo,
        [".heif"] = MediaKind.Photo,
        [".webp"] = MediaKind.Photo,
        [".gif"] = MediaKind.Photo,
        [".bmp"] = MediaKind.Photo,
        [".tif"] = MediaKind.Photo,
        [".tiff"] = MediaKind.Photo,
        [".dng"] = MediaKind.Photo,
        [".mp4"] = MediaKind.Video,
        [".m4v"] = MediaKind.Video,
        [".mov"] = MediaKind.Video,
        [".3gp"] = MediaKind.Video,
        [".3g2"] = MediaKind.Video,
        [".mkv"] = MediaKind.Video,
        [".webm"] = MediaKind.Video,
        [".avi"] = MediaKind.Video,
    };

    public static bool TryGetKind(string fileName, out MediaKind kind) =>
        Kinds.TryGetValue(Path.GetExtension(fileName), out kind);
}
