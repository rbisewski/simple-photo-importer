using System.Globalization;
using System.Text.RegularExpressions;

namespace PhotoImporter.Core;

/// <summary>
/// Picks the capture time of a device item without downloading it. MTP rarely reports
/// "date authored", so Android camera file names (IMG_20261217_101500.jpg,
/// PXL_20261217_101500123.jpg, Screenshot_2026-12-17-10-15-00.png, IMG-20261217-WA0001.jpg)
/// are parsed before falling back to the device's created/modified dates.
/// </summary>
public static partial class CaptureDate
{
    public static DateTime Resolve(string fileName, DateTime? authored, DateTime? created, DateTime? modified, DateTime fallback) =>
        authored ?? FromFileName(fileName) ?? created ?? modified ?? fallback;

    public static DateTime? FromFileName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);

        var m = CompactDateTime().Match(name);
        if (m.Success && TryParse($"{m.Groups["d"].Value}{m.Groups["t"].Value}", "yyyyMMddHHmmss", out var compact))
            return compact;

        m = DashedDateTime().Match(name);
        if (m.Success && TryParse(
                $"{m.Groups["y"].Value}{m.Groups["mo"].Value}{m.Groups["d"].Value}{m.Groups["h"].Value}{m.Groups["mi"].Value}{m.Groups["s"].Value}",
                "yyyyMMddHHmmss", out var dashed))
            return dashed;

        m = DateOnly().Match(name);
        if (m.Success && TryParse(m.Groups["d"].Value, "yyyyMMdd", out var dateOnly))
            return dateOnly;

        return null;
    }

    private static bool TryParse(string value, string format, out DateTime result) =>
        DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out result)
        && result.Year is >= 1990 and <= 2100;

    // 20261217_101500, 20261217-101500, 20261217101500 (with optional trailing milliseconds)
    [GeneratedRegex(@"(?<!\d)(?<d>(?:19|20)\d{6})[_-]?(?<t>\d{6})")]
    private static partial Regex CompactDateTime();

    // 2026-12-17-10-15-00, 2026-12-17 10.15.00, 2026-12-17_10-15-00
    [GeneratedRegex(@"(?<!\d)(?<y>(?:19|20)\d{2})-(?<mo>\d{2})-(?<d>\d{2})[ _-](?<h>\d{2})[.\-:](?<mi>\d{2})[.\-:](?<s>\d{2})(?!\d)")]
    private static partial Regex DashedDateTime();

    // IMG-20261217-WA0001
    [GeneratedRegex(@"(?<!\d)(?<d>(?:19|20)\d{6})(?!\d)")]
    private static partial Regex DateOnly();
}
