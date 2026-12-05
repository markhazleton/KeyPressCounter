using System.Text.Json;
using MWH.KeyPressCounter;

namespace KeyPressCounter.SmokeTests;

[TestClass]
public sealed class ActivityStatisticsTests
{
    [TestMethod]
    public void ResetDropsPendingInputAndThePreviousIdleStreak()
    {
        var activity = new ActivityStatistics();
        activity.CompleteInterval(includeEmptyInterval: true);
        activity.CompleteInterval(includeEmptyInterval: true);
        activity.CountKeystroke();

        ActivitySnapshot previous = activity.SnapshotAndReset();
        ActivitySnapshot next = activity.CompleteInterval(includeEmptyInterval: true);

        Assert.AreEqual(1, previous.Keystrokes.TotalCount);
        Assert.AreEqual(2, previous.Clicks.LongestIntervalWithoutIncrement);
        Assert.AreEqual(0, next.Keystrokes.TotalCount);
        Assert.AreEqual(0, next.Keystrokes.MaxPerInterval);
        Assert.AreEqual(1, next.Clicks.LongestIntervalWithoutIncrement);
    }

    [TestMethod]
    public async Task InputsDuringDailyWriteBelongToTheNewPeriod()
    {
        var activity = new ActivityStatistics();
        var log = new DailySummaryLog(activity, 60);
        var allowWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? entry = null;
        activity.CountKeystroke();
        activity.CountClick();

        Task writing = log.CompleteDayAsync(new DateTime(2026, 12, 4), line =>
        {
            entry = line;
            return allowWrite.Task;
        });
        try
        {
            activity.CountKeystroke();
            activity.CountClick();
            activity.CountClick();
        }
        finally
        {
            allowWrite.SetResult();
        }

        await writing;

        Assert.IsNotNull(entry);
        StringAssert.StartsWith(entry, "2026-12-04: Total Keystrokes: 1, Total Mouse Clicks: 1,");
        ActivitySnapshot current = activity.GetSnapshot();
        Assert.AreEqual(1, current.Keystrokes.TotalCount);
        Assert.AreEqual(2, current.Clicks.TotalCount);
    }

    [TestMethod]
    public async Task FailedDailyWriteRetriesTheOriginalEntryBeforeTheNextSummary()
    {
        var activity = new ActivityStatistics();
        var log = new DailySummaryLog(activity, 30);
        var day = new DateTime(2026, 12, 4);
        activity.CountKeystroke();
        string? failedEntry = null;

        await Assert.ThrowsExactlyAsync<IOException>(() => log.CompleteDayAsync(day, line =>
        {
            failedEntry = line;
            return Task.FromException(new IOException("Log unavailable"));
        }));

        activity.CountClick();
        activity.CompleteInterval(includeEmptyInterval: true);
        activity.CompleteInterval(includeEmptyInterval: true);
        var entries = new List<string>();
        await log.CompleteDayAsync(day.AddDays(1), line =>
        {
            entries.Add(line);
            return Task.CompletedTask;
        });

        Assert.HasCount(2, entries);
        Assert.AreEqual(failedEntry, entries[0]);
        StringAssert.StartsWith(entries[1], "2026-12-05: Total Keystrokes: 0, Total Mouse Clicks: 1,");
        StringAssert.Contains(entries[1], $"Longest No Click Period: {0.5:0.##} minutes");
        Assert.AreEqual(0, activity.GetSnapshot().Clicks.TotalCount);
    }

    [TestMethod]
    [DataRow(30, 60.0, 1.0)]
    [DataRow(60, 30.0, 2.0)]
    [DataRow(120, 15.0, 4.0)]
    public void SnapshotReportsRatesAndIdleTimeInMinutes(int intervalSeconds, double rate, double idleMinutes)
    {
        var activity = new ActivityStatistics();
        for (int i = 0; i < 30; i++)
        {
            activity.CountKeystroke();
            activity.CountClick();
        }

        activity.CompleteInterval(includeEmptyInterval: true);
        activity.CompleteInterval(includeEmptyInterval: true);
        ActivitySnapshot snapshot = activity.CompleteInterval(includeEmptyInterval: true);

        Assert.AreEqual(rate, snapshot.Keystrokes.PeakPerMinute(intervalSeconds));
        Assert.AreEqual(rate, snapshot.Clicks.PeakPerMinute(intervalSeconds));
        Assert.AreEqual(idleMinutes, snapshot.Clicks.LongestInactiveMinutes(intervalSeconds));
    }

    [TestMethod]
    public void FilteredIdleTicksDoNotMergeSamplesOrExtendAnInactiveStreak()
    {
        var activity = new ActivityStatistics();
        activity.CountKeystroke();
        activity.CompleteInterval(includeEmptyInterval: false);
        activity.CompleteInterval(includeEmptyInterval: true);
        activity.CompleteInterval(includeEmptyInterval: false);
        activity.CountKeystroke();
        ActivitySnapshot snapshot = activity.CompleteInterval(includeEmptyInterval: true);

        Assert.AreEqual(2, snapshot.Keystrokes.TotalCount);
        Assert.AreEqual(1, snapshot.Keystrokes.MaxPerInterval);
        Assert.AreEqual(1, snapshot.Clicks.LongestIntervalWithoutIncrement);
    }

    [TestMethod]
    [DataRow(0, -1, 60, 300)]
    [DataRow(-1, 0, 60, 300)]
    [DataRow(2_147_484, 4_294_968, 60, 300)]
    [DataRow(2_147_483, 4_294_967, 2_147_483, 4_294_967)]
    [DataRow(1, 1, 1, 1)]
    [DataRow(30, 120, 30, 120)]
    public void DeserializationValidatesEachTimingSettingAndPreservesOtherSettings(
        int interval, int idle, int expectedInterval, int expectedIdle)
    {
        string json = $$"""
            { "LogIntervalSeconds": {{interval}}, "IdleThresholdSeconds": {{idle}},
              "ActivityLogFileName": "custom.txt", "DetectIdlePeriods": false }
            """;

        AppConfig? config = JsonSerializer.Deserialize<AppConfig>(json);

        Assert.IsNotNull(config);
        Assert.AreEqual(expectedInterval, config.LogIntervalSeconds);
        Assert.AreEqual(expectedIdle, config.IdleThresholdSeconds);
        Assert.AreEqual("custom.txt", config.ActivityLogFileName);
        Assert.IsFalse(config.DetectIdlePeriods);
        using var timer = new System.Timers.Timer(TimeSpan.FromSeconds(config.LogIntervalSeconds).TotalMilliseconds);
        Assert.AreEqual(expectedInterval * 1000.0, timer.Interval);
    }
}
