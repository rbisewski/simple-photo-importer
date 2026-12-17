using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhotoImporter.Core;

public enum FolderNameFormat
{
    DateImportedAndName,
    DateTakenAndName,
    DateTakenRangeAndName,
    NameAndDateTaken,
    Name,
    None,
}

public enum FileNameFormat
{
    OriginalFileName,
    Name,
    NameAndOriginalFileName,
}

public sealed class ImportSettings
{
    // Not `required`: the WinUI XAML compiler emits `new ImportSettings()` for types reachable from bindings.
    // Load() replaces empty folders with the user's Pictures/Videos folders.
    public string PhotosFolder { get; set; } = "";
    public string VideosFolder { get; set; } = "";
    public FolderNameFormat FolderName { get; set; } = FolderNameFormat.DateTakenAndName;
    public FileNameFormat FileName { get; set; } = FileNameFormat.OriginalFileName;
    public bool ImportOnlyNew { get; set; } = true;
    public bool DeleteAfterImport { get; set; }
    public bool OpenFolderAfterImport { get; set; } = true;
    public int GroupingStepIndex { get; set; } = Grouping.DefaultStepIndex;

    public ImportSettings Clone() => (ImportSettings)MemberwiseClone();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Loads settings, falling back to defaults when the file is missing or unreadable.</summary>
    public static ImportSettings Load(string file, string defaultPhotosFolder, string defaultVideosFolder)
    {
        ImportSettings? settings = null;
        try
        {
            if (File.Exists(file))
                settings = JsonSerializer.Deserialize<ImportSettings>(File.ReadAllText(file), JsonOptions);
        }
        catch (JsonException)
        {
            // A corrupt settings file must not block importing; defaults apply and the next save repairs it.
        }

        settings ??= new ImportSettings { PhotosFolder = defaultPhotosFolder, VideosFolder = defaultVideosFolder };
        if (string.IsNullOrWhiteSpace(settings.PhotosFolder)) settings.PhotosFolder = defaultPhotosFolder;
        if (string.IsNullOrWhiteSpace(settings.VideosFolder)) settings.VideosFolder = defaultVideosFolder;
        settings.GroupingStepIndex = Math.Clamp(settings.GroupingStepIndex, 0, Grouping.Steps.Count - 1);
        return settings;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        AtomicFile.WriteAllText(file, JsonSerializer.Serialize(this, JsonOptions));
    }
}
