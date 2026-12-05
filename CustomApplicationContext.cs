using SharpHook;
using System.Timers;
using System.Diagnostics;
using MWH.KeyPressCounter.Ui;

namespace MWH.KeyPressCounter;

/// <summary>
/// Manages the application context for the system tray application.
/// </summary>
public class CustomApplicationContext : ApplicationContext, IDisposable
{
    // Constants for the application
    private const int SHORT_NOTIFICATION_DURATION = 3000;
    private const int LONG_NOTIFICATION_DURATION = 5000;
    
    // Fields initialized in constructor
    private readonly AppConfig config = null!;
    private readonly string dailyLogFilePath = null!;
    private System.Timers.Timer dailyLogTimer = null!;
    private TaskPoolGlobalHook? globalHook;
    private readonly ActivityStatistics activity = new();
    private readonly DailySummaryLog dailySummaryLog = null!;
    private readonly string logFilePath = null!;
    private System.Timers.Timer logTimer = null!;
    private NotifyIcon trayIcon = null!;
    private Bitmap? menuMark;
    
    // System performance monitoring
    private readonly SystemPerformanceMonitor performanceMonitor = null!;
    
    // Statistics form
    private StatsForm? statsForm;
    
    // Track if Dispose has been called
    private bool disposed;
    private readonly object dailyTimerGate = new();

    /// <summary>
    /// Initializes a new instance of the CustomApplicationContext class.
    /// </summary>
    public CustomApplicationContext()
    {
        try
        {
            // Initialize system performance monitor
            performanceMonitor = new SystemPerformanceMonitor();
            
            // Load application configuration
            config = AppConfig.Load();
            dailySummaryLog = new DailySummaryLog(activity, config.LogIntervalSeconds);
            dailyLogFilePath = config.GetDailySummaryLogPath();
            logFilePath = config.GetActivityLogPath();
            try
            {
                config.EnsureLogDirectoryExists();
            }
            catch (Exception ex)
            {
                // Logging reports its own errors later; the tray app can still run.
                Debug.WriteLine($"Failed to create log directory: {ex}");
            }

            // Apply startup settings to match configuration
            config.ApplyStartupSetting();

            InitializeContext();
            StartGlobalHooks();
            SetupLogTimer();
            SetupDailyLogTimer();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error initializing application: {ex}");
            MessageBox.Show($"Error initializing application: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Application.Exit();
        }
    }

    /// <summary>
    /// Creates the context menu for the system tray icon.
    /// </summary>
    private ContextMenuStrip CreateContextMenu()
    {
        ContextMenuStrip menu = new()
        {
            Font = new Font(BrandTheme.FontFamily, 9.5f)
        };
        if (!BrandTheme.HighContrast)
        {
            menu.Renderer = new ToolStripProfessionalRenderer(new BrandMenuColors()) { RoundedEdges = false };
        }

        // Brand header
        menuMark = SparkMark.CreateBitmap(menu.LogicalToDeviceUnits(16));
        menu.Items.Add(new ToolStripLabel($"{BrandTheme.ProductName}  ·  {BrandTheme.BrandName}", menuMark)
        {
            Font = new Font(BrandTheme.FontFamily, 9.5f, FontStyle.Bold),
            ForeColor = BrandTheme.HighContrast ? SystemColors.MenuText : BrandTheme.Spark,
            Padding = new Padding(0, 4, 0, 4)
        });
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem openItem = new("Open dashboard", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Overview))
        {
            Font = new Font(BrandTheme.FontFamily, 9.5f, FontStyle.Bold),
            ShortcutKeyDisplayString = "Double-click"
        };
        menu.Items.Add(openItem);

        // Each statistics view opens the matching dashboard page.
        ToolStripMenuItem statsMenu = new("Statistics");
        statsMenu.DropDownItems.Add(new ToolStripMenuItem("Activity overview", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Overview)));
        statsMenu.DropDownItems.Add(new ToolStripMenuItem("System performance", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Performance)));
        statsMenu.DropDownItems.Add(new ToolStripMenuItem("Running processes", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Processes)));
        statsMenu.DropDownItems.Add(new ToolStripMenuItem("System information", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.System)));
        menu.Items.Add(statsMenu);

        // Open logs submenu
        ToolStripMenuItem logsMenu = new("Logs");
        logsMenu.DropDownItems.Add(new ToolStripMenuItem("View logs in dashboard", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Logs)));
        logsMenu.DropDownItems.Add(new ToolStripSeparator());

        // Activity log item
        ToolStripMenuItem activityLogItem = new("Open Activity Log", null, (s, e) => OpenFile(logFilePath, "Activity log file has not been created yet."));
        logsMenu.DropDownItems.Add(activityLogItem);

        // Summary log item
        ToolStripMenuItem summaryLogItem = new("Open Daily Summary Log", null, (s, e) => OpenFile(dailyLogFilePath, "Daily summary log file has not been created yet."));
        logsMenu.DropDownItems.Add(summaryLogItem);

        // Open log folder item
        ToolStripMenuItem openLogFolderItem = new("Open Log Folder", null, (s, e) => OpenLogFolder());
        logsMenu.DropDownItems.Add(openLogFolderItem);

        menu.Items.Add(logsMenu);

        // Settings submenu
        ToolStripMenuItem settingsMenu = new("Settings");
        
        // Start with Windows option
        ToolStripMenuItem startupItem = new("Start with Windows")
        {
            CheckOnClick = true,
            Checked = config.StartWithWindows
        };
        startupItem.Click += (s, e) => 
        {
            config.StartWithWindows = startupItem.Checked;
            config.ApplyStartupSetting();
            config.Save();
        };
        settingsMenu.DropDownItems.Add(startupItem);
        
        // Detect idle periods option
        ToolStripMenuItem idleDetectionItem = new("Detect Idle Periods")
        {
            CheckOnClick = true,
            Checked = config.DetectIdlePeriods
        };
        idleDetectionItem.Click += (s, e) => 
        {
            config.DetectIdlePeriods = idleDetectionItem.Checked;
            config.Save();
        };
        settingsMenu.DropDownItems.Add(idleDetectionItem);
        settingsMenu.DropDownItems.Add(new ToolStripSeparator());
        settingsMenu.DropDownItems.Add(new ToolStripMenuItem("All settings…", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.Settings)));

        // The dashboard can change these settings too, so refresh the checks each time.
        menu.Opening += (s, e) =>
        {
            startupItem.Checked = config.StartWithWindows;
            idleDetectionItem.Checked = config.DetectIdlePeriods;
        };

        menu.Items.Add(settingsMenu);

        // System tools submenu - new!
        ToolStripMenuItem toolsMenu = new("System Tools");
        
        // Open Task Manager
        ToolStripMenuItem taskManagerItem = new("Task Manager", null, (s, e) => LaunchSystemTool("taskmgr.exe"));
        toolsMenu.DropDownItems.Add(taskManagerItem);
        
        // Open Resource Monitor
        ToolStripMenuItem resMonItem = new("Resource Monitor", null, (s, e) => LaunchSystemTool("resmon.exe"));
        toolsMenu.DropDownItems.Add(resMonItem);
        
        // Open Performance Monitor
        ToolStripMenuItem perfMonItem = new("Performance Monitor", null, (s, e) => LaunchSystemTool("perfmon.exe"));
        toolsMenu.DropDownItems.Add(perfMonItem);
        
        // Open System Information
        ToolStripMenuItem msInfoItem = new("System Information", null, (s, e) => LaunchSystemTool("msinfo32.exe"));
        toolsMenu.DropDownItems.Add(msInfoItem);
        
        menu.Items.Add(toolsMenu);

        // Reset counters option
        ToolStripMenuItem resetCountersItem = new("Reset Counters", null, (s, e) =>
        {
            if (MessageBox.Show("Are you sure you want to reset all counters?", "Confirm Reset",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                activity.SnapshotAndReset();
                trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Reset Complete", "All counters have been reset.", ToolTipIcon.Info);
            }
        });
        menu.Items.Add(resetCountersItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem($"About {BrandTheme.ProductName}", null, (s, e) => ShowOrActivateStatsForm(DashboardPage.About)));

        // Exit menu item
        ToolStripMenuItem exitItem = new("Exit", null, Exit_Click);
        menu.Items.Add(exitItem);

        return menu;
    }

    /// <summary>
    /// Launches a system tool with the specified executable name.
    /// </summary>
    private void LaunchSystemTool(string exeName)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exeName,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error launching system tool {exeName}: {ex.Message}");
            trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Error", $"Could not launch {exeName}: {ex.Message}", ToolTipIcon.Error);
        }
    }

    /// <summary>
    /// Shows the dashboard on the given page, creating it or bringing it to the front.
    /// </summary>
    private void ShowOrActivateStatsForm(DashboardPage page = DashboardPage.Overview)
    {
        if (statsForm == null || statsForm.IsDisposed)
        {
            statsForm = new StatsForm(activity, performanceMonitor, config);
            statsForm.FormClosed += (s, e) => statsForm = null;
            statsForm.ShowPage(page);
            statsForm.Show();
        }
        else
        {
            statsForm.ShowPage(page);
            if (statsForm.WindowState == FormWindowState.Minimized)
            {
                statsForm.WindowState = FormWindowState.Normal;
            }
            statsForm.Activate();
        }
    }

    /// <summary>
    /// Opens a file in the default associated application.
    /// </summary>
    private void OpenFile(string filePath, string notFoundMessage)
    {
        try
        {
            if (File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = filePath,
                    UseShellExecute = true
                });
            }
            else
            {
                trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "File Not Found", notFoundMessage, ToolTipIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error opening file: {ex}");
            trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Error", $"Could not open file: {ex.Message}", ToolTipIcon.Error);
        }
    }

    /// <summary>
    /// Opens the log folder in File Explorer.
    /// </summary>
    private void OpenLogFolder()
    {
        try
        {
            string? directoryPath = Path.GetDirectoryName(logFilePath);
            if (!string.IsNullOrEmpty(directoryPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = directoryPath,
                    UseShellExecute = true
                });
            }
            else
            {
                trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Error", "Could not determine log folder path.", ToolTipIcon.Error);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error opening log folder: {ex}");
            trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Error", $"Could not open log folder: {ex.Message}", ToolTipIcon.Error);
        }
    }

    /// <summary>
    /// Handles the Exit menu item click.
    /// </summary>
    private void Exit_Click(object? sender, EventArgs e)
    {
        Application.Exit();
    }

    /// <summary>
    /// Calculates the time remaining until the end of the current day.
    /// </summary>
    private static TimeSpan GetRemainingTimeUntilEndOfDay()
    {
        DateTimeOffset now = DateTimeOffset.Now;
        return new DateTimeOffset(now.Date.AddDays(1)) - now;
    }

    /// <summary>
    /// Initializes the application context, including the system tray icon.
    /// </summary>
    private void InitializeContext()
    {
        try
        {
            trayIcon = new NotifyIcon()
            {
                Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "favicon.ico")),
                ContextMenuStrip = CreateContextMenu(),
                Visible = true,
                Text = $"{BrandTheme.ProductName} · {BrandTheme.BrandName}\nDouble-click to open the dashboard"
            };
            
            trayIcon.DoubleClick += TrayIcon_DoubleClick;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to initialize application context: {ex}");
            throw new InvalidOperationException($"Failed to initialize application context: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Logs current activity statistics to the log file.
    /// </summary>
    private async void LogActivity(object? sender, ElapsedEventArgs e)
    {
        try
        {
            bool skipLog = config.DetectIdlePeriods && UserIdleDetector.IsUserIdle(config.IdleThresholdSeconds);
            ActivitySnapshot snapshot = activity.CompleteInterval(includeEmptyInterval: !skipLog);
            if (skipLog)
            {
                Debug.WriteLine("Skipping logging due to user idle state");
                return;
            }

            string log = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}: " +
                         $"Keystrokes: {snapshot.Keystrokes.TotalCount}, " +
                         $"Mouse Clicks: {snapshot.Clicks.TotalCount}, " +
                         $"Max Keystrokes/Min: {snapshot.Keystrokes.PeakPerMinute(config.LogIntervalSeconds):0.##}, " +
                         $"Max Clicks/Min: {snapshot.Clicks.PeakPerMinute(config.LogIntervalSeconds):0.##}";
            
            await File.AppendAllTextAsync(logFilePath, $"{log}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to log activity: {ex}");
            trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Logging Error", $"Failed to log activity: {ex.Message}", ToolTipIcon.Error);
        }
    }

    /// <summary>
    /// Logs daily summary statistics and resets counters for the new day.
    /// </summary>
    private async void LogDailySummary(object? sender, ElapsedEventArgs e)
    {
        try
        {
            Task writeTask;
            lock (dailyTimerGate)
            {
                if (disposed) return;

                writeTask = dailySummaryLog.CompleteDayAsync(e.SignalTime.Date.AddDays(-1),
                    entry => File.AppendAllTextAsync(dailyLogFilePath, entry));
            }

            await writeTask;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to log daily summary: {ex}");
            lock (dailyTimerGate)
            {
                if (!disposed)
                {
                    trayIcon.ShowBalloonTip(SHORT_NOTIFICATION_DURATION, "Logging Error",
                        $"Failed to log daily summary. The entry will be retried at the next rollover: {ex.Message}", ToolTipIcon.Error);
                }
            }
        }
        finally
        {
            SetupDailyLogTimer();
        }
    }

    /// <summary>
    /// Sets up the daily log timer to trigger at the end of the day.
    /// </summary>
    private void SetupDailyLogTimer()
    {
        lock (dailyTimerGate)
        {
            if (disposed) return;

            dailyLogTimer?.Dispose();
            dailyLogTimer = new System.Timers.Timer(Math.Max(1, GetRemainingTimeUntilEndOfDay().TotalMilliseconds));
            dailyLogTimer.Elapsed += LogDailySummary;
            dailyLogTimer.AutoReset = false;
            dailyLogTimer.Start();
        }
    }

    /// <summary>
    /// Sets up the activity log timer to trigger at regular intervals.
    /// </summary>
    private void SetupLogTimer()
    {
        logTimer = new System.Timers.Timer(TimeSpan.FromSeconds(config.LogIntervalSeconds).TotalMilliseconds);
        logTimer.Elapsed += LogActivity;
        logTimer.AutoReset = true;
        logTimer.Enabled = true;
    }

    /// <summary>
    /// Initializes the global keyboard and mouse hooks.
    /// </summary>
    private void StartGlobalHooks()
    {
        try
        {
            globalHook = new TaskPoolGlobalHook();
            
            globalHook.KeyPressed += (sender, e) => 
            {
                // Skip tracking if user is idle and idle detection is enabled
                if (config.DetectIdlePeriods && UserIdleDetector.IsUserIdle(config.IdleThresholdSeconds))
                    return;
                    
                activity.CountKeystroke();
            };
            
            globalHook.MousePressed += (sender, e) => 
            {
                // Skip tracking if user is idle and idle detection is enabled
                if (config.DetectIdlePeriods && UserIdleDetector.IsUserIdle(config.IdleThresholdSeconds))
                    return;
                    
                activity.CountClick();
            };
            
            // Start the hook on a background thread to avoid blocking
            Task.Run(() => globalHook.RunAsync());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to set up global hooks: {ex}");
            throw new InvalidOperationException($"Failed to set up global hooks: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Handles the double-click event for the system tray icon.
    /// </summary>
    private void TrayIcon_DoubleClick(object? sender, EventArgs e)
    {
        // Open the statistics form instead of just showing a balloon tip
        ShowOrActivateStatsForm();
    }

    #region IDisposable Implementation

    /// <summary>
    /// Disposes of resources used by the application context.
    /// </summary>
    public new void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the unmanaged resources used by the application context and optionally releases the managed resources.
    /// </summary>
    /// <param name="disposing">true to release both managed and unmanaged resources; false to release only unmanaged resources.</param>
    protected override void Dispose(bool disposing)
    {
        bool disposeResources;
        lock (dailyTimerGate)
        {
            disposeResources = disposing && !disposed;
            disposed = true;
        }

        if (disposeResources)
        {
            logTimer?.Dispose();
            dailyLogTimer?.Dispose();
            globalHook?.Dispose();
            statsForm?.Dispose();
            trayIcon?.ContextMenuStrip?.Dispose();
            trayIcon?.Dispose();
            menuMark?.Dispose();
            performanceMonitor?.Dispose();
        }
        
        base.Dispose(disposing);
    }
    
    /// <summary>
    /// Finalizer to ensure resources are released when the object is garbage collected.
    /// </summary>
    ~CustomApplicationContext()
    {
        Dispose(false);
    }

    #endregion
}
