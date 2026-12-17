namespace PhotoImporter.Core;

internal static class AtomicFile
{
    /// <summary>Writes next to the target and renames over it, so a crash never leaves a half-written file.</summary>
    public static void WriteAllText(string file, string contents)
    {
        var temp = file + ".tmp";
        File.WriteAllText(temp, contents);
        File.Move(temp, file, overwrite: true);
    }
}
