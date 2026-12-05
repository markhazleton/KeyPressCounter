using System.Text.Json;
using Microsoft.Win32;

namespace MWH.KeyPressCounter;

/// <summary>
/// Provides configuration management for the KeyPressCounter application.
/// </summary>
public class AppConfig
{
    // Constants for configuration
    private const string APP_NAME = "MWH.KeyPressCounter";
    private const string RUN_REGISTRY_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    internal const int DefaultLogIntervalSeconds = 60;
    private const int DefaultIdleThresholdSeconds = 300;
    private const int MaxLogIntervalSeconds = int.MaxValue / 1000;
    private const uint MaxIdleThresholdSeconds = uint.MaxValue / 1000;
    private int logIntervalSeconds = DefaultLogIntervalSeconds;
    private int idleThresholdSeconds = DefaultIdleThresholdSeconds;

    /// <summary>
    /// Default log directory under %LOCALAPPDATA%. Local AppData is never synced by
    /// OneDrive, so logs stay on this device and writes do not depend on a cloud
    /// file provider being available.
    /// </summary>
    internal static readonly string DefaultLogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        APP_NAME,
        "Logs");

    // Default configuration values
    /// <summary>
    /// Gets or sets the directory where log files are stored.
    /// </summary>
    public string LogDirectory { get; set; } = DefaultLogDirectory;

    /// <summary>
    /// Gets or sets the filename for the activity log file.
    /// </summary>
    public string ActivityLogFileName { get; set; } = "ActivityLog.txt";

    /// <summary>
    /// Gets or sets the filename for the daily summary log file.
    /// </summary>
    public string DailySummaryLogFileName { get; set; } = "DailySummaryLog.txt";

    /// <summary>
    /// Gets or sets the interval in seconds between activity log entries.
    /// </summary>
    public int LogIntervalSeconds
    {
        get => logIntervalSeconds;
        set => logIntervalSeconds = value is > 0 and <= MaxLogIntervalSeconds
            ? value
            : DefaultLogIntervalSeconds;
    }

    /// <summary>
    /// Gets or sets whether the application should start with Windows.
    /// </summary>
    public bool StartWithWindows { get; set; }

    /// <summary>
    /// Gets or sets whether the application should minimize to the system tray on startup.
    /// </summary>
    public bool MinimizeToTrayOnStart { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to detect and ignore periods of user inactivity.
    /// </summary>
    public bool DetectIdlePeriods { get; set; } = true;

    /// <summary>
    /// Gets or sets the idle threshold in seconds before user is considered inactive.
    /// </summary>
    public int IdleThresholdSeconds
    {
        get => idleThresholdSeconds;
        set => idleThresholdSeconds = value > 0 && value <= MaxIdleThresholdSeconds
            ? value
            : DefaultIdleThresholdSeconds;
    }

    /// <summary>
    /// Path to the configuration file in the user's AppData folder.
    /// </summary>
    internal static readonly string ConfigFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        APP_NAME,
        "config.json");

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Gets the full path to the activity log file.
    /// </summary>
    /// <returns>The full path to the activity log file.</returns>
    public string GetActivityLogPath()
    {
        return Path.Combine(LogDirectory, ActivityLogFileName);
    }

    /// <summary>
    /// Gets the full path to the daily summary log file.
    /// </summary>
    /// <returns>The full path to the daily summary log file.</returns>
    public string GetDailySummaryLogPath()
    {
        return Path.Combine(LogDirectory, DailySummaryLogFileName);
    }

    /// <summary>
    /// Creates the log directory if it does not exist.
    /// </summary>
    public void EnsureLogDirectoryExists()
    {
        Directory.CreateDirectory(LogDirectory);
    }

    /// <summary>
    /// Moves the log directory from the legacy default to the new default when the
    /// configuration still points at the legacy location. Existing log files are moved
    /// on a best-effort basis; a file that cannot be moved stays where it is.
    /// </summary>
    /// <returns>True if <see cref="LogDirectory"/> was changed.</returns>
    internal bool MigrateLegacyLogDirectory(string legacyDirectory, string newDirectory)
    {
        if (string.IsNullOrWhiteSpace(legacyDirectory) || !IsSameDirectory(LogDirectory, legacyDirectory))
        {
            return false;
        }

        LogDirectory = newDirectory;

        try
        {
            Directory.CreateDirectory(newDirectory);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to create log directory: {ex.Message}");
            return true;
        }

        foreach (string fileName in new[] { ActivityLogFileName, DailySummaryLogFileName })
        {
            string source = Path.Combine(legacyDirectory, fileName);
            string destination = Path.Combine(newDirectory, fileName);
            try
            {
                if (File.Exists(source) && !File.Exists(destination))
                {
                    File.Move(source, destination);
                }
            }
            catch (Exception ex)
            {
                // For example, a OneDrive placeholder while OneDrive is not running.
                System.Diagnostics.Debug.WriteLine($"Could not move {source} to {destination}: {ex.Message}");
            }
        }

        return true;
    }

    private static bool IsSameDirectory(string first, string second)
    {
        try
        {
            return string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Loads the application configuration from the configuration file.
    /// If the file doesn't exist or is invalid, creates and returns default configuration.
    /// </summary>
    /// <returns>The loaded configuration or a default configuration if loading fails.</returns>
    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                return CreateDefaultConfig();
            }

            string json = File.ReadAllText(ConfigFilePath);
            var config = JsonSerializer.Deserialize<AppConfig>(json);
            if (config == null)
            {
                System.Diagnostics.Debug.WriteLine("Failed to deserialize configuration, using defaults");
                return CreateDefaultConfig();
            }

            // Earlier versions defaulted to Documents, which OneDrive often syncs.
            if (config.MigrateLegacyLogDirectory(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    DefaultLogDirectory))
            {
                config.Save();
            }

            // Ensure Windows startup setting is in sync with registry
            config.SyncStartupSetting();
            return config;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load configuration: {ex.Message}");
            return CreateDefaultConfig();
        }
    }

    /// <summary>
    /// Applies the startup with Windows setting to the Windows registry.
    /// </summary>
    public void ApplyStartupSetting()
    {
        try
        {
            SetStartWithWindows(StartWithWindows);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to apply startup setting: {ex.Message}");
        }
    }

    /// <summary>
    /// Synchronizes the StartWithWindows property with the actual registry setting.
    /// </summary>
    private void SyncStartupSetting()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY);
            bool registryHasEntry = key?.GetValue(APP_NAME) != null;
            
            // If the settings don't match, prioritize the registry setting
            if (StartWithWindows != registryHasEntry)
            {
                StartWithWindows = registryHasEntry;
                Save(); // Update the saved configuration to match reality
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to sync startup setting: {ex.Message}");
        }
    }

    /// <summary>
    /// Sets or removes the application from Windows startup.
    /// </summary>
    /// <param name="enable">True to enable startup with Windows, false to disable.</param>
    private static void SetStartWithWindows(bool enable)
    {
        string appPath = Application.ExecutablePath;
        using var key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY, true);
        
        if (key == null)
        {
            throw new InvalidOperationException("Could not access Windows registry startup key");
        }

        if (enable)
        {
            key.SetValue(APP_NAME, appPath);
        }
        else
        {
            if (key.GetValue(APP_NAME) != null)
            {
                key.DeleteValue(APP_NAME, false);
            }
        }
    }

    /// <summary>
    /// Saves the current configuration to the configuration file.
    /// </summary>
    /// <returns>True if the save was successful, false otherwise.</returns>
    public bool Save()
    {
        try
        {
            string? directoryPath = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            string json = JsonSerializer.Serialize(this, SerializerOptions);
            File.WriteAllText(ConfigFilePath, json);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save configuration: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Creates a default configuration and saves it to the configuration file.
    /// </summary>
    /// <returns>The created default configuration.</returns>
    private static AppConfig CreateDefaultConfig()
    {
        var config = new AppConfig();
        config.Save();
        return config;
    }
}
