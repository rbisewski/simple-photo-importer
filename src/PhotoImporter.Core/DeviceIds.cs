namespace PhotoImporter.Core;

public static class DeviceIds
{
    /// <summary>
    /// True when two Windows device identifiers name the same device. AutoPlay may pass the
    /// device instance id (USB\VID_18D1&amp;PID_4EE1\SERIAL) or the WPD interface path
    /// (\\?\usb#vid_18d1&amp;pid_4ee1#serial#{6ac27878-…}); both reduce to the same core.
    /// </summary>
    public static bool Same(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && Normalize(a) == Normalize(b);

    internal static string Normalize(string id)
    {
        var s = id.Trim().ToLowerInvariant().Replace('\\', '#');
        if (s.StartsWith("##?#", StringComparison.Ordinal)) s = s[4..];
        var guid = s.LastIndexOf("#{", StringComparison.Ordinal);
        if (guid >= 0 && s.EndsWith('}')) s = s[..guid];
        return s;
    }
}
