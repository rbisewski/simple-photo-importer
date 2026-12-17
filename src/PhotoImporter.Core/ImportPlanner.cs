namespace PhotoImporter.Core;

public sealed record ImportGroupRequest(string? Name, IReadOnlyList<MediaItem> Items);

public sealed record PlannedCopy(MediaItem Item, string Destination);

public static class ImportPlanner
{
    /// <summary>
    /// Maps every item to a destination path. Items of groups that resolve to the same folder
    /// share one sequence, so "Name 001, Name 002, …" never restarts inside a folder.
    /// Collisions with files already on disk are resolved later, at copy time.
    /// </summary>
    public static List<PlannedCopy> Plan(IEnumerable<ImportGroupRequest> groups, ImportSettings settings, DateTime imported)
    {
        var placed = new List<(MediaItem Item, string? Name, string Folder)>();
        foreach (var group in groups)
        {
            if (group.Items.Count == 0) continue;
            var first = group.Items.Min(i => i.Taken);
            var last = group.Items.Max(i => i.Taken);
            var folderName = ImportPaths.FolderName(settings.FolderName, group.Name, imported, first, last);

            foreach (var item in group.Items.OrderBy(i => i.Taken).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
            {
                var root = item.Kind == MediaKind.Video ? settings.VideosFolder : settings.PhotosFolder;
                placed.Add((item, group.Name, Path.Combine(root, folderName)));
            }
        }

        var folderSizes = placed.CountBy(p => p.Folder, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        var sequences = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var plan = new List<PlannedCopy>(placed.Count);
        foreach (var (item, name, folder) in placed)
        {
            var sequence = sequences[folder] = sequences.GetValueOrDefault(folder) + 1;
            var fileName = ImportPaths.FileName(settings.FileName, name, item.Name, sequence, folderSizes[folder]);
            plan.Add(new PlannedCopy(item, Path.Combine(folder, fileName)));
        }
        return plan;
    }
}
