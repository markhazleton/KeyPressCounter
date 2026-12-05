namespace MWH.KeyPressCounter;

internal sealed class ActivityStatistics
{
    private readonly object gate = new();
    private readonly Counter keystrokes;
    private readonly Counter clicks;

    internal ActivityStatistics()
    {
        keystrokes = new Counter(gate);
        clicks = new Counter(gate);
    }

    internal void CountKeystroke() => keystrokes.Increment();

    internal void CountClick() => clicks.Increment();

    internal ActivitySnapshot GetSnapshot()
    {
        lock (gate)
        {
            return new ActivitySnapshot(keystrokes.GetSnapshot(), clicks.GetSnapshot());
        }
    }

    internal ActivitySnapshot CompleteInterval(bool includeEmptyInterval)
    {
        lock (gate)
        {
            keystrokes.UpdateIntervalMetrics(includeEmptyInterval);
            clicks.UpdateIntervalMetrics(includeEmptyInterval);
            return GetSnapshot();
        }
    }

    internal ActivitySnapshot SnapshotAndReset()
    {
        lock (gate)
        {
            ActivitySnapshot snapshot = GetSnapshot();
            keystrokes.ResetTotalMetrics();
            clicks.ResetTotalMetrics();
            return snapshot;
        }
    }
}

internal readonly record struct ActivitySnapshot(CounterSnapshot Keystrokes, CounterSnapshot Clicks);
