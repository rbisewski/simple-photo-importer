using PhotoImporter.Core;

namespace PhotoImporter.Core.Tests;

public class CaptureDateTests
{
    [Theory]
    [InlineData("IMG_20261217_101500.jpg", "2026-12-17T10:15:00")]
    [InlineData("VID_20261217_101500.mp4", "2026-12-17T10:15:00")]
    [InlineData("PXL_20261217_101500123.jpg", "2026-12-17T10:15:00")]
    [InlineData("PXL_20261217_101500123.MP.jpg", "2026-12-17T10:15:00")]
    [InlineData("20261217_101500.jpg", "2026-12-17T10:15:00")]
    [InlineData("Screenshot_20261217-101500_Chrome.jpg", "2026-12-17T10:15:00")]
    [InlineData("Screenshot_2026-12-17-10-15-00-123_com.app.png", "2026-12-17T10:15:00")]
    [InlineData("2026-12-17 10.15.00.jpg", "2026-12-17T10:15:00")]
    [InlineData("IMG-20261217-WA0001.jpg", "2026-12-17T00:00:00")]
    public void Parses_android_file_names(string name, string expected) =>
        Assert.Equal(DateTime.Parse(expected), CaptureDate.FromFileName(name));

    [Theory]
    [InlineData("DSC_0001.JPG")]
    [InlineData("IMG_20261399_101500.jpg")]
    [InlineData("IMG_1234.HEIC")]
    public void Returns_null_without_a_valid_date(string name) => Assert.Null(CaptureDate.FromFileName(name));

    [Fact]
    public void Prefers_authored_then_file_name_then_created_then_modified()
    {
        DateTime a = new(2020, 1, 1), c = new(2021, 1, 1), m = new(2022, 1, 1), f = new(2023, 1, 1);
        Assert.Equal(a, CaptureDate.Resolve("IMG_20261217_101500.jpg", a, c, m, f));
        Assert.Equal(new DateTime(2026, 12, 17, 10, 15, 0), CaptureDate.Resolve("IMG_20261217_101500.jpg", null, c, m, f));
        Assert.Equal(c, CaptureDate.Resolve("DSC_0001.jpg", null, c, m, f));
        Assert.Equal(m, CaptureDate.Resolve("DSC_0001.jpg", null, null, m, f));
        Assert.Equal(f, CaptureDate.Resolve("DSC_0001.jpg", null, null, null, f));
    }
}

public class ImportPathsTests
{
    private static readonly DateTime Imported = new(2026, 12, 17, 9, 0, 0);
    private static readonly DateTime First = new(2026, 12, 14, 18, 0, 0);
    private static readonly DateTime Last = new(2026, 12, 16, 8, 0, 0);

    [Theory]
    [InlineData(FolderNameFormat.DateImportedAndName, "Trip", "2026-12 Trip")]
    [InlineData(FolderNameFormat.DateTakenAndName, "Trip", "2026-12 Trip")]
    [InlineData(FolderNameFormat.DateTakenRangeAndName, "Trip", "2026-12 Trip")]
    [InlineData(FolderNameFormat.NameAndDateTaken, "Trip", "Trip 2026-12")]
    [InlineData(FolderNameFormat.Name, "Trip", "Trip")]
    [InlineData(FolderNameFormat.None, "Trip", "")]
    [InlineData(FolderNameFormat.DateTakenAndName, "  ", "2026-12")]
    [InlineData(FolderNameFormat.NameAndDateTaken, null, "2026-12")]
    [InlineData(FolderNameFormat.Name, "", "2026-12")]
    [InlineData(FolderNameFormat.DateTakenAndName, "Mum's: \"party\"?.", "2026-12 Mum's_ _party__")]
    public void Folder_names(FolderNameFormat format, string? name, string expected) =>
        Assert.Equal(expected, ImportPaths.FolderName(format, name, Imported, First, Last));

    [Fact]
    public void Date_range_spans_months_only_when_needed() =>
        Assert.Equal("2026-11 - 2027-01 Trip", ImportPaths.FolderName(FolderNameFormat.DateTakenRangeAndName, "Trip", Imported, new DateTime(2026, 11, 30, 23, 0, 0), new DateTime(2027, 1, 2)));

    [Theory]
    [InlineData(FileNameFormat.OriginalFileName, "Trip", 1, 5, "IMG_1.jpg")]
    [InlineData(FileNameFormat.Name, "Trip", 7, 5, "Trip 007.jpg")]
    [InlineData(FileNameFormat.Name, "Trip", 12, 1500, "Trip 0012.jpg")]
    [InlineData(FileNameFormat.NameAndOriginalFileName, "Trip", 1, 5, "Trip IMG_1.jpg")]
    [InlineData(FileNameFormat.Name, "", 7, 5, "IMG_1.jpg")]
    public void File_names(FileNameFormat format, string name, int sequence, int groupSize, string expected) =>
        Assert.Equal(expected, ImportPaths.FileName(format, name, "IMG_1.jpg", sequence, groupSize));

    [Fact]
    public void MakeUnique_appends_counter()
    {
        var taken = new HashSet<string> { Path.Combine("d", "a.jpg"), Path.Combine("d", "a (2).jpg") };
        Assert.Equal(Path.Combine("d", "a (3).jpg"), ImportPaths.MakeUnique(Path.Combine("d", "a.jpg"), taken.Contains));
        Assert.Equal(Path.Combine("d", "b.jpg"), ImportPaths.MakeUnique(Path.Combine("d", "b.jpg"), taken.Contains));
    }
}

public class GroupingTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 8, 0, 0);

    [Fact]
    public void Splits_when_gap_is_exceeded_and_sorts_input()
    {
        DateTime[] times = [T0.AddHours(10), T0, T0.AddHours(4), T0.AddHours(14)];
        var groups = Grouping.Split(times, t => t, TimeSpan.FromHours(4));

        Assert.Equal(2, groups.Count);
        Assert.Equal([T0, T0.AddHours(4)], groups[0]);
        Assert.Equal([T0.AddHours(10), T0.AddHours(14)], groups[1]);
    }

    [Fact]
    public void Null_gap_puts_everything_in_one_group() =>
        Assert.Single(Grouping.Split([T0, T0.AddDays(400)], t => t, null));

    [Fact]
    public void Empty_input_has_no_groups() =>
        Assert.Empty(Grouping.Split(Array.Empty<DateTime>(), t => t, TimeSpan.FromHours(1)));
}

public class ImportPlannerTests
{
    private static MediaItem Item(string name, DateTime taken, MediaKind kind = MediaKind.Photo) =>
        new($@"\Phone\DCIM\Camera\{name}", name, name, 10, taken, kind);

    [Fact]
    public void Groups_landing_in_the_same_folder_share_one_sequence_and_videos_go_to_videos_folder()
    {
        var settings = new ImportSettings
        {
            PhotosFolder = "pics",
            VideosFolder = "vids",
            FolderName = FolderNameFormat.DateTakenAndName,
            FileName = FileNameFormat.Name,
        };
        var day = new DateTime(2026, 12, 17);
        var plan = ImportPlanner.Plan(
        [
            new ImportGroupRequest("Zoo", [Item("b.jpg", day.AddHours(9)), Item("a.jpg", day.AddHours(8))]),
            new ImportGroupRequest("Zoo", [Item("c.jpg", day.AddHours(20)), Item("v.mp4", day.AddHours(21), MediaKind.Video)]),
        ], settings, day);

        Assert.Equal(
        [
            ("a.jpg", Path.Combine("pics", "2026-12 Zoo", "Zoo 001.jpg")),
            ("b.jpg", Path.Combine("pics", "2026-12 Zoo", "Zoo 002.jpg")),
            ("c.jpg", Path.Combine("pics", "2026-12 Zoo", "Zoo 003.jpg")),
            ("v.mp4", Path.Combine("vids", "2026-12 Zoo", "Zoo 001.mp4")),
        ], plan.Select(p => (p.Item.Name, p.Destination)));
    }
}
