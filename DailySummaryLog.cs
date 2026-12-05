namespace MWH.KeyPressCounter;

// Called by the one-shot daily timer, which rearms after the write attempt completes.
internal sealed class DailySummaryLog(ActivityStatistics statistics, int intervalSeconds)
{
    private readonly Queue<string> pending = new();

    internal async Task CompleteDayAsync(DateTime day, Func<string, Task> appendAsync)
    {
        ActivitySnapshot snapshot = statistics.SnapshotAndReset();
        var start = new DateTimeOffset(day.Date);
        var end = new DateTimeOffset(day.Date.AddDays(1));
        double averageClicksPerMinute = snapshot.Clicks.TotalCount / (end - start).TotalMinutes;

        pending.Enqueue(
            $"{day:yyyy-MM-dd}: Total Keystrokes: {snapshot.Keystrokes.TotalCount}, " +
            $"Total Mouse Clicks: {snapshot.Clicks.TotalCount}, " +
            $"Avg Clicks/Min: {averageClicksPerMinute:F2}, " +
            $"Longest No Click Period: {snapshot.Clicks.LongestInactiveMinutes(intervalSeconds):0.##} minutes" +
            Environment.NewLine);

        while (pending.TryPeek(out string? entry))
        {
            await appendAsync(entry).ConfigureAwait(false);
            pending.Dequeue();
        }
    }
}
