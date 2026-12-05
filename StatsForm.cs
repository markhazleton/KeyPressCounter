using System.Diagnostics;
using MWH.KeyPressCounter.Ui;

namespace MWH.KeyPressCounter;

/// <summary>
/// Pages of the KeyPressCounter dashboard window.
/// </summary>
internal enum DashboardPage
{
    Overview,
    Performance,
    Processes,
    System,
    Logs,
    Settings,
    About
}

/// <summary>
/// The KeyPressCounter dashboard: a branded window with live activity, performance,
/// processes, system details, logs, settings and product information.
/// </summary>
/// <remarks>
/// Live values refresh once a second. Work that is slow (process sampling, WMI
/// queries, log reads) runs off the UI thread, and only for the page that is open.
/// </remarks>
internal sealed partial class StatsForm : Form
{
    private const int HistorySeconds = 120;

    private readonly ActivityStatistics activity;
    private readonly SystemPerformanceMonitor monitor;
    private readonly AppConfig config;
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 1000 };
    private readonly ToolTip toolTip = new();
    private readonly DateTime appStarted = GetProcessStartTime();
    private readonly string appVersion = Application.ProductVersion.Split('+', 2)[0];

    private readonly BrandHeader header = new();
    private readonly Panel contentHost = new();
    private readonly Dictionary<DashboardPage, Control> pages = [];
    private readonly Dictionary<DashboardPage, NavButton> navButtons = [];
    private DashboardPage? currentPage;

    internal StatsForm(ActivityStatistics activity, SystemPerformanceMonitor monitor, AppConfig config)
    {
        this.activity = activity;
        this.monitor = monitor;
        this.config = config;

        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font(BrandTheme.FontFamily, 9.5f);
        Text = $"{BrandTheme.ProductName} · {BrandTheme.BrandName}";
        BackColor = BrandTheme.Canvas;
        ForeColor = BrandTheme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1120, 780);
        MinimumSize = new Size(980, 720);
        KeyPreview = true;
        LoadIcon();

        contentHost.Dock = DockStyle.Fill;
        contentHost.BackColor = BrandTheme.Canvas;
        contentHost.Padding = new Padding(12, 8, 12, 12);
        AddPage(DashboardPage.Overview, BuildOverviewPage());
        AddPage(DashboardPage.Performance, BuildPerformancePage());
        AddPage(DashboardPage.Processes, BuildProcessesPage());
        AddPage(DashboardPage.System, BuildSystemPage());
        AddPage(DashboardPage.Logs, BuildLogsPage());
        AddPage(DashboardPage.Settings, BuildSettingsPage());
        AddPage(DashboardPage.About, BuildAboutPage());

        // Docking runs from the last control added to the first: header, then sidebar, then content.
        Controls.Add(contentHost);
        Controls.Add(BuildSidebar());
        Controls.Add(header);
        ResumeLayout(false);

        refreshTimer.Tick += (_, _) => RefreshLiveValues();
        ShowPage(DashboardPage.Overview);
        RefreshLiveValues();
        refreshTimer.Start();
    }

    /// <summary>
    /// Switches to a page and loads anything that page needs.
    /// </summary>
    internal void ShowPage(DashboardPage page)
    {
        if (currentPage == page) return;
        currentPage = page;

        pages[page].Visible = true;
        pages[page].BringToFront();
        foreach ((DashboardPage other, Control control) in pages)
        {
            if (other != page) control.Visible = false;
        }
        foreach ((DashboardPage other, NavButton button) in navButtons)
        {
            button.Selected = other == page;
        }

        switch (page)
        {
            case DashboardPage.Processes: RefreshProcessesAsync(); break;
            case DashboardPage.System: LoadSystemDetailsAsync(); break;
            case DashboardPage.Logs: LoadLogsAsync(); break;
            case DashboardPage.Settings: SyncSettingsControls(); break;
        }
    }

    private void AddPage(DashboardPage page, Control control)
    {
        control.Dock = DockStyle.Fill;
        control.Visible = false;
        control.AccessibleName = page.ToString();
        pages[page] = control;
        contentHost.Controls.Add(control);
    }

    private Panel BuildSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 220,
            BackColor = BrandTheme.Chrome,
            Padding = new Padding(0, 14, 0, 0)
        };

        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = BrandTheme.Chrome,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AccessibleRole = AccessibleRole.PageTabList,
            AccessibleName = "Dashboard pages"
        };

        (DashboardPage Page, string Text, string Glyph)[] items =
        [
            (DashboardPage.Overview, "Overview", ""),
            (DashboardPage.Performance, "Performance", ""),
            (DashboardPage.Processes, "Processes", ""),
            (DashboardPage.System, "System", ""),
            (DashboardPage.Logs, "Logs", ""),
            (DashboardPage.Settings, "Settings", ""),
            (DashboardPage.About, "About", "")
        ];

        for (int i = 0; i < items.Length; i++)
        {
            (DashboardPage page, string text, string glyph) = items[i];
            var button = new NavButton(text, glyph)
            {
                Dock = DockStyle.None,
                Width = sidebar.Width,
                Margin = Padding.Empty,
                Font = Font,
                ForeColor = BrandTheme.ChromeText,
                BackColor = BrandTheme.Chrome,
                TabIndex = i
            };
            button.Click += (_, _) => ShowPage(page);
            toolTip.SetToolTip(button, $"{text} (Ctrl+{i + 1})");
            navButtons[page] = button;
            nav.Controls.Add(button);
        }

        var footer = new Label
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = 76,
            Padding = new Padding(20, 0, 12, 12),
            TextAlign = ContentAlignment.BottomLeft,
            BackColor = BrandTheme.Chrome,
            ForeColor = BrandTheme.ChromeMuted,
            Font = new Font(BrandTheme.FontFamily, 8.5f),
            Text = $"{BrandTheme.BrandName}\nby {BrandTheme.CompanyName}\nv{appVersion}",
            AccessibleName = $"{BrandTheme.BrandName} by {BrandTheme.CompanyName}, version {appVersion}"
        };

        sidebar.Controls.Add(nav);
        sidebar.Controls.Add(footer);
        return sidebar;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (BrandTheme.HighContrast) return;

        // Windows 11: match the title bar to the brand header. Older Windows ignores these.
        int dark = 1;
        _ = DwmSetWindowAttribute(Handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
        int caption = ColorTranslator.ToWin32(BrandTheme.Ink);
        _ = DwmSetWindowAttribute(Handle, DwmCaptionColor, ref caption, sizeof(int));
        int text = ColorTranslator.ToWin32(BrandTheme.ChromeText);
        _ = DwmSetWindowAttribute(Handle, DwmTextColor, ref text, sizeof(int));
    }

    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmCaptionColor = 35;
    private const int DwmTextColor = 36;

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData & Keys.Modifiers) == Keys.Control)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key is >= Keys.D1 and <= Keys.D7)
            {
                ShowPage((DashboardPage)(key - Keys.D1));
                return true;
            }
        }
        if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void RefreshLiveValues()
    {
        try
        {
            ActivitySnapshot snapshot = activity.GetSnapshot();
            PerformanceSample performance = PerformanceSample.Read(monitor);
            int idleSeconds = UserIdleDetector.GetIdleTimeSeconds();

            UpdateHeader(snapshot, idleSeconds);
            UpdateOverview(snapshot, idleSeconds);
            UpdatePerformance(performance);

            if (currentPage == DashboardPage.Processes && DateTime.Now - lastProcessSample >= ProcessRefreshInterval)
            {
                RefreshProcessesAsync();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error refreshing dashboard: {ex.Message}");
        }
    }

    private void UpdateHeader(ActivitySnapshot snapshot, int idleSeconds)
    {
        bool paused = config.DetectIdlePeriods && idleSeconds >= config.IdleThresholdSeconds;
        string status = paused ? "Paused while idle" : "Counting";
        string detail = $"{snapshot.Keystrokes.TotalCount:N0} keys  ·  {snapshot.Clicks.TotalCount:N0} clicks";
        header.SetStatus(status, !paused, detail);
    }

    private void LoadIcon()
    {
        try
        {
            string iconPath = Path.Combine(AppContext.BaseDirectory, "favicon.ico");
            if (File.Exists(iconPath)) Icon = new Icon(iconPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not load form icon: {ex.Message}");
        }
    }

    /// <summary>
    /// Opens a URL, document or Windows tool, and reports a failure to the user.
    /// </summary>
    private void Launch(string fileName, string? arguments = null)
    {
        try
        {
            var startInfo = new ProcessStartInfo { FileName = fileName, UseShellExecute = true };
            if (arguments is not null) startInfo.Arguments = arguments;
            Process.Start(startInfo)?.Dispose();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not open {fileName}: {ex.Message}");
            MessageBox.Show(this, $"Could not open {fileName}.\n\n{ex.Message}", BrandTheme.ProductName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ConfirmAndResetCounters()
    {
        if (MessageBox.Show(this, "Reset all keystroke and click counters to zero?\n\nThe daily summary for today will start over.",
                "Reset counters", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        {
            activity.SnapshotAndReset();
            RefreshLiveValues();
        }
    }

    private static DateTime GetProcessStartTime()
    {
        try
        {
            using Process current = Process.GetCurrentProcess();
            return current.StartTime;
        }
        catch (Exception)
        {
            return DateTime.Now;
        }
    }

    internal static string FormatDuration(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        if (span.TotalMinutes < 1) return $"{span.Seconds}s";
        if (span.TotalHours < 1) return $"{span.Minutes}m {span.Seconds:00}s";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h {span.Minutes:00}m";
        return $"{(int)span.TotalDays}d {span.Hours}h";
    }

    internal static string FormatRate(float kilobytesPerSecond)
    {
        if (kilobytesPerSecond >= 1024 * 1024) return $"{kilobytesPerSecond / (1024 * 1024):0.0} GB/s";
        if (kilobytesPerSecond >= 1024) return $"{kilobytesPerSecond / 1024:0.0} MB/s";
        return $"{kilobytesPerSecond:0} KB/s";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            refreshTimer.Stop();
            refreshTimer.Dispose();
            toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>
    /// One reading of the performance counters, so each counter is read once per refresh.
    /// </summary>
    private readonly record struct PerformanceSample(
        float Cpu, float MemoryPercent, double MemoryUsedGB, double MemoryTotalGB,
        float DiskRead, float DiskWrite, float NetDown, float NetUp)
    {
        internal static PerformanceSample Read(SystemPerformanceMonitor monitor)
        {
            float availableMB = monitor.AvailableMemoryMB;
            double totalGB = monitor.TotalMemoryGB;
            double usedGB = Math.Max(0, totalGB - availableMB / 1024.0);
            float memoryPercent = totalGB > 0 ? (float)(usedGB / totalGB * 100) : 0;
            return new PerformanceSample(monitor.CpuUsagePercent, memoryPercent, usedGB, totalGB,
                monitor.DiskReadKBPerSec, monitor.DiskWriteKBPerSec,
                monitor.NetworkDownloadKBPerSec, monitor.NetworkUploadKBPerSec);
        }
    }
}
