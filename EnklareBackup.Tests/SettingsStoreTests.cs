using EnklareBackup.Core;

namespace EnklareBackup.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void Save_then_Load_roundtrips_all_values()
    {
        using var temp = new TempDir();
        var path = Path.Combine(temp.Path, "sub", "settings.json");
        var settings = new BackupSettings
        {
            Destination = "/Volumes/Disk/Backup",
            Sources = { "/Users/a/Documents", "/Users/a/Pictures" },
            Excludes = { "node_modules" },
            CompareMode = CompareMode.Hash,
            MaxDeletePercent = 5
        };

        SettingsStore.Save(path, settings);
        var loaded = SettingsStore.Load(path);

        Assert.Equal(settings.Destination, loaded.Destination);
        Assert.Equal(settings.Sources, loaded.Sources);
        Assert.Equal(settings.Excludes, loaded.Excludes);
        Assert.Equal(CompareMode.Hash, loaded.CompareMode);
        Assert.Equal(5, loaded.MaxDeletePercent);
    }

    [Fact]
    public void Load_returns_defaults_when_file_is_missing()
    {
        using var temp = new TempDir();

        var loaded = SettingsStore.Load(Path.Combine(temp.Path, "missing.json"));

        Assert.Equal("", loaded.Destination);
        Assert.Empty(loaded.Sources);
        Assert.Equal(CompareMode.SizeAndDate, loaded.CompareMode);
    }

    [Fact]
    public void Saved_file_is_human_readable_json_with_string_enum()
    {
        using var temp = new TempDir();
        var path = Path.Combine(temp.Path, "settings.json");

        SettingsStore.Save(path, new BackupSettings { CompareMode = CompareMode.Hash });
        var text = File.ReadAllText(path);

        Assert.Contains("\"compareMode\": \"Hash\"", text);
        Assert.Contains("\n", text);
    }

    [Fact]
    public void Load_tolerates_comments_and_trailing_commas()
    {
        using var temp = new TempDir();
        var path = Path.Combine(temp.Path, "settings.json");
        File.WriteAllText(path, "{ // my backup\n \"destination\": \"/x\", \"sources\": [\"/a\",], }");

        var loaded = SettingsStore.Load(path);

        Assert.Equal("/x", loaded.Destination);
        Assert.Equal(new[] { "/a" }, loaded.Sources);
    }
}
