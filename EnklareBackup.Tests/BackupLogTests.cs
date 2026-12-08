using EnklareBackup.Core;

namespace EnklareBackup.Tests;

public class BackupLogTests
{
    private static BackupRunSummary Summary(
        DateTime? started = null,
        RunStatus status = RunStatus.Completed,
        IReadOnlyList<ExecutionError>? errors = null,
        string? failure = null) => new(
            started ?? new DateTime(2026, 12, 6, 14, 30, 5),
            TimeSpan.FromSeconds(93),
            status,
            new[] { "/Users/a/Documents", "/Users/a/Pictures" },
            12,
            3,
            400,
            5_000_000,
            errors ?? Array.Empty<ExecutionError>(),
            failure);

    [Fact]
    public void Append_creates_log_file_in_destination_root_with_summary()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        BackupLog.Append(dest, Summary());

        var text = File.ReadAllText(Path.Combine(dest, BackupLog.FileName));
        Assert.Contains("2026-12-06 14:30:05", text);
        Assert.Contains("Completed", text);
        Assert.Contains("93", text);
        Assert.Contains("/Users/a/Documents", text);
        Assert.Contains("/Users/a/Pictures", text);
        Assert.Contains("Copied: 12", text);
        Assert.Contains("Deleted: 3", text);
        Assert.Contains("Unchanged: 400", text);
    }

    [Fact]
    public void Append_adds_new_entries_last_and_keeps_old_ones()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        BackupLog.Append(dest, Summary(new DateTime(2026, 1, 1, 10, 0, 0)));
        BackupLog.Append(dest, Summary(new DateTime(2026, 2, 2, 11, 0, 0)));

        var text = File.ReadAllText(Path.Combine(dest, BackupLog.FileName));
        var first = text.IndexOf("2026-01-01 10:00:00", StringComparison.Ordinal);
        var second = text.IndexOf("2026-02-02 11:00:00", StringComparison.Ordinal);
        Assert.True(first >= 0);
        Assert.True(second > first);
    }

    [Fact]
    public void Errors_are_listed_with_path_and_message()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");
        var action = new PlannedAction(ActionKind.CopyFile, "/src/a.txt", "/dest/Documents/a.txt", 10);
        var summary = Summary(status: RunStatus.CompletedWithErrors, errors: new[] { new ExecutionError(action, "Permission denied") });

        BackupLog.Append(dest, summary);

        var text = File.ReadAllText(Path.Combine(dest, BackupLog.FileName));
        Assert.Contains("CompletedWithErrors", text);
        Assert.Contains("/dest/Documents/a.txt", text);
        Assert.Contains("Permission denied", text);
    }

    [Fact]
    public void Failed_run_logs_the_failure_message()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        BackupLog.Append(dest, Summary(status: RunStatus.Failed, failure: "Source folder is empty: /x"));

        var text = File.ReadAllText(Path.Combine(dest, BackupLog.FileName));
        Assert.Contains("Failed", text);
        Assert.Contains("Source folder is empty: /x", text);
    }

    [Fact]
    public void Cancelled_run_is_logged()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        BackupLog.Append(dest, Summary(status: RunStatus.Cancelled));

        Assert.Contains("Cancelled", File.ReadAllText(Path.Combine(dest, BackupLog.FileName)));
    }

    [Fact]
    public void Oldest_entries_are_trimmed_when_log_exceeds_max_lines_but_newest_is_kept()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        for (var day = 1; day <= 10; day++)
        {
            BackupLog.Append(dest, Summary(new DateTime(2026, 3, day, 8, 0, 0)), maxLines: 40);
        }

        var text = File.ReadAllText(Path.Combine(dest, BackupLog.FileName));
        Assert.True(text.Split('\n').Length <= 41);
        Assert.Contains("2026-03-10 08:00:00", text);
        Assert.DoesNotContain("2026-03-01 08:00:00", text);
    }

    [Fact]
    public void Newest_entry_is_kept_even_if_it_alone_exceeds_max_lines()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");

        BackupLog.Append(dest, Summary(new DateTime(2026, 3, 1, 8, 0, 0)), maxLines: 1);

        Assert.Contains("2026-03-01 08:00:00", File.ReadAllText(Path.Combine(dest, BackupLog.FileName)));
    }

    [Fact]
    public void Append_does_nothing_when_destination_is_missing()
    {
        using var temp = new TempDir();
        var dest = Path.Combine(temp.Path, "notmounted");

        BackupLog.Append(dest, Summary());

        Assert.False(Directory.Exists(dest));
    }

    [Fact]
    public void Planner_does_not_delete_or_count_the_log_file_in_destination_root()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.File("dest/Documents/a.txt");
        temp.File("dest/" + BackupLog.FileName, "log");

        var plan = BackupPlanner.CreatePlan(new BackupSettings
        {
            Destination = temp.Dir("dest"),
            Sources = { src },
            MaxDeletePercent = 100
        });

        Assert.Empty(plan.Deletes);
        Assert.Equal(1, plan.DestinationFileCount);
    }

    [Fact]
    public void ReadLastRun_returns_null_when_log_is_missing()
    {
        using var temp = new TempDir();

        Assert.Null(BackupLog.ReadLastRun(temp.Dir("dest")));
    }

    [Fact]
    public void ReadLastRun_returns_start_time_of_newest_entry()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");
        BackupLog.Append(dest, Summary(new DateTime(2026, 1, 1, 10, 0, 0)));
        BackupLog.Append(dest, Summary(new DateTime(2026, 2, 2, 11, 30, 15)));

        Assert.Equal(new DateTime(2026, 2, 2, 11, 30, 15), BackupLog.ReadLastRun(dest));
    }

    [Fact]
    public void ReadLastRun_ignores_cancelled_and_failed_runs()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");
        BackupLog.Append(dest, Summary(new DateTime(2026, 1, 1, 10, 0, 0)));
        BackupLog.Append(dest, Summary(new DateTime(2026, 2, 2, 11, 0, 0), RunStatus.Cancelled));
        BackupLog.Append(dest, Summary(new DateTime(2026, 3, 3, 12, 0, 0), RunStatus.Failed));

        Assert.Equal(new DateTime(2026, 1, 1, 10, 0, 0), BackupLog.ReadLastRun(dest));
    }

    [Fact]
    public void ReadLastRun_counts_runs_completed_with_errors()
    {
        using var temp = new TempDir();
        var dest = temp.Dir("dest");
        BackupLog.Append(dest, Summary(new DateTime(2026, 4, 4, 9, 0, 0), RunStatus.CompletedWithErrors));

        Assert.Equal(new DateTime(2026, 4, 4, 9, 0, 0), BackupLog.ReadLastRun(dest));
    }
}
