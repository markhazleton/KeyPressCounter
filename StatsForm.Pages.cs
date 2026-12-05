using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using MWH.KeyPressCounter.Ui;

namespace MWH.KeyPressCounter;

internal sealed partial class StatsForm
{
    private static readonly TimeSpan ProcessRefreshInterval = TimeSpan.FromSeconds(5);
    private const int LogPreviewLines = 60;

    // ── Overview ────────────────────────────────────────────────────────
    private MetricTile keysTile = null!, clicksTile = null!, peakKeysTile = null!, peakClicksTile = null!;
    private MetricTile longestPauseTile = null!, lastInputTile = null!, runningTile = null!, summaryTile = null!;
    private LiveChart activityChart = null!;
    private ChartSeries keySeries = null!, clickSeries = null!;
    private readonly Queue<int> keysLastMinute = new(61);
    private readonly Queue<int> clicksLastMinute = new(61);
    private int keysMinuteSum, clicksMinuteSum;
    private int lastKeyTotal = -1, lastClickTotal = -1;

    // ── Performance ─────────────────────────────────────────────────────
    private PageHeading performanceHeading = null!;
    private MetricTile cpuTile = null!, memoryTile = null!, diskTile = null!, networkTile = null!;
    private LiveChart cpuMemoryChart = null!, ioChart = null!;
    private ChartSeries cpuSeries = null!, memorySeries = null!;
    private ChartSeries diskReadSeries = null!, diskWriteSeries = null!, netDownSeries = null!, netUpSeries = null!;

    // ── Processes ───────────────────────────────────────────────────────
    private PageHeading processesHeading = null!;
    private BufferedListView processList = null!;
    private TextBox processFilter = null!;
    private IReadOnlyList<ProcessRow> processRows = [];
    private int processSortColumn = 2;
    private bool processSortDescending = true;
    private bool processSampling;
    private DateTime lastProcessSample = DateTime.MinValue;

    // ── System ──────────────────────────────────────────────────────────
    private Label graphicsValue = null!;
    private Panel drivesPanel = null!;
    private bool systemDetailsLoaded;

    // ── Logs ────────────────────────────────────────────────────────────
    private PageHeading logsHeading = null!;
    private Label activityLogDetail = null!, summaryLogDetail = null!;
    private TextBox activityLogPreview = null!, summaryLogPreview = null!;
    private bool logsLoading;

    // ── Settings ────────────────────────────────────────────────────────
    private CheckBox startWithWindowsCheck = null!, detectIdleCheck = null!;
    private NumericUpDown idleThresholdInput = null!;
    private Label settingsStatus = null!;
    private bool syncingSettings;

    // ════════════════════════════════════════════════════════════════════
    // Overview
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildOverviewPage()
    {
        TableLayoutPanel grid = NewPageGrid(4, SizeType.AutoSize, SizeType.Absolute, SizeType.Absolute, SizeType.Percent);
        grid.RowStyles[1].Height = 132;
        grid.RowStyles[2].Height = 132;
        grid.RowStyles[3].Height = 100;

        AddSpanning(grid, new PageHeading("Overview",
            "Live keyboard and mouse activity. KeyPressCounter counts input; it never records what you type."), 0, 4);

        keysTile = new MetricTile("Keystrokes", BrandTheme.Keyboard, "");
        clicksTile = new MetricTile("Mouse clicks", BrandTheme.Mouse, "");
        peakKeysTile = new MetricTile("Peak typing", BrandTheme.Keyboard, "");
        peakClicksTile = new MetricTile("Peak clicking", BrandTheme.Mouse, "");
        longestPauseTile = new MetricTile("Longest click break", BrandTheme.Muted, "");
        lastInputTile = new MetricTile("Since last input", BrandTheme.Good, "");
        runningTile = new MetricTile("Running for", BrandTheme.Muted, "");
        summaryTile = new MetricTile("Next daily summary", BrandTheme.Spark, "");

        MetricTile[] tiles = [keysTile, clicksTile, peakKeysTile, peakClicksTile, longestPauseTile, lastInputTile, runningTile, summaryTile];
        for (int i = 0; i < tiles.Length; i++)
        {
            grid.Controls.Add(tiles[i], i % 4, 1 + i / 4);
        }

        activityChart = new LiveChart("Input activity")
        {
            Caption = "Keystrokes and clicks per second over the last two minutes",
            Format = v => v.ToString("0", CultureInfo.CurrentCulture)
        };
        keySeries = activityChart.AddSeries("Keys/s", BrandTheme.SeriesSpark, HistorySeconds);
        clickSeries = activityChart.AddSeries("Clicks/s", BrandTheme.SeriesTeal, HistorySeconds);
        AddSpanning(grid, activityChart, 3, 4);

        return grid;
    }

    private void UpdateOverview(ActivitySnapshot snapshot, int idleSeconds)
    {
        int keys = snapshot.Keystrokes.TotalCount;
        int clicks = snapshot.Clicks.TotalCount;
        int keyDelta = Delta(keys, ref lastKeyTotal);
        int clickDelta = Delta(clicks, ref lastClickTotal);
        PushMinute(keysLastMinute, ref keysMinuteSum, keyDelta);
        PushMinute(clicksLastMinute, ref clicksMinuteSum, clickDelta);
        keySeries.Add(keyDelta);
        clickSeries.Add(clickDelta);

        int interval = config.LogIntervalSeconds;
        keysTile.SetValue(keys.ToString("N0", CultureInfo.CurrentCulture), $"{keysMinuteSum:N0} in the last minute");
        clicksTile.SetValue(clicks.ToString("N0", CultureInfo.CurrentCulture), $"{clicksMinuteSum:N0} in the last minute");
        peakKeysTile.SetValue(snapshot.Keystrokes.PeakPerMinute(interval).ToString("N0", CultureInfo.CurrentCulture), "keys per minute, best interval");
        peakClicksTile.SetValue(snapshot.Clicks.PeakPerMinute(interval).ToString("N0", CultureInfo.CurrentCulture), "clicks per minute, best interval");
        longestPauseTile.SetValue(FormatDuration(TimeSpan.FromMinutes(snapshot.Clicks.LongestInactiveMinutes(interval))), "longest run without a click");

        lastInputTile.SetValue(idleSeconds < 2 ? "Active" : FormatDuration(TimeSpan.FromSeconds(idleSeconds)),
            config.DetectIdlePeriods
                ? $"pauses after {FormatDuration(TimeSpan.FromSeconds(config.IdleThresholdSeconds))} idle"
                : "idle detection is off");
        runningTile.SetValue(FormatDuration(DateTime.Now - appStarted), $"since {appStarted.ToString("g", CultureInfo.CurrentCulture)}");
        summaryTile.SetValue(FormatDuration(DateTime.Today.AddDays(1) - DateTime.Now), "counters reset at midnight");

        if (currentPage == DashboardPage.Overview) activityChart.Refresh(updateAccessibleText: true);
    }

    private static int Delta(int total, ref int lastTotal)
    {
        // A drop in the total means the counters were reset.
        int delta = lastTotal < 0 ? 0 : total >= lastTotal ? total - lastTotal : total;
        lastTotal = total;
        return delta;
    }

    private static void PushMinute(Queue<int> window, ref int sum, int value)
    {
        window.Enqueue(value);
        sum += value;
        while (window.Count > 60) sum -= window.Dequeue();
    }

    // ════════════════════════════════════════════════════════════════════
    // Performance
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildPerformancePage()
    {
        TableLayoutPanel grid = NewPageGrid(4, SizeType.AutoSize, SizeType.Absolute, SizeType.Percent, SizeType.AutoSize);
        grid.RowStyles[1].Height = 132;
        grid.RowStyles[2].Height = 100;

        performanceHeading = new PageHeading("Performance", $"Live system load across {monitor.ProcessorCount} logical processors.");
        AddSpanning(grid, performanceHeading, 0, 4);

        cpuTile = new MetricTile("Processor", BrandTheme.Spark, "");
        memoryTile = new MetricTile("Memory", BrandTheme.Mouse, "");
        diskTile = new MetricTile("Disk", BrandTheme.Muted, "");
        networkTile = new MetricTile("Network", BrandTheme.Muted, "");
        grid.Controls.Add(cpuTile, 0, 1);
        grid.Controls.Add(memoryTile, 1, 1);
        grid.Controls.Add(diskTile, 2, 1);
        grid.Controls.Add(networkTile, 3, 1);

        cpuMemoryChart = new LiveChart("Processor and memory")
        {
            Caption = "Percent used, last two minutes",
            FixedMax = 100,
            Format = v => $"{v:0}%"
        };
        cpuSeries = cpuMemoryChart.AddSeries("CPU", BrandTheme.SeriesSpark, HistorySeconds);
        memorySeries = cpuMemoryChart.AddSeries("Memory", BrandTheme.SeriesTeal, HistorySeconds);

        ioChart = new LiveChart("Disk and network")
        {
            Caption = "Throughput, last two minutes",
            Format = FormatRate
        };
        diskReadSeries = ioChart.AddSeries("Read", BrandTheme.SeriesSand, HistorySeconds);
        diskWriteSeries = ioChart.AddSeries("Write", BrandTheme.SeriesSpark, HistorySeconds);
        netDownSeries = ioChart.AddSeries("Down", BrandTheme.SeriesTeal, HistorySeconds);
        netUpSeries = ioChart.AddSeries("Up", BrandTheme.SeriesStone, HistorySeconds);

        grid.Controls.Add(cpuMemoryChart, 0, 2);
        grid.SetColumnSpan(cpuMemoryChart, 2);
        grid.Controls.Add(ioChart, 2, 2);
        grid.SetColumnSpan(ioChart, 2);

        Button copy = MakeButton("Copy summary", null);
        copy.Click += async (_, _) => await CopyWithFeedbackAsync(copy, monitor.GetPerformanceSummary);
        AddSpanning(grid, ButtonRow(
            MakeButton("Task Manager", (_, _) => Launch("taskmgr.exe")),
            MakeButton("Resource Monitor", (_, _) => Launch("resmon.exe")),
            MakeButton("Performance Monitor", (_, _) => Launch("perfmon.exe")),
            copy), 3, 4);

        return grid;
    }

    private void UpdatePerformance(PerformanceSample sample)
    {
        cpuSeries.Add(sample.Cpu);
        memorySeries.Add(sample.MemoryPercent);
        diskReadSeries.Add(sample.DiskRead);
        diskWriteSeries.Add(sample.DiskWrite);
        netDownSeries.Add(sample.NetDown);
        netUpSeries.Add(sample.NetUp);

        if (currentPage != DashboardPage.Performance) return;

        // The monitor reports -1 when a counter cannot be read.
        cpuTile.SetValue(sample.Cpu < 0 ? "n/a" : $"{sample.Cpu:0}%", $"{monitor.ProcessorCount} logical processors");
        memoryTile.SetValue($"{sample.MemoryPercent:0}%", $"{sample.MemoryUsedGB:0.0} of {sample.MemoryTotalGB:0.0} GB in use");
        diskTile.SetValue(RateTotal(sample.DiskRead, sample.DiskWrite), $"read {Rate(sample.DiskRead)}  ·  write {Rate(sample.DiskWrite)}");
        networkTile.SetValue(RateTotal(sample.NetDown, sample.NetUp), $"down {Rate(sample.NetDown)}  ·  up {Rate(sample.NetUp)}");
        performanceHeading.Subtitle = $"Live system load across {monitor.ProcessorCount} logical processors.  System up {monitor.SystemUptime}.";
        cpuMemoryChart.Refresh(updateAccessibleText: true);
        ioChart.Refresh(updateAccessibleText: true);
    }

    private static string Rate(float value) => value < 0 ? "n/a" : FormatRate(value);

    private static string RateTotal(float a, float b) =>
        a < 0 && b < 0 ? "n/a" : FormatRate(Math.Max(0, a) + Math.Max(0, b));

    // ════════════════════════════════════════════════════════════════════
    // Processes
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildProcessesPage()
    {
        TableLayoutPanel grid = NewPageGrid(1, SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent);
        grid.RowStyles[2].Height = 100;

        processesHeading = new PageHeading("Processes", "Sampling running processes…");
        grid.Controls.Add(processesHeading, 0, 0);

        processFilter = new TextBox
        {
            Width = 260,
            PlaceholderText = "Filter by name",
            Margin = new Padding(0, 2, 12, 0),
            AccessibleName = "Filter processes by name"
        };
        processFilter.TextChanged += (_, _) => PopulateProcessList();
        grid.Controls.Add(ButtonRow(
            processFilter,
            MakeButton("Refresh now", (_, _) => RefreshProcessesAsync()),
            MakeButton("Task Manager", (_, _) => Launch("taskmgr.exe"))), 0, 1);

        processList = new BufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            BorderStyle = BorderStyle.None,
            BackColor = BrandTheme.Card,
            ForeColor = BrandTheme.Text,
            AccessibleName = "Running processes"
        };
        processList.Columns.Add("Process", 300);
        processList.Columns.Add("PID", 90, HorizontalAlignment.Right);
        processList.Columns.Add("Memory", 130, HorizontalAlignment.Right);
        processList.Columns.Add("CPU time", 130, HorizontalAlignment.Right);
        processList.ColumnClick += (_, e) =>
        {
            processSortDescending = e.Column == processSortColumn ? !processSortDescending : e.Column >= 2;
            processSortColumn = e.Column;
            PopulateProcessList();
        };

        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        card.Controls.Add(processList);
        grid.Controls.Add(card, 0, 2);
        return grid;
    }

    private async void RefreshProcessesAsync()
    {
        if (processSampling) return;
        processSampling = true;
        try
        {
            IReadOnlyList<ProcessRow> rows = await Task.Run(ProcessSampler.Sample);
            if (IsDisposed) return;
            processRows = rows;
            lastProcessSample = DateTime.Now;
            PopulateProcessList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error sampling processes: {ex.Message}");
            if (!IsDisposed) processesHeading.Subtitle = $"Could not read running processes: {ex.Message}";
        }
        finally
        {
            processSampling = false;
        }
    }

    private void PopulateProcessList()
    {
        string filter = processFilter.Text.Trim();
        IEnumerable<ProcessRow> rows = processRows;
        if (filter.Length > 0)
        {
            rows = rows.Where(r => r.Name.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        rows = processSortColumn switch
        {
            0 => processSortDescending ? rows.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase) : rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            1 => processSortDescending ? rows.OrderByDescending(r => r.Id) : rows.OrderBy(r => r.Id),
            3 => processSortDescending ? rows.OrderByDescending(r => r.CpuSeconds) : rows.OrderBy(r => r.CpuSeconds),
            _ => processSortDescending ? rows.OrderByDescending(r => r.MemoryMB) : rows.OrderBy(r => r.MemoryMB)
        };

        ProcessRow[] shown = rows.ToArray();
        int? selectedId = processList.SelectedItems.Count > 0 ? ((ProcessRow)processList.SelectedItems[0].Tag!).Id : null;
        int topIndex = processList.TopItem?.Index ?? 0;

        processList.BeginUpdate();
        try
        {
            processList.Items.Clear();
            var items = new ListViewItem[shown.Length];
            for (int i = 0; i < shown.Length; i++)
            {
                ProcessRow row = shown[i];
                items[i] = new ListViewItem([
                    row.Name,
                    row.Id.ToString(CultureInfo.CurrentCulture),
                    $"{row.MemoryMB:N1} MB",
                    FormatCpuTime(row.CpuSeconds)
                ]) { Tag = row };
            }
            processList.Items.AddRange(items);

            if (selectedId is int id)
            {
                ListViewItem? match = items.FirstOrDefault(item => ((ProcessRow)item.Tag!).Id == id);
                if (match is not null) match.Selected = true;
            }
            if (items.Length > 0) processList.TopItem = items[Math.Min(topIndex, items.Length - 1)];
        }
        finally
        {
            processList.EndUpdate();
        }

        if (lastProcessSample == DateTime.MinValue) return;
        double totalMemoryMB = processRows.Sum(r => r.MemoryMB);
        string shownText = filter.Length > 0 ? $"{shown.Length:N0} of {processRows.Count:N0}" : $"{processRows.Count:N0}";
        processesHeading.Subtitle =
            $"{shownText} processes using {totalMemoryMB / 1024:0.0} GB.  Updated {lastProcessSample:T}; refreshes every 5 seconds while this page is open.";
    }

    private static string FormatCpuTime(double seconds)
    {
        if (seconds <= 0) return "—";
        if (seconds < 60) return $"{seconds:0.0} s";
        return FormatDuration(TimeSpan.FromSeconds(seconds));
    }

    // ════════════════════════════════════════════════════════════════════
    // System
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildSystemPage()
    {
        TableLayoutPanel grid = NewPageGrid(2, SizeType.AutoSize, SizeType.Percent, SizeType.AutoSize);
        grid.ColumnStyles[0].Width = 56;
        grid.ColumnStyles[1].Width = 44;
        grid.RowStyles[1].Height = 100;

        AddSpanning(grid, new PageHeading("System", "Hardware and Windows details. This information stays on this PC."), 0, 2);

        var pcCard = new CardPanel("This PC") { Dock = DockStyle.Fill };
        var facts = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = BrandTheme.Card
        };
        facts.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        facts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddFact(facts, "Windows", monitor.OsVersion);
        AddFact(facts, "Processor", monitor.CpuName);
        AddFact(facts, "Logical processors", monitor.ProcessorCount.ToString(CultureInfo.CurrentCulture));
        AddFact(facts, "Memory", $"{monitor.TotalMemoryGB:0.0} GB");
        graphicsValue = AddFact(facts, "Graphics", "Loading…");
        AddFact(facts, "Architecture", RuntimeInformation.OSArchitecture.ToString());
        AddFact(facts, ".NET runtime", RuntimeInformation.FrameworkDescription);
        AddFact(facts, BrandTheme.ProductName, $"v{appVersion}");
        pcCard.Controls.Add(facts);
        grid.Controls.Add(pcCard, 0, 1);

        var drivesCard = new CardPanel("Drives") { Dock = DockStyle.Fill };
        drivesPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = BrandTheme.Card };
        drivesPanel.Controls.Add(BodyLabel("Loading drives…"));
        drivesCard.Controls.Add(drivesPanel);
        grid.Controls.Add(drivesCard, 1, 1);

        Button copy = MakeButton("Copy system details", null);
        copy.Click += async (_, _) => await CopyWithFeedbackAsync(copy, () => Task.Run(monitor.GetSystemInfo));
        AddSpanning(grid, ButtonRow(
            copy,
            MakeButton("System Information", (_, _) => Launch("msinfo32.exe")),
            MakeButton("Windows About", (_, _) => Launch("ms-settings:about"))), 2, 2);

        return grid;
    }

    private async void LoadSystemDetailsAsync()
    {
        if (systemDetailsLoaded) return;
        systemDetailsLoaded = true;
        try
        {
            (string gpu, List<(string Label, string Value, float Fraction)> drives) = await Task.Run(() =>
            {
                string gpuName = SystemPerformanceMonitor.GetGpuInfo();
                var list = new List<(string, string, float)>();
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!drive.IsReady || drive.TotalSize <= 0) continue;
                        double totalGB = drive.TotalSize / (1024.0 * 1024 * 1024);
                        double freeGB = drive.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                        string name = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : $"{drive.Name}  {drive.VolumeLabel}";
                        list.Add((name, $"{freeGB:N0} GB free of {totalGB:N0} GB", (float)((totalGB - freeGB) / totalGB)));
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Skipping drive {drive.Name}: {ex.Message}");
                    }
                }
                return (gpuName, list);
            });
            if (IsDisposed) return;

            graphicsValue.Text = gpu;
            drivesPanel.SuspendLayout();
            drivesPanel.Controls.Clear();
            // Dock.Top stacks the last control added at the top, so add in reverse.
            for (int i = drives.Count - 1; i >= 0; i--)
            {
                drivesPanel.Controls.Add(new UsageBar(drives[i].Label, drives[i].Value, drives[i].Fraction) { Margin = new Padding(0, 0, 0, 8) });
            }
            if (drives.Count == 0) drivesPanel.Controls.Add(BodyLabel("No drives are ready."));
            drivesPanel.ResumeLayout();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error loading system details: {ex.Message}");
            systemDetailsLoaded = false;
        }
    }

    private static Label AddFact(TableLayoutPanel table, string name, string value)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = name,
            AutoSize = true,
            ForeColor = BrandTheme.Muted,
            Margin = new Padding(0, 6, 24, 6)
        }, 0, row);
        var valueLabel = new Label
        {
            Text = value,
            AutoSize = true,
            ForeColor = BrandTheme.Text,
            Font = new Font(BrandTheme.FontFamily, 9.5f, FontStyle.Bold),
            Margin = new Padding(0, 6, 0, 6),
            MaximumSize = new Size(420, 0),
            UseMnemonic = false
        };
        table.Controls.Add(valueLabel, 1, row);
        return valueLabel;
    }

    // ════════════════════════════════════════════════════════════════════
    // Logs
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildLogsPage()
    {
        TableLayoutPanel grid = NewPageGrid(2, SizeType.AutoSize, SizeType.Absolute, SizeType.Percent);
        grid.RowStyles[1].Height = 178;
        grid.RowStyles[2].Height = 100;

        logsHeading = new PageHeading("Logs", $"Plain text logs saved on this PC in {config.LogDirectory}");
        AddSpanning(grid, logsHeading, 0, 2);

        var filesCard = new CardPanel("Log files") { Dock = DockStyle.Fill };
        var files = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, BackColor = BrandTheme.Card };
        files.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        files.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        activityLogDetail = AddLogRow(files, 0, config.ActivityLogFileName, config.GetActivityLogPath());
        summaryLogDetail = AddLogRow(files, 1, config.DailySummaryLogFileName, config.GetDailySummaryLogPath());
        FlowLayoutPanel logActions = ButtonRow(
            MakeButton("Open log folder", (_, _) => Launch(config.LogDirectory)),
            MakeButton("Refresh", (_, _) => LoadLogsAsync()));
        logActions.Margin = new Padding(0, 10, 0, 0);
        files.Controls.Add(logActions, 0, 2);
        files.SetColumnSpan(logActions, 3);
        filesCard.Controls.Add(files);
        AddSpanning(grid, filesCard, 1, 2);

        activityLogPreview = PreviewBox("Recent activity log entries");
        summaryLogPreview = PreviewBox("Recent daily summaries");
        var activityCard = new CardPanel("Recent activity") { Dock = DockStyle.Fill };
        activityCard.Controls.Add(activityLogPreview);
        var summaryCard = new CardPanel("Daily summaries") { Dock = DockStyle.Fill };
        summaryCard.Controls.Add(summaryLogPreview);
        grid.Controls.Add(activityCard, 0, 2);
        grid.Controls.Add(summaryCard, 1, 2);

        return grid;
    }

    private Label AddLogRow(TableLayoutPanel table, int row, string fileName, string path)
    {
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = fileName,
            AutoSize = true,
            Font = new Font(BrandTheme.FontFamily, 9.5f, FontStyle.Bold),
            ForeColor = BrandTheme.Text,
            Margin = new Padding(0, 8, 24, 8),
            UseMnemonic = false
        }, 0, row);
        var detail = new Label
        {
            Text = "Checking…",
            AutoSize = true,
            ForeColor = BrandTheme.Muted,
            Margin = new Padding(0, 8, 12, 8),
            UseMnemonic = false
        };
        table.Controls.Add(detail, 1, row);
        Button open = MakeButton("Open", (_, _) =>
        {
            if (File.Exists(path)) Launch(path);
            else MessageBox.Show(this, $"{fileName} has not been created yet. It is written after the first logging interval.",
                BrandTheme.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
        open.AccessibleName = $"Open {fileName}";
        table.Controls.Add(open, 2, row);
        return detail;
    }

    private async void LoadLogsAsync()
    {
        if (logsLoading) return;
        logsLoading = true;
        string activityPath = config.GetActivityLogPath();
        string summaryPath = config.GetDailySummaryLogPath();
        try
        {
            // Off the UI thread: a log in a cloud-synced folder can block while it downloads.
            (string ActivityDetail, string ActivityText, string SummaryDetail, string SummaryText) result = await Task.Run(() =>
            {
                (string ad, string at) = DescribeLog(activityPath);
                (string sd, string st) = DescribeLog(summaryPath);
                return (ad, at, sd, st);
            });
            if (IsDisposed) return;
            activityLogDetail.Text = result.ActivityDetail;
            activityLogPreview.Text = result.ActivityText;
            summaryLogDetail.Text = result.SummaryDetail;
            summaryLogPreview.Text = result.SummaryText;
            ScrollToEnd(activityLogPreview);
            ScrollToEnd(summaryLogPreview);
        }
        finally
        {
            logsLoading = false;
        }
    }

    private static (string Detail, string Preview) DescribeLog(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return ("Not created yet", "No entries yet.");
            string detail = $"{FormatSize(info.Length)}  ·  updated {FormatDuration(DateTime.Now - info.LastWriteTime)} ago";
            IReadOnlyList<string> lines = LogTail.ReadLastLines(path, LogPreviewLines);
            return (detail, lines.Count == 0 ? "The log is empty." : string.Join(Environment.NewLine, lines));
        }
        catch (Exception ex)
        {
            return ("Could not read", $"Could not read the log: {ex.Message}");
        }
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / (1024.0 * 1024):0.#} MB"
    };

    private static TextBox PreviewBox(string accessibleName) => new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        WordWrap = false,
        ScrollBars = ScrollBars.Both,
        BorderStyle = BorderStyle.None,
        BackColor = BrandTheme.Card,
        ForeColor = BrandTheme.Text,
        Font = new Font(BrandTheme.MonoFontFamily, 9f),
        AccessibleName = accessibleName,
        Text = "Loading…"
    };

    private static void ScrollToEnd(TextBox box)
    {
        // Put the caret at the start of the last line, so the view scrolls down
        // without scrolling right.
        int lastLine = box.Text.LastIndexOf('\n');
        box.SelectionStart = lastLine < 0 ? 0 : lastLine + 1;
        box.SelectionLength = 0;
        box.ScrollToCaret();
    }

    // ════════════════════════════════════════════════════════════════════
    // Settings
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildSettingsPage()
    {
        TableLayoutPanel grid = NewPageGrid(2, SizeType.AutoSize, SizeType.Absolute, SizeType.Absolute, SizeType.Percent);
        grid.RowStyles[1].Height = 236;
        grid.RowStyles[2].Height = 160;
        grid.RowStyles[3].Height = 100;

        AddSpanning(grid, new PageHeading("Settings", "Changes are saved right away and match the tray menu."), 0, 2);

        // Startup and tracking
        var trackingCard = new CardPanel("Startup and tracking") { Dock = DockStyle.Fill };
        var tracking = VerticalFlow();
        startWithWindowsCheck = new CheckBox { Text = "Start KeyPressCounter when I sign in to Windows", AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        startWithWindowsCheck.CheckedChanged += (_, _) =>
        {
            if (syncingSettings) return;
            config.StartWithWindows = startWithWindowsCheck.Checked;
            config.ApplyStartupSetting();
            SaveSettings();
        };
        detectIdleCheck = new CheckBox { Text = "Pause counting while I'm away", AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
        detectIdleCheck.CheckedChanged += (_, _) =>
        {
            idleThresholdInput.Enabled = detectIdleCheck.Checked;
            if (syncingSettings) return;
            config.DetectIdlePeriods = detectIdleCheck.Checked;
            SaveSettings();
        };
        idleThresholdInput = new NumericUpDown
        {
            Minimum = 30,
            Maximum = 3600,
            Increment = 30,
            Width = 80,
            Margin = new Padding(0, 0, 8, 0),
            AccessibleName = "Idle threshold in seconds"
        };
        idleThresholdInput.ValueChanged += (_, _) =>
        {
            if (syncingSettings) return;
            config.IdleThresholdSeconds = (int)idleThresholdInput.Value;
            SaveSettings();
        };
        var thresholdRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(22, 0, 0, 12), BackColor = BrandTheme.Card };
        thresholdRow.Controls.Add(new Label { Text = "after", AutoSize = true, Margin = new Padding(0, 4, 8, 0), ForeColor = BrandTheme.Text });
        thresholdRow.Controls.Add(idleThresholdInput);
        thresholdRow.Controls.Add(new Label { Text = "seconds without input", AutoSize = true, Margin = new Padding(0, 4, 0, 0), ForeColor = BrandTheme.Text });
        settingsStatus = new Label { AutoSize = true, ForeColor = BrandTheme.Good, Margin = new Padding(0, 6, 0, 0), Text = " " };
        tracking.Controls.Add(startWithWindowsCheck);
        tracking.Controls.Add(detectIdleCheck);
        tracking.Controls.Add(thresholdRow);
        tracking.Controls.Add(NoteLabel("While paused, keystrokes and clicks are not counted and activity is not logged."));
        tracking.Controls.Add(settingsStatus);
        trackingCard.Controls.Add(tracking);
        grid.Controls.Add(trackingCard, 0, 1);

        // Logging
        var loggingCard = new CardPanel("Logging") { Dock = DockStyle.Fill };
        var logging = VerticalFlow();
        logging.Controls.Add(new Label { Text = "Log folder", AutoSize = true, ForeColor = BrandTheme.Muted, Margin = new Padding(0, 0, 0, 2) });
        logging.Controls.Add(new TextBox
        {
            Text = config.LogDirectory,
            ReadOnly = true,
            Width = 380,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = BrandTheme.Canvas,
            Margin = new Padding(0, 0, 0, 10),
            AccessibleName = "Log folder"
        });
        logging.Controls.Add(new Label
        {
            Text = $"Activity is written every {config.LogIntervalSeconds} seconds.",
            AutoSize = true,
            ForeColor = BrandTheme.Text,
            Margin = new Padding(0, 0, 0, 6)
        });
        logging.Controls.Add(NoteLabel("To change the log folder or interval, edit the settings file, then restart KeyPressCounter."));
        logging.Controls.Add(ButtonRow(
            MakeButton("Open log folder", (_, _) => Launch(config.LogDirectory)),
            MakeButton("Open settings file", (_, _) => Launch("notepad.exe", $"\"{AppConfig.ConfigFilePath}\""))));
        loggingCard.Controls.Add(logging);
        grid.Controls.Add(loggingCard, 1, 1);

        // Counters
        var countersCard = new CardPanel("Counters") { Dock = DockStyle.Fill };
        var counters = VerticalFlow();
        counters.Controls.Add(NoteLabel("Counters reset on their own at midnight, after the daily summary is written. You can also reset them now."));
        Button reset = MakeButton("Reset counters…", (_, _) => ConfirmAndResetCounters(), primary: true);
        reset.Margin = new Padding(0, 10, 0, 0);
        counters.Controls.Add(reset);
        countersCard.Controls.Add(counters);
        grid.Controls.Add(countersCard, 0, 2);

        return grid;
    }

    private void SyncSettingsControls()
    {
        syncingSettings = true;
        try
        {
            startWithWindowsCheck.Checked = config.StartWithWindows;
            detectIdleCheck.Checked = config.DetectIdlePeriods;
            idleThresholdInput.Value = Math.Clamp(config.IdleThresholdSeconds, (int)idleThresholdInput.Minimum, (int)idleThresholdInput.Maximum);
            idleThresholdInput.Enabled = config.DetectIdlePeriods;
            settingsStatus.Text = " ";
        }
        finally
        {
            syncingSettings = false;
        }
    }

    private void SaveSettings()
    {
        bool saved = config.Save();
        settingsStatus.ForeColor = saved ? BrandTheme.Good : BrandTheme.Spark;
        settingsStatus.Text = saved ? $"Saved at {DateTime.Now:T}" : "Could not save settings. Check that the settings folder is writable.";
    }

    // ════════════════════════════════════════════════════════════════════
    // About
    // ════════════════════════════════════════════════════════════════════

    private TableLayoutPanel BuildAboutPage()
    {
        TableLayoutPanel grid = NewPageGrid(2, SizeType.Absolute, SizeType.Absolute, SizeType.Percent);
        grid.RowStyles[0].Height = 180;
        grid.RowStyles[1].Height = 190;
        grid.RowStyles[2].Height = 100;

        // Hero
        var hero = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 24) };
        var heroLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BrandTheme.Card };
        heroLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124));
        heroLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heroLayout.Controls.Add(new SparkMarkView { Size = new Size(100, 100), Anchor = AnchorStyles.Left, Margin = new Padding(0) }, 0, 0);
        var heroText = VerticalFlow();
        heroText.Anchor = AnchorStyles.Left;
        heroText.Dock = DockStyle.None;
        heroText.AutoSize = true;
        heroText.Controls.Add(new Label
        {
            Text = BrandTheme.ProductName,
            AutoSize = true,
            Font = new Font(BrandTheme.FontFamily, 22f, FontStyle.Bold),
            ForeColor = BrandTheme.Text,
            Margin = new Padding(0)
        });
        heroText.Controls.Add(new Label
        {
            Text = $"A {BrandTheme.BrandName} project by {BrandTheme.CompanyName}",
            AutoSize = true,
            Font = new Font(BrandTheme.FontFamily, 10.5f, FontStyle.Bold),
            ForeColor = BrandTheme.Spark,
            Margin = new Padding(2, 2, 0, 6)
        });
        heroText.Controls.Add(new Label
        {
            Text = $"{BrandTheme.Tagline}   ·   Version {appVersion}",
            AutoSize = true,
            ForeColor = BrandTheme.Muted,
            Margin = new Padding(2, 0, 0, 0)
        });
        heroLayout.Controls.Add(heroText, 1, 0);
        hero.Controls.Add(heroLayout);
        AddSpanning(grid, hero, 0, 2);

        // Privacy
        var privacy = new CardPanel("Privacy") { Dock = DockStyle.Fill };
        privacy.Controls.Add(BodyLabel(
            "KeyPressCounter counts keystrokes and clicks. It never records which keys you press, what you type, " +
            "or where you click. Counts, settings and logs stay on this PC, and nothing is sent over the network."));
        grid.Controls.Add(privacy, 0, 1);

        // Links
        var linksCard = new CardPanel("Links") { Dock = DockStyle.Fill };
        var links = VerticalFlow();
        links.Controls.Add(MakeLink("KeyPressCounter website", BrandTheme.ProjectSiteUrl));
        links.Controls.Add(MakeLink($"{BrandTheme.BrandName}", BrandTheme.BrandSiteUrl));
        links.Controls.Add(MakeLink("Source code on GitHub", BrandTheme.RepositoryUrl));
        links.Controls.Add(MakeLink("Mark Hazleton", BrandTheme.AuthorSiteUrl));
        linksCard.Controls.Add(links);
        grid.Controls.Add(linksCard, 1, 1);

        // Built with
        var tech = new CardPanel("Built with") { Dock = DockStyle.Fill };
        tech.Controls.Add(BodyLabel(
            "• .NET 10 and Windows Forms\n" +
            "• SharpHook for counting keyboard and mouse events\n" +
            "• Windows performance counters and WMI for system details\n\n" +
            "Keyboard shortcuts: Ctrl+1 to Ctrl+7 switch pages. Esc closes this window; counting continues in the tray."));
        grid.Controls.Add(tech, 0, 2);

        var license = new CardPanel("License") { Dock = DockStyle.Fill };
        license.Controls.Add(BodyLabel($"Released under the MIT License.\nCopyright © 2024 Mark Hazleton.\n\n{BrandTheme.BrandName} · {BrandTheme.CompanyName}"));
        grid.Controls.Add(license, 1, 2);

        return grid;
    }

    // ════════════════════════════════════════════════════════════════════
    // Layout helpers
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Creates a page grid with equal-width columns and one row per size type.
    /// Absolute and percent row heights are set by the caller.
    /// </summary>
    private static TableLayoutPanel NewPageGrid(int columns, params SizeType[] rows)
    {
        var grid = new TableLayoutPanel
        {
            ColumnCount = columns,
            RowCount = rows.Length,
            BackColor = BrandTheme.Canvas,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        for (int c = 0; c < columns; c++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        }
        foreach (SizeType row in rows)
        {
            grid.RowStyles.Add(new RowStyle(row));
        }
        return grid;
    }

    private static void AddSpanning(TableLayoutPanel grid, Control control, int row, int span)
    {
        grid.Controls.Add(control, 0, row);
        grid.SetColumnSpan(control, span);
    }

    private static FlowLayoutPanel ButtonRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(8, 8, 8, 4),
            Padding = Padding.Empty
        };
        row.Controls.AddRange(controls);
        return row;
    }

    private static FlowLayoutPanel VerticalFlow() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        BackColor = BrandTheme.Card,
        Margin = Padding.Empty,
        Padding = Padding.Empty
    };

    private static Button MakeButton(string text, EventHandler? onClick, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 8, 0),
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        if (BrandTheme.HighContrast)
        {
            button.FlatStyle = FlatStyle.System;
        }
        else
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = primary ? BrandTheme.Spark : BrandTheme.Card;
            button.ForeColor = primary ? Color.White : BrandTheme.Text;
            button.FlatAppearance.BorderColor = primary ? BrandTheme.Spark : BrandTheme.Border;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0x7A, 0x1D, 0x06) : Color.FromArgb(0xF8, 0xE7, 0xE0);
            button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(0x63, 0x17, 0x05) : Color.FromArgb(0xF1, 0xD4, 0xC8);
        }
        if (onClick is not null) button.Click += onClick;
        return button;
    }

    private LinkLabel MakeLink(string text, string url)
    {
        var link = new LinkLabel
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = BrandTheme.Card,
            UseMnemonic = false,
            AccessibleDescription = url
        };
        if (!BrandTheme.HighContrast)
        {
            link.LinkColor = BrandTheme.Spark;
            link.VisitedLinkColor = BrandTheme.Spark;
            link.ActiveLinkColor = Color.FromArgb(0x63, 0x17, 0x05);
        }
        link.LinkClicked += (_, _) => Launch(url);
        toolTip.SetToolTip(link, url);
        return link;
    }

    private static Label BodyLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        AutoSize = false,
        ForeColor = BrandTheme.Text,
        BackColor = BrandTheme.Card,
        UseMnemonic = false
    };

    private static Label NoteLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(400, 0),
        ForeColor = BrandTheme.Muted,
        Margin = new Padding(0, 0, 0, 4),
        UseMnemonic = false
    };

    private async Task CopyWithFeedbackAsync(Button button, Func<string> getText) =>
        await CopyWithFeedbackAsync(button, () => Task.FromResult(getText()));

    private async Task CopyWithFeedbackAsync(Button button, Func<Task<string>> getText)
    {
        string original = button.Text;
        try
        {
            button.Enabled = false;
            string text = await getText();
            if (IsDisposed) return;
            Clipboard.SetText(text);
            button.Text = "Copied";
            await Task.Delay(1500);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Copy failed: {ex.Message}");
            if (!IsDisposed) button.Text = "Copy failed";
            await Task.Delay(1500);
        }
        finally
        {
            if (!button.IsDisposed)
            {
                button.Text = original;
                button.Enabled = true;
            }
        }
    }
}
