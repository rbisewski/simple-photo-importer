namespace PhotoImporter.Core;

/// <summary>
/// Append-only diagnostic log shared by the UI and the AutoPlay COM server. Logging never throws:
/// a failure to write (file locked by the other process, disk full) only drops that line.
/// </summary>
public static class AppLog
{
    private const long MaxBytes = 1 << 20;
    private static readonly Lock Gate = new();

    /// <summary>Null until <see cref="Initialize"/>; logging is a no-op before that (e.g. in tests).</summary>
    public static string? FilePath { get; private set; }

    public static void Initialize(string file)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var info = new FileInfo(file);
            if (info.Exists && info.Length > MaxBytes) File.Move(file, file + ".old", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Rolling is best effort; appending below still works or silently doesn't.
        }
        FilePath = file;
    }

    public static void Info(string message) => Write("INFO ", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    /// <summary>
    /// Exception.Data of the whole chain. WinRT errors keep their real explanation there
    /// (e.g. RestrictedDescription = "Cannot locate resource from 'ms-appx:///…'"), not in Message.
    /// </summary>
    private static string ExceptionData(Exception exception)
    {
        var text = new System.Text.StringBuilder();
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            foreach (System.Collections.DictionaryEntry entry in ex.Data)
            {
                if (entry.Value is string or ValueType)
                    text.Append("    ").Append(entry.Key).Append(" = ").Append(entry.Value).AppendLine();
            }
        }
        return text.ToString();
    }

    private static void Write(string level, string message, Exception? exception)
    {
        if (FilePath is null) return;
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} [{Environment.ProcessId}] {message}{Environment.NewLine}";
        if (exception is not null) line += exception + Environment.NewLine + ExceptionData(exception);
        try
        {
            lock (Gate) File.AppendAllText(FilePath, line);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
