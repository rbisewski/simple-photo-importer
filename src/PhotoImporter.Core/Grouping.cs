namespace PhotoImporter.Core;

/// <param name="Gap">A new group starts when two consecutive items are further apart than this. Null puts everything in one group.</param>
public sealed record GroupingStep(string Label, TimeSpan? Gap);

/// <summary>Time-gap grouping, with the same slider stops as the classic "Import Pictures and Videos" wizard.</summary>
public static class Grouping
{
    public static IReadOnlyList<GroupingStep> Steps { get; } =
    [
        new("30 minutes", TimeSpan.FromMinutes(30)),
        new("1 hour", TimeSpan.FromHours(1)),
        new("2 hours", TimeSpan.FromHours(2)),
        new("4 hours", TimeSpan.FromHours(4)),
        new("6 hours", TimeSpan.FromHours(6)),
        new("8 hours", TimeSpan.FromHours(8)),
        new("12 hours", TimeSpan.FromHours(12)),
        new("1 day", TimeSpan.FromDays(1)),
        new("2 days", TimeSpan.FromDays(2)),
        new("4 days", TimeSpan.FromDays(4)),
        new("8 days", TimeSpan.FromDays(8)),
        new("16 days", TimeSpan.FromDays(16)),
        new("30 days", TimeSpan.FromDays(30)),
        new("All items in one group", null),
    ];

    public const int DefaultStepIndex = 3;

    /// <summary>Sorts by time and splits wherever the gap between neighbours exceeds <paramref name="gap"/>.</summary>
    public static List<List<T>> Split<T>(IEnumerable<T> items, Func<T, DateTime> taken, TimeSpan? gap)
    {
        var groups = new List<List<T>>();
        List<T>? current = null;
        DateTime previous = default;

        foreach (var item in items.OrderBy(taken))
        {
            var time = taken(item);
            if (current is null || (gap is { } g && time - previous > g))
            {
                current = [];
                groups.Add(current);
            }
            current.Add(item);
            previous = time;
        }

        return groups;
    }
}
