namespace MWH.KeyPressCounter;

/// <summary>
/// Provides counting functionality with thread-safe operations for tracking key presses and mouse clicks.
/// </summary>
public class Counter
{
    private int currentCount;
    private int totalCount;
    private int maxPerInterval;
    private int intervalsWithoutIncrement;
    private int longestIntervalWithoutIncrement;
    private readonly object lockObject;

    public Counter() : this(new object())
    {
    }

    internal Counter(object lockObject)
    {
        this.lockObject = lockObject;
    }

    /// <summary>
    /// Gets the current count within the active interval.
    /// </summary>
    public int CurrentCount
    {
        get { lock (lockObject) return currentCount; }
    }

    /// <summary>
    /// Gets the total count since the counter was last reset.
    /// </summary>
    public int TotalCount => GetSnapshot().TotalCount;

    /// <summary>
    /// Gets the maximum count recorded in any interval.
    /// </summary>
    public int MaxPerInterval => GetSnapshot().MaxPerInterval;

    /// <summary>
    /// Gets the longest period (in intervals) during which no increments were recorded.
    /// </summary>
    public int LongestIntervalWithoutIncrement => GetSnapshot().LongestIntervalWithoutIncrement;

    /// <summary>
    /// Increments both the current and total counters atomically.
    /// </summary>
    public void Increment()
    {
        lock (lockObject)
        {
            currentCount++;
            totalCount++;
            intervalsWithoutIncrement = 0; // Reset the interval counter on each increment
        }
    }

    /// <summary>
    /// Updates the metrics at the end of an interval, including max values and tracking periods of inactivity.
    /// </summary>
    public void UpdateIntervalMetrics() => UpdateIntervalMetrics(includeEmptyInterval: true);

    internal void UpdateIntervalMetrics(bool includeEmptyInterval)
    {
        lock (lockObject)
        {
            if (currentCount > maxPerInterval)
            {
                maxPerInterval = currentCount;
            }

            if (currentCount == 0 && includeEmptyInterval)
            {
                intervalsWithoutIncrement++;
            }
            else
            {
                intervalsWithoutIncrement = 0;
            }

            if (intervalsWithoutIncrement > longestIntervalWithoutIncrement)
            {
                longestIntervalWithoutIncrement = intervalsWithoutIncrement;
            }

            // Reset the counter for the next interval
            currentCount = 0;
        }
    }

    /// <summary>
    /// Resets all total and historical metrics to zero.
    /// </summary>
    public void ResetTotalMetrics()
    {
        lock (lockObject)
        {
            currentCount = 0;
            totalCount = 0;
            maxPerInterval = 0;
            intervalsWithoutIncrement = 0;
            longestIntervalWithoutIncrement = 0;
        }
    }

    internal CounterSnapshot GetSnapshot()
    {
        lock (lockObject)
        {
            return new CounterSnapshot(totalCount, maxPerInterval, longestIntervalWithoutIncrement);
        }
    }

    /// <summary>
    /// Returns a string representation of the counter's current state.
    /// </summary>
    /// <returns>A formatted string showing counter statistics</returns>
    public override string ToString()
    {
        lock (lockObject)
        {
            return $"Total Count: {totalCount}, Current Count: {currentCount}, Max Per Interval: {maxPerInterval}, Longest Interval Without Increment: {longestIntervalWithoutIncrement}";
        }
    }
}

internal readonly record struct CounterSnapshot(int TotalCount, int MaxPerInterval, int LongestIntervalWithoutIncrement)
{
    internal double PeakPerMinute(int intervalSeconds) => MaxPerInterval * 60.0 / intervalSeconds;

    internal double LongestInactiveMinutes(int intervalSeconds) => LongestIntervalWithoutIncrement * (intervalSeconds / 60.0);
}
