using MWH.KeyPressCounter;

namespace KeyPressCounter.SmokeTests;

[TestClass]
public sealed class SmokeTests
{
    [TestMethod]
    public void CounterIncrementAndUpdateMetricsTracksTotalsAndPeak()
    {
        var counter = new Counter();

        counter.Increment();
        counter.Increment();
        counter.UpdateIntervalMetrics();

        Assert.AreEqual(2, counter.TotalCount);
        Assert.AreEqual(2, counter.MaxPerInterval);
        Assert.AreEqual(0, counter.CurrentCount);
    }

    [TestMethod]
    public void CounterTwoIdleIntervalsTracksLongestIdleInterval()
    {
        var counter = new Counter();

        counter.UpdateIntervalMetrics();
        counter.UpdateIntervalMetrics();

        Assert.AreEqual(2, counter.LongestIntervalWithoutIncrement);
    }

    [TestMethod]
    public void AppConfigDefaultPathsAreComposedFromDirectoryAndFileNames()
    {
        var config = new AppConfig();

        string expectedActivityPath = Path.Combine(config.LogDirectory, config.ActivityLogFileName);
        string expectedSummaryPath = Path.Combine(config.LogDirectory, config.DailySummaryLogFileName);

        Assert.AreEqual(expectedActivityPath, config.GetActivityLogPath());
        Assert.AreEqual(expectedSummaryPath, config.GetDailySummaryLogPath());
    }

    [TestMethod]
    public void AppConfigDefaultLogDirectoryIsUnderLocalAppData()
    {
        var config = new AppConfig();
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        StringAssert.StartsWith(config.LogDirectory, localAppData);
    }

    [TestMethod]
    public void AppConfigMigrateLegacyLogDirectoryMovesLogsAndUpdatesPath()
    {
        string root = Path.Combine(Path.GetTempPath(), "KpcTest-" + Guid.NewGuid().ToString("N"));
        string legacy = Path.Combine(root, "Documents");
        string target = Path.Combine(root, "Logs");
        Directory.CreateDirectory(legacy);
        try
        {
            var config = new AppConfig { LogDirectory = legacy + Path.DirectorySeparatorChar };
            File.WriteAllText(Path.Combine(legacy, config.ActivityLogFileName), "activity");

            bool changed = config.MigrateLegacyLogDirectory(legacy, target);

            Assert.IsTrue(changed);
            Assert.AreEqual(target, config.LogDirectory);
            Assert.AreEqual("activity", File.ReadAllText(Path.Combine(target, config.ActivityLogFileName)));
            Assert.IsFalse(File.Exists(Path.Combine(legacy, config.ActivityLogFileName)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void AppConfigMigrateLegacyLogDirectoryKeepsCustomDirectory()
    {
        var config = new AppConfig { LogDirectory = @"D:\MyLogs" };

        bool changed = config.MigrateLegacyLogDirectory(@"C:\Users\someone\Documents", @"C:\new");

        Assert.IsFalse(changed);
        Assert.AreEqual(@"D:\MyLogs", config.LogDirectory);
    }
}
