namespace EnklareBackup.Core;

public enum RunStatus
{
    Completed,
    CompletedWithErrors,
    Cancelled,
    Failed
}

public record BackupRunSummary(
    DateTime Started,
    TimeSpan Duration,
    RunStatus Status,
    IReadOnlyList<string> Sources,
    int Copied,
    int Deleted,
    int Skipped,
    long BytesCopied,
    IReadOnlyList<ExecutionError> Errors,
    string? FailureMessage = null);

public static class BackupLog
{
    public const string FileName = "Enklare Backup.log";

    private const string EntryMarker = "=== ";

    public static void Append(string destination, BackupRunSummary summary, int maxLines = 1000)
    {
        if (!Directory.Exists(destination))
        {
            return;
        }

        var path = Path.Combine(destination, FileName);
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        lines.AddRange(Format(summary));
        Trim(lines, maxLines);
        File.WriteAllLines(path, lines);
    }

    public static DateTime? ReadLastRun(string destination)
    {
        var path = Path.Combine(destination, FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        DateTime? last = null;
        foreach (var line in File.ReadLines(path))
        {
            if (!line.StartsWith(EntryMarker, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line[EntryMarker.Length..].Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length < 2
                || parts[1] is not (nameof(RunStatus.Completed) or nameof(RunStatus.CompletedWithErrors))
                || !DateTime.TryParseExact(parts[0], "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var started))
            {
                continue;
            }

            last = started;
        }

        return last;
    }

    private static List<string> Format(BackupRunSummary summary)
    {
        var lines = new List<string>
        {
            $"{EntryMarker}{summary.Started:yyyy-MM-dd HH:mm:ss} | {summary.Status} | {(int)summary.Duration.TotalSeconds} s ===",
            "Sources:"
        };

        foreach (var source in summary.Sources)
        {
            lines.Add("  " + source);
        }

        lines.Add($"Copied: {summary.Copied} ({FormatBytes(summary.BytesCopied)})");
        lines.Add($"Deleted: {summary.Deleted}");
        lines.Add($"Unchanged: {summary.Skipped}");
        lines.Add($"Errors: {summary.Errors.Count}");

        foreach (var error in summary.Errors)
        {
            lines.Add($"  ERROR {error.Action.DestinationPath}: {error.Message}");
        }

        if (!string.IsNullOrEmpty(summary.FailureMessage))
        {
            lines.Add("Failure: " + summary.FailureMessage);
        }

        lines.Add("");
        return lines;
    }

    private static void Trim(List<string> lines, int maxLines)
    {
        var entryStarts = new List<int>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].StartsWith(EntryMarker, StringComparison.Ordinal))
            {
                entryStarts.Add(i);
            }
        }

        if (entryStarts.Count == 0)
        {
            return;
        }

        var firstKept = 0;
        while (lines.Count - entryStarts[firstKept] > maxLines && firstKept < entryStarts.Count - 1)
        {
            firstKept++;
        }

        lines.RemoveRange(0, entryStarts[firstKept]);
    }

    private static string FormatBytes(long bytes)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return bytes switch
        {
            >= 1_000_000_000 => (bytes / 1e9).ToString("0.00", culture) + " GB",
            >= 1_000_000 => (bytes / 1e6).ToString("0.0", culture) + " MB",
            _ => (bytes / 1e3).ToString("0", culture) + " kB"
        };
    }
}
