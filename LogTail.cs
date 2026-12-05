using System.Text;

namespace MWH.KeyPressCounter;

/// <summary>
/// Reads the last lines of a log file without loading the whole file. The file is
/// opened with sharing so the app can keep appending while it is read.
/// </summary>
internal static class LogTail
{
    internal static IReadOnlyList<string> ReadLastLines(string path, int maxLines, int maxBytes = 64 * 1024)
    {
        if (maxLines <= 0 || !File.Exists(path)) return [];

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long start = Math.Max(0, stream.Length - maxBytes);
        stream.Seek(start, SeekOrigin.Begin);

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string text = reader.ReadToEnd();

        string[] lines = text.Split(["\r\n", "\n"], StringSplitOptions.None);
        // When reading from the middle of the file, the first line is probably partial.
        int first = start > 0 ? 1 : 0;
        var result = new List<string>(maxLines);
        for (int i = lines.Length - 1; i >= first && result.Count < maxLines; i--)
        {
            if (lines[i].Length > 0) result.Add(lines[i]);
        }
        result.Reverse();
        return result;
    }
}
