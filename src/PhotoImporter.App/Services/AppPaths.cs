using System.Diagnostics;

namespace PhotoImporter.App.Services;

internal static class AppPaths
{
    private static readonly string DataDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimplePhotoImporter");

    public static string SettingsFile { get; } = Path.Combine(DataDirectory, "settings.json");

    public static string HistoryDirectory { get; } = Path.Combine(DataDirectory, "history");

    public static string LogFile { get; } = Path.Combine(DataDirectory, "logs", "importer.log");

    public static string DefaultPhotosFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    public static string DefaultVideosFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);

    public static void OpenInExplorer(string folder)
    {
        var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        start.ArgumentList.Add(folder);
        Process.Start(start)?.Dispose();
    }

    /// <summary>Deepest folder containing all <paramref name="folders"/>; one of them when they share none.</summary>
    public static string CommonAncestor(IReadOnlyList<string> folders)
    {
        var common = folders[0];
        foreach (var folder in folders.Skip(1))
        {
            while (!IsSameOrInside(folder, common))
            {
                var parent = Path.GetDirectoryName(common);
                if (parent is null) return folders[0];
                common = parent;
            }
        }
        return common;
    }

    private static bool IsSameOrInside(string path, string folder)
    {
        var relative = Path.GetRelativePath(folder, path);
        return relative == "." || (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative));
    }
}
