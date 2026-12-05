using MWH.KeyPressCounter;
using MWH.KeyPressCounter.Ui;

namespace KeyPressCounter.SmokeTests;

[TestClass]
public sealed class DashboardHelperTests
{
    [TestMethod]
    public void LogTailReturnsLastLinesInOrder()
    {
        string path = Path.Combine(Path.GetTempPath(), $"KpcTail-{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllLines(path, Enumerable.Range(1, 10).Select(i => $"line {i}"));

            IReadOnlyList<string> lines = LogTail.ReadLastLines(path, 3);

            CollectionAssert.AreEqual(new[] { "line 8", "line 9", "line 10" }, lines.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void LogTailSkipsPartialFirstLineWhenReadingFromMiddle()
    {
        string path = Path.Combine(Path.GetTempPath(), $"KpcTail-{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllLines(path, Enumerable.Range(1, 100).Select(i => $"entry {i:000}"));

            // Each line is 11 bytes with CRLF; 30 bytes starts mid-line.
            IReadOnlyList<string> lines = LogTail.ReadLastLines(path, 50, maxBytes: 30);

            Assert.IsTrue(lines.All(l => l.StartsWith("entry ", StringComparison.Ordinal)), string.Join("|", lines));
            Assert.AreEqual("entry 100", lines[^1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void LogTailReadsWhileAnotherWriterHasTheFileOpen()
    {
        string path = Path.Combine(Path.GetTempPath(), $"KpcTail-{Guid.NewGuid():N}.txt");
        try
        {
            using (var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)))
            {
                writer.WriteLine("first");
                writer.Flush();

                IReadOnlyList<string> lines = LogTail.ReadLastLines(path, 5);

                CollectionAssert.AreEqual(new[] { "first" }, lines.ToArray());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void LogTailMissingFileReturnsEmpty()
    {
        Assert.AreEqual(0, LogTail.ReadLastLines(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.txt"), 5).Count);
    }

    [TestMethod]
    [DataRow(0f, 1f)]
    [DataRow(0.7f, 1f)]
    [DataRow(1.5f, 2f)]
    [DataRow(2.2f, 2.5f)]
    [DataRow(37f, 50f)]
    [DataRow(840f, 1000f)]
    public void ChartScaleRoundsUpToNiceValue(float input, float expected)
    {
        Assert.AreEqual(expected, LiveChart.NiceCeiling(input), 0.0001f);
    }

    [TestMethod]
    public void NetworkCounterInstanceMatchesAdapterWithReplacedCharacters()
    {
        string[] instances = ["Realtek Gaming 2.5GbE Family Controller", "Intel[R] Wi-Fi 6 AX201 160MHz _2"];

        Assert.AreEqual("Intel[R] Wi-Fi 6 AX201 160MHz _2",
            SystemPerformanceMonitor.FindCounterInstance("Intel(R) Wi-Fi 6 AX201 160MHz #2", instances));
        Assert.AreEqual("Realtek Gaming 2.5GbE Family Controller",
            SystemPerformanceMonitor.FindCounterInstance("Realtek Gaming 2.5GbE Family Controller", instances));
        Assert.IsNull(SystemPerformanceMonitor.FindCounterInstance("Hyper-V Virtual Ethernet Adapter #2", instances));
    }

    [TestMethod]
    public void DurationsUseTheLargestUsefulUnits()
    {
        Assert.AreEqual("45s", StatsForm.FormatDuration(TimeSpan.FromSeconds(45)));
        Assert.AreEqual("3m 07s", StatsForm.FormatDuration(TimeSpan.FromSeconds(187)));
        Assert.AreEqual("2h 05m", StatsForm.FormatDuration(TimeSpan.FromMinutes(125)));
        Assert.AreEqual("1d 3h", StatsForm.FormatDuration(TimeSpan.FromHours(27)));
        Assert.AreEqual("0s", StatsForm.FormatDuration(TimeSpan.FromSeconds(-5)));
    }

    [TestMethod]
    public void RatesSwitchUnitsAtBoundaries()
    {
        Assert.AreEqual(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0} KB/s", 512f), StatsForm.FormatRate(512));
        Assert.AreEqual(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.0} MB/s", 2f), StatsForm.FormatRate(2048));
    }
}
