using EnklareBackup.Core;

namespace EnklareBackup.Tests;

public class BackupPlannerTests
{
    private static BackupSettings Settings(TempDir temp, params string[] sources) => new()
    {
        Destination = temp.Dir("dest"),
        Sources = sources.ToList(),
        MaxDeletePercent = 100
    };

    [Fact]
    public void New_file_is_planned_as_copy_into_subfolder_named_after_source()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        var file = temp.File("Documents/a/b.txt", "hello");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        var copy = Assert.Single(plan.Copies);
        Assert.Equal(file, copy.SourcePath);
        Assert.Equal(Path.Combine(temp.Path, "dest", "Documents", "a", "b.txt"), copy.DestinationPath);
        Assert.Equal(5, copy.Size);
    }

    [Fact]
    public void Identical_file_with_same_size_and_date_is_skipped()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "same");
        temp.File("dest/Documents/a.txt", "same");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Empty(plan.Copies);
        Assert.Equal(1, plan.SkippedCount);
    }

    [Fact]
    public void Dates_within_two_seconds_are_considered_equal()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        var t = new DateTime(2024, 5, 5, 10, 0, 0, DateTimeKind.Utc);
        temp.File("Documents/a.txt", "same", t);
        temp.File("dest/Documents/a.txt", "same", t.AddSeconds(1.5));

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Empty(plan.Copies);
    }

    [Fact]
    public void Different_date_is_planned_as_copy()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "same", new DateTime(2024, 5, 5, 10, 0, 0, DateTimeKind.Utc));
        temp.File("dest/Documents/a.txt", "same", new DateTime(2023, 1, 1, 10, 0, 0, DateTimeKind.Utc));

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Single(plan.Copies);
    }

    [Fact]
    public void Different_size_is_planned_as_copy()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "longer content");
        temp.File("dest/Documents/a.txt", "short");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Single(plan.Copies);
    }

    [Fact]
    public void Hash_mode_copies_when_content_differs_despite_same_size_and_date()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "aaaa");
        temp.File("dest/Documents/a.txt", "bbbb");
        var settings = Settings(temp, src);
        settings.CompareMode = CompareMode.Hash;

        var plan = BackupPlanner.CreatePlan(settings);

        Assert.Single(plan.Copies);
    }

    [Fact]
    public void Hash_mode_skips_when_content_is_identical_even_if_date_differs()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt", "same", new DateTime(2024, 5, 5, 10, 0, 0, DateTimeKind.Utc));
        temp.File("dest/Documents/a.txt", "same", new DateTime(2020, 1, 1, 10, 0, 0, DateTimeKind.Utc));
        var settings = Settings(temp, src);
        settings.CompareMode = CompareMode.Hash;

        var plan = BackupPlanner.CreatePlan(settings);

        Assert.Empty(plan.Copies);
    }

    [Fact]
    public void File_only_in_destination_is_planned_for_deletion()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/keep.txt");
        temp.File("dest/Documents/keep.txt");
        var orphan = temp.File("dest/Documents/old.txt");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        var del = Assert.Single(plan.Deletes);
        Assert.Equal(ActionKind.DeleteFile, del.Kind);
        Assert.Equal(orphan, del.DestinationPath);
    }

    [Fact]
    public void Directory_only_in_destination_is_planned_for_deletion()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/keep.txt");
        temp.File("dest/Documents/keep.txt");
        temp.File("dest/Documents/gone/inner.txt");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Contains(plan.Deletes, d => d.Kind == ActionKind.DeleteDirectory && d.DestinationPath.EndsWith("gone"));
    }

    [Fact]
    public void Folder_in_destination_root_that_is_not_a_source_is_planned_for_deletion()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.File("dest/Documents/a.txt");
        temp.File("dest/RemovedSource/old.txt");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        var del = Assert.Single(plan.Deletes);
        Assert.Equal(ActionKind.DeleteDirectory, del.Kind);
        Assert.Equal(Path.Combine(temp.Path, "dest", "RemovedSource"), del.DestinationPath);
    }

    [Fact]
    public void File_in_destination_root_is_planned_for_deletion()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.File("dest/Documents/a.txt");
        var stray = temp.File("dest/stray.txt");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        var del = Assert.Single(plan.Deletes);
        Assert.Equal(stray, del.DestinationPath);
    }

    [Fact]
    public void Excluded_names_are_not_copied_and_not_deleted()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.File("Documents/.DS_Store");
        temp.File("Documents/node_modules/x.js");
        temp.File("dest/Documents/.DS_Store");
        var settings = Settings(temp, src);
        settings.Excludes = new List<string> { ".DS_Store", "node_modules" };

        var plan = BackupPlanner.CreatePlan(settings);

        Assert.Single(plan.Copies);
        Assert.Empty(plan.Deletes);
    }

    [Fact]
    public void Empty_source_directories_are_planned_as_create_directory()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        temp.Dir("Documents/emptyfolder");

        var plan = BackupPlanner.CreatePlan(Settings(temp, src));

        Assert.Contains(plan.Actions, a => a.Kind == ActionKind.CreateDirectory && a.DestinationPath.EndsWith("emptyfolder"));
    }

    [Fact]
    public void Missing_destination_throws_safety_exception()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/a.txt");
        var settings = Settings(temp, src);
        settings.Destination = Path.Combine(temp.Path, "notmounted", "Backup");

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(settings));
    }

    [Fact]
    public void Missing_source_throws_safety_exception()
    {
        using var temp = new TempDir();
        var settings = Settings(temp, Path.Combine(temp.Path, "nope"));

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(settings));
    }

    [Fact]
    public void Empty_source_throws_safety_exception_to_protect_existing_backup()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("dest/Documents/precious.txt");

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(Settings(temp, src)));
    }

    [Fact]
    public void Two_sources_with_same_folder_name_throw_safety_exception()
    {
        using var temp = new TempDir();
        var a = temp.Dir("one/Documents");
        var b = temp.Dir("two/Documents");
        temp.File("one/Documents/a.txt");
        temp.File("two/Documents/b.txt");

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(Settings(temp, a, b)));
    }

    [Fact]
    public void No_sources_throws_safety_exception()
    {
        using var temp = new TempDir();

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(Settings(temp)));
    }

    [Fact]
    public void Deleting_more_than_max_percent_of_destination_files_throws_safety_exception()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        temp.File("Documents/keep.txt");
        temp.File("dest/Documents/keep.txt");
        for (var i = 0; i < 9; i++)
        {
            temp.File($"dest/Documents/old{i}.txt");
        }
        var settings = Settings(temp, src);
        settings.MaxDeletePercent = 20;

        Assert.Throws<BackupSafetyException>(() => BackupPlanner.CreatePlan(settings));
    }

    [Fact]
    public void Deleting_within_max_percent_is_allowed()
    {
        using var temp = new TempDir();
        var src = temp.Dir("Documents");
        for (var i = 0; i < 9; i++)
        {
            temp.File($"Documents/f{i}.txt");
            temp.File($"dest/Documents/f{i}.txt");
        }
        temp.File("dest/Documents/old.txt");
        var settings = Settings(temp, src);
        settings.MaxDeletePercent = 20;

        var plan = BackupPlanner.CreatePlan(settings);

        Assert.Single(plan.Deletes);
    }
}
