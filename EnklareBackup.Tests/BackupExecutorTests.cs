using EnklareBackup.Core;

namespace EnklareBackup.Tests;

public class BackupExecutorTests
{
    private static BackupSettings Settings(TempDir temp, params string[] sources) => new()
    {
        Destination = temp.Dir("dest"),
        Sources = sources.ToList(),
        MaxDeletePercent = 100
    };

    [Fact]
    public void Execute_makes_destination_mirror_the_source()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "AAA");
        temp.File("Documents/sub/b.txt", "BBB");
        temp.Dir("Documents/emptyfolder");
        temp.File("dest/Documents/old.txt", "old");
        temp.File("dest/Documents/gone/inner.txt", "old");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));
        BackupExecutor.Execute(plan);

        Assert.Equal("AAA", File.ReadAllText(Path.Combine(temp.Path, "dest/Documents/a.txt")));
        Assert.Equal("BBB", File.ReadAllText(Path.Combine(temp.Path, "dest/Documents/sub/b.txt")));
        Assert.True(Directory.Exists(Path.Combine(temp.Path, "dest/Documents/emptyfolder")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "dest/Documents/old.txt")));
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "dest/Documents/gone")));
    }

    [Fact]
    public void Copied_file_keeps_last_write_time_so_next_run_skips_it()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        var t = new DateTime(2022, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        temp.File("Documents/a.txt", "AAA", t);
        var settings = Settings(temp, src);

        BackupExecutor.Execute(BackupPlanner.CreatePlan(settings));
        var second = BackupPlanner.CreatePlan(settings);

        Assert.Equal(t, File.GetLastWriteTimeUtc(Path.Combine(temp.Path, "dest/Documents/a.txt")));
        Assert.Empty(second.Actions);
        Assert.Equal(1, second.SkippedCount);
    }

    [Fact]
    public void Changed_file_overwrites_destination()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "new content");
        temp.File("dest/Documents/a.txt", "old");

        BackupExecutor.Execute(BackupPlanner.CreatePlan(Settings(temp, src)));

        Assert.Equal("new content", File.ReadAllText(Path.Combine(temp.Path, "dest/Documents/a.txt")));
    }

    [Fact]
    public void Cancellation_stops_execution()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        var plan = BackupPlanner.CreatePlan(Settings(temp, src));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => BackupExecutor.Execute(plan, null, cts.Token));
        Assert.False(File.Exists(Path.Combine(temp.Path, "dest/Documents/a.txt")));
    }

    [Fact]
    public void Progress_is_reported_for_each_action()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.File("Documents/b.txt");
        var plan = BackupPlanner.CreatePlan(Settings(temp, src));
        var reported = new List<PlannedAction>();

        BackupExecutor.Execute(plan, new SyncProgress<PlannedAction>(reported.Add));

        Assert.Equal(plan.Actions.Count, reported.Count);
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
