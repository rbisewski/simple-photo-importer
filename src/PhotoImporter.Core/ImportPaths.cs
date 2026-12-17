using System.Globalization;
using System.Text;

namespace PhotoImporter.Core;

public static class ImportPaths
{
    // Folders group a month of photos: "2026-12 Birthday".
    private const string DateFormat = "yyyy-MM";

    // Windows rules regardless of the host OS, so planning behaves the same in tests on any platform.
    private static readonly char[] InvalidNameChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    public static string FolderName(FolderNameFormat format, string? name, DateTime imported, DateTime firstTaken, DateTime lastTaken)
    {
        var n = Sanitize(name);
        var taken = Date(firstTaken);
        var range = taken == Date(lastTaken) ? taken : $"{taken} - {Date(lastTaken)}";

        return format switch
        {
            FolderNameFormat.DateImportedAndName => Join(Date(imported), n),
            FolderNameFormat.DateTakenAndName => Join(taken, n),
            FolderNameFormat.DateTakenRangeAndName => Join(range, n),
            FolderNameFormat.NameAndDateTaken => Join(n, taken),
            FolderNameFormat.Name => n.Length > 0 ? n : taken,
            FolderNameFormat.None => "",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    /// <param name="sequence">1-based position of the item within its group.</param>
    /// <param name="groupSize">Number of items in the group; sets the zero-padding of the sequence.</param>
    public static string FileName(FileNameFormat format, string? name, string originalFileName, int sequence, int groupSize)
    {
        var original = Sanitize(originalFileName);
        var n = Sanitize(name);
        if (n.Length == 0) return original;

        var extension = Path.GetExtension(original);
        return format switch
        {
            FileNameFormat.OriginalFileName => original,
            FileNameFormat.Name => $"{n} {sequence.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(3, groupSize.ToString(CultureInfo.InvariantCulture).Length), '0')}{extension}",
            FileNameFormat.NameAndOriginalFileName => $"{n} {original}",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    /// <summary>Removes characters Windows does not allow in file names, and trailing dots and spaces.</summary>
    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var sb = new StringBuilder(value.Length);
        foreach (var c in value.Trim())
            sb.Append(c < 32 || Array.IndexOf(InvalidNameChars, c) >= 0 ? '_' : c);
        return sb.ToString().TrimEnd('.', ' ');
    }

    /// <summary>Returns <paramref name="path"/>, or "name (2).ext", "name (3).ext", … if it is taken.</summary>
    public static string MakeUnique(string path, Func<string, bool> exists)
    {
        if (!exists(path)) return path;

        var directory = Path.GetDirectoryName(path) ?? "";
        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var i = 2; ; i++)
        {
            var candidate = Path.Combine(directory, $"{stem} ({i}){extension}");
            if (!exists(candidate)) return candidate;
        }
    }

    private static string Date(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string Join(string first, string second) =>
        first.Length == 0 ? second : second.Length == 0 ? first : $"{first} {second}";
}
