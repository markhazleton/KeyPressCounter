using System.Diagnostics;

namespace MWH.KeyPressCounter;

/// <summary>
/// One process in a <see cref="ProcessSampler"/> sample.
/// </summary>
internal readonly record struct ProcessRow(string Name, int Id, double MemoryMB, double CpuSeconds);

/// <summary>
/// Takes a one-off sample of running processes. Call it off the UI thread:
/// enumerating processes and reading their counters can take a few hundred milliseconds.
/// </summary>
internal static class ProcessSampler
{
    internal static IReadOnlyList<ProcessRow> Sample()
    {
        Process[] processes = Process.GetProcesses();
        var rows = new List<ProcessRow>(processes.Length);
        foreach (Process process in processes)
        {
            using (process)
            {
                try
                {
                    double memoryMB = process.WorkingSet64 / (1024.0 * 1024.0);
                    double cpuSeconds = 0;
                    try
                    {
                        cpuSeconds = process.TotalProcessorTime.TotalSeconds;
                    }
                    catch (Exception)
                    {
                        // Access denied for protected and system processes; show memory only.
                    }
                    rows.Add(new ProcessRow(process.ProcessName, process.Id, memoryMB, cpuSeconds));
                }
                catch (Exception ex)
                {
                    // The process exited during the sample.
                    Debug.WriteLine($"Skipping process: {ex.Message}");
                }
            }
        }
        return rows;
    }
}
