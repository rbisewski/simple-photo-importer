using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhotoImporter.Core;

/// <summary>
/// Per-device record of imported items, so "import only new items" survives deleting or moving
/// the files on the PC (same behaviour as the classic importer).
/// </summary>
public sealed class ImportHistory
{
    private readonly string _file;
    private readonly HashSet<string> _keys;
    private bool _dirty;

    private ImportHistory(string file, HashSet<string> keys)
    {
        _file = file;
        _keys = keys;
    }

    public static string FileFor(string directory, string deviceKey)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(deviceKey.ToUpperInvariant())));
        return Path.Combine(directory, $"{hash[..32]}.json");
    }

    public static ImportHistory Load(string file)
    {
        HashSet<string>? keys = null;
        try
        {
            if (File.Exists(file))
                keys = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(file));
        }
        catch (JsonException)
        {
            // Unreadable history only means already-imported items are offered again.
        }
        return new ImportHistory(file, keys ?? []);
    }

    public bool Contains(MediaItem item) => _keys.Contains(item.HistoryKey);

    public void Add(MediaItem item) => _dirty |= _keys.Add(item.HistoryKey);

    public void Save()
    {
        if (!_dirty) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(_keys));
        _dirty = false;
    }
}
