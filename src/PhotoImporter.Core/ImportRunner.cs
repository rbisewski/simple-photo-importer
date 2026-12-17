namespace PhotoImporter.Core;

public enum ImportStage
{
    Copying,
    Deleting,
}

/// <param name="Current">1-based index of the item being processed in this stage.</param>
public sealed record ImportProgress(ImportStage Stage, int Current, int Total, MediaItem Item);

public sealed record ImportFailure(MediaItem Item, string Message);

public sealed class ImportResult
{
    public List<string> ImportedFiles { get; } = [];
    public List<ImportFailure> Failures { get; } = [];
    public int Deleted { get; set; }
    public bool Cancelled { get; set; }

    /// <summary>Folders that received at least one file, in import order.</summary>
    public IEnumerable<string> Folders =>
        ImportedFiles.Select(f => Path.GetDirectoryName(f)!).Distinct(StringComparer.OrdinalIgnoreCase);
}

public static class ImportRunner
{
    private const int CopyBufferSize = 1 << 20;

    /// <param name="deleteAfterImport">
    /// Read after the copy phase, so the "Erase after importing" checkbox can still be changed while copying.
    /// Only items that were copied and size-verified are deleted, and nothing is deleted after a cancel.
    /// </param>
    public static async Task<ImportResult> RunAsync(
        IMediaSource source,
        IReadOnlyList<PlannedCopy> plan,
        ImportHistory? history,
        Func<bool> deleteAfterImport,
        IProgress<ImportProgress>? progress,
        CancellationToken cancellationToken)
    {
        var result = new ImportResult();
        var copied = new List<MediaItem>(plan.Count);

        try
        {
            for (var i = 0; i < plan.Count; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    result.Cancelled = true;
                    break;
                }

                var (item, destination) = plan[i];
                progress?.Report(new ImportProgress(ImportStage.Copying, i + 1, plan.Count, item));
                try
                {
                    result.ImportedFiles.Add(await CopyAsync(source, item, destination, cancellationToken).ConfigureAwait(false));
                    copied.Add(item);
                    history?.Add(item);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    result.Cancelled = true;
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    result.Failures.Add(new ImportFailure(item, ex.Message));
                }
            }

            if (!result.Cancelled && copied.Count > 0 && deleteAfterImport())
            {
                for (var i = 0; i < copied.Count; i++)
                {
                    var item = copied[i];
                    progress?.Report(new ImportProgress(ImportStage.Deleting, i + 1, copied.Count, item));
                    try
                    {
                        await source.DeleteAsync(item, CancellationToken.None).ConfigureAwait(false);
                        result.Deleted++;
                    }
                    catch (IOException ex)
                    {
                        result.Failures.Add(new ImportFailure(item, $"Imported, but not erased from the device: {ex.Message}"));
                    }
                }
            }
        }
        finally
        {
            history?.Save();
        }

        return result;
    }

    private static async Task<string> CopyAsync(IMediaSource source, MediaItem item, string destination, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(directory);

        // Copy to a temporary name first: an interrupted transfer never leaves a truncated photo behind.
        var temp = Path.Combine(directory, $".{Guid.NewGuid():N}.importing");
        try
        {
            long length;
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferSize, useAsync: true))
            {
                await source.CopyToAsync(item, stream, cancellationToken).ConfigureAwait(false);
                length = stream.Length;
            }

            if (item.Size > 0 && (ulong)length != item.Size)
                throw new InvalidDataException($"Transfer incomplete ({length:N0} of {item.Size:N0} bytes).");

            File.SetLastWriteTime(temp, item.Taken);
            var final = ImportPaths.MakeUnique(destination, Path.Exists);
            File.Move(temp, final);
            return final;
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }
}
