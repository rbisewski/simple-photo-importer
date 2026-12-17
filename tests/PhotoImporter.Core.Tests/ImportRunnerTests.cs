using PhotoImporter.Core;

namespace PhotoImporter.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("photoimporter-tests-").FullName;

    public string this[params string[] parts] => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

internal sealed class FakeDevice : IMediaSource
{
    public Dictionary<string, byte[]> Content { get; } = [];
    public HashSet<string> FailCopy { get; } = [];
    public HashSet<string> ShortCopy { get; } = [];
    public HashSet<string> FailDelete { get; } = [];
    public List<string> Deleted { get; } = [];
    public Action<MediaItem>? OnCopy { get; set; }

    public MediaItem Add(string name, int size, DateTime taken)
    {
        var data = new byte[size];
        Random.Shared.NextBytes(data);
        Content[name] = data;
        return new MediaItem($@"\Phone\DCIM\{name}", name, $"puid-{name}", (ulong)size, taken, MediaKind.Photo);
    }

    public async Task CopyToAsync(MediaItem item, Stream destination, CancellationToken cancellationToken)
    {
        OnCopy?.Invoke(item);
        if (FailCopy.Contains(item.Name)) throw new IOException("The device is not connected.");
        var data = Content[item.Name];
        await destination.WriteAsync(ShortCopy.Contains(item.Name) ? data.AsMemory(0, data.Length / 2) : data, cancellationToken);
    }

    public Task DeleteAsync(MediaItem item, CancellationToken cancellationToken)
    {
        if (FailDelete.Contains(item.Name)) throw new IOException("Access denied.");
        Deleted.Add(item.Name);
        return Task.CompletedTask;
    }
}

public class ImportRunnerTests
{
    private static readonly DateTime Taken = new(2026, 12, 17, 10, 15, 0);

    [Fact]
    public async Task Copies_verifies_and_erases_only_successful_items()
    {
        using var dir = new TempDir();
        var device = new FakeDevice();
        var ok = device.Add("ok.jpg", 5000, Taken);
        var broken = device.Add("broken.jpg", 100, Taken);
        var truncated = device.Add("short.jpg", 100, Taken);
        device.FailCopy.Add("broken.jpg");
        device.ShortCopy.Add("short.jpg");
        var history = ImportHistory.Load(dir["history.json"]);

        var result = await ImportRunner.RunAsync(device,
            [new(ok, dir["out", "ok.jpg"]), new(broken, dir["out", "broken.jpg"]), new(truncated, dir["out", "short.jpg"])],
            history, () => true, null, CancellationToken.None);

        Assert.Equal([dir["out", "ok.jpg"]], result.ImportedFiles);
        Assert.Equal(device.Content["ok.jpg"], File.ReadAllBytes(dir["out", "ok.jpg"]));
        Assert.Equal(Taken, File.GetLastWriteTime(dir["out", "ok.jpg"]));
        Assert.Equal(["ok.jpg"], device.Deleted);
        Assert.Equal(["broken.jpg", "short.jpg"], result.Failures.Select(f => f.Item.Name));
        Assert.Equal(["ok.jpg"], Directory.GetFiles(dir["out"]).Select(Path.GetFileName));

        var reloaded = ImportHistory.Load(dir["history.json"]);
        Assert.True(reloaded.Contains(ok));
        Assert.False(reloaded.Contains(broken));
        Assert.False(reloaded.Contains(truncated));
    }

    [Fact]
    public async Task Existing_files_are_never_overwritten()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(dir["out"]);
        File.WriteAllText(dir["out", "a.jpg"], "keep me");
        var device = new FakeDevice();
        var a1 = device.Add("a.jpg", 10, Taken);
        var a2 = device.Add("a2.jpg", 10, Taken);

        var result = await ImportRunner.RunAsync(device,
            [new(a1, dir["out", "a.jpg"]), new(a2, dir["out", "a.jpg"])],
            null, () => false, null, CancellationToken.None);

        Assert.Equal([dir["out", "a (2).jpg"], dir["out", "a (3).jpg"]], result.ImportedFiles);
        Assert.Equal("keep me", File.ReadAllText(dir["out", "a.jpg"]));
    }

    [Fact]
    public async Task Erase_choice_is_read_after_copying()
    {
        using var dir = new TempDir();
        var device = new FakeDevice();
        var a = device.Add("a.jpg", 10, Taken);
        var erase = false;
        device.OnCopy = _ => erase = true; // user ticks "Erase after importing" while copying

        await ImportRunner.RunAsync(device, [new(a, dir["a.jpg"])], null, () => erase, null, CancellationToken.None);

        Assert.Equal(["a.jpg"], device.Deleted);
    }

    [Fact]
    public async Task Cancel_keeps_finished_files_and_erases_nothing()
    {
        using var dir = new TempDir();
        using var cts = new CancellationTokenSource();
        var device = new FakeDevice();
        var a = device.Add("a.jpg", 10, Taken);
        var b = device.Add("b.jpg", 10, Taken);
        device.OnCopy = item => { if (item.Name == "a.jpg") cts.Cancel(); };
        var history = ImportHistory.Load(dir["history.json"]);

        var result = await ImportRunner.RunAsync(device, [new(a, dir["a.jpg"]), new(b, dir["b.jpg"])],
            history, () => true, null, cts.Token);

        Assert.True(result.Cancelled);
        Assert.Empty(device.Deleted);
        Assert.Empty(result.Failures);
        Assert.False(File.Exists(dir["b.jpg"]));
        // a.jpg's write observed the cancelled token; either way no partial file may remain.
        Assert.Empty(Directory.GetFiles(dir.Path, "*.importing"));
        Assert.Equal(File.Exists(dir["a.jpg"]), ImportHistory.Load(dir["history.json"]).Contains(a));
    }

    [Fact]
    public async Task Delete_failure_is_reported_but_import_counts()
    {
        using var dir = new TempDir();
        var device = new FakeDevice();
        var a = device.Add("a.jpg", 10, Taken);
        device.FailDelete.Add("a.jpg");

        var result = await ImportRunner.RunAsync(device, [new(a, dir["a.jpg"])], null, () => true, null, CancellationToken.None);

        Assert.Single(result.ImportedFiles);
        Assert.Equal(0, result.Deleted);
        Assert.StartsWith("Imported, but not erased", Assert.Single(result.Failures).Message);
    }
}

public class PersistenceTests
{
    [Fact]
    public void History_survives_reload_and_ignores_corrupt_files()
    {
        using var dir = new TempDir();
        var file = ImportHistory.FileFor(dir.Path, @"\\?\usb#vid_18d1&pid_4ee1#SERIAL");
        var item = new MediaItem(@"\Phone\DCIM\a.jpg", "a.jpg", "puid", 10, DateTime.Now, MediaKind.Photo);

        var history = ImportHistory.Load(file);
        history.Add(item);
        history.Save();
        Assert.True(ImportHistory.Load(file).Contains(item));
        Assert.False(ImportHistory.Load(file).Contains(item with { Size = 11 }));

        File.WriteAllText(file, "{not json");
        Assert.False(ImportHistory.Load(file).Contains(item));
    }

    [Fact]
    public void Settings_round_trip_and_fall_back_to_defaults()
    {
        using var dir = new TempDir();
        var file = dir["settings.json"];

        var defaults = ImportSettings.Load(file, "P", "V");
        Assert.Equal(("P", "V", Grouping.DefaultStepIndex), (defaults.PhotosFolder, defaults.VideosFolder, defaults.GroupingStepIndex));

        defaults.FolderName = FolderNameFormat.Name;
        defaults.DeleteAfterImport = true;
        defaults.Save(file);
        var loaded = ImportSettings.Load(file, "x", "y");
        Assert.Equal((FolderNameFormat.Name, true, "P"), (loaded.FolderName, loaded.DeleteAfterImport, loaded.PhotosFolder));

        File.WriteAllText(file, "garbage");
        Assert.Equal("x", ImportSettings.Load(file, "x", "y").PhotosFolder);
    }
}
